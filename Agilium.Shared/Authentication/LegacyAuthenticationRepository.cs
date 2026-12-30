using MySqlConnector;
using System.Globalization;

namespace Agilium.Shared.Authentication;

public sealed class LegacyAuthenticationRepository : ILegacyAuthenticationRepository
{
    private readonly string _connectionString;
    private readonly bool _licenseValidationEnabled;

    public LegacyAuthenticationRepository(
        string connectionString,
        bool licenseValidationEnabled)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Legacy MySQL connection string is not configured.");
        }

        var parsedConnectionString =
            new MySqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(parsedConnectionString.Database))
        {
            throw new ArgumentException(
                "The legacy MySQL database name is not configured.",
                nameof(connectionString));
        }

        _connectionString = parsedConnectionString.ConnectionString;
        _licenseValidationEnabled = licenseValidationEnabled;
    }

    public async Task<LegacyUser?> GetUserAsync(
        string userName,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT id_usuario, nome, usuario, senha, ativo, id_perfil " +
            "FROM ca_usuarios " +
            "WHERE usuario = @userName " +
            "LIMIT 1";
        command.Parameters.AddWithValue("@userName", userName);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new LegacyUser(
            reader.GetInt64(0),
            reader.GetString(2),
            reader.IsDBNull(1) ? reader.GetString(2) : reader.GetString(1),
            reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
            !reader.IsDBNull(4)
                && reader.GetString(4).Equals("S", StringComparison.OrdinalIgnoreCase),
            reader.IsDBNull(5) ? 0 : reader.GetInt32(5));
    }

    public async Task<IReadOnlyCollection<CompanyOption>> GetCompaniesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT IDEMPRESA, " +
            "COALESCE(NULLIF(TRIM(NMFANTASIA), ''), " +
            "NULLIF(TRIM(NMRZSOCIAL), ''), " +
            "NULLIF(TRIM(CDEMPRESA), ''), " +
            "CONCAT('Empresa ', IDEMPRESA)) AS DISPLAY_NAME " +
            "FROM empresa " +
            "ORDER BY DISPLAY_NAME, IDEMPRESA";

        var companies = new List<CompanyOption>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            companies.Add(new CompanyOption(
                reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                reader.GetString(1)));
        }

        return companies;
    }

    public async Task<bool> IsUserAuthorizedForCompanyAsync(
        long userId,
        long companyId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM emp_auth " +
            "WHERE IDEMPRESA = @companyId AND IDUSUARIO = @userId";
        command.Parameters.AddWithValue("@companyId", companyId);
        command.Parameters.AddWithValue("@userId", userId);

        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken));
        return count > 0;
    }

    public async Task<IReadOnlyCollection<string>> GetPermissionsAsync(
        int profileId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT a.idtag " +
            "FROM ca_permissoes p " +
            "INNER JOIN ca_areas a ON a.id_area = p.id_area " +
            "WHERE p.id_perfil = @profileId";
        command.Parameters.AddWithValue("@profileId", profileId);

        var permissions = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!reader.IsDBNull(0))
            {
                permissions.Add($"TAG:{reader.GetInt32(0)}");
            }
        }

        return permissions;
    }

    public async Task<LegacyLicenseStatus> GetLicenseStatusAsync(
        long companyId,
        string application,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT l.IDLICENCA, l.IDEMPRESA, l.K1, l.K2, l.K3, l.K4, l.K5, l.K6, l.K7, " +
            "e.NUCNPJ, CURDATE() " +
            "FROM licenca l " +
            "INNER JOIN empresa e ON e.IDEMPRESA = l.IDEMPRESA " +
            "WHERE l.IDEMPRESA = @companyId " +
            "LIMIT 1";
        command.Parameters.AddWithValue("@companyId", companyId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new LegacyLicenseStatus(
                false,
                false,
                false,
                LegacyLicenseResult.Missing);
        }

        var license = new LegacyLicenseData(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
            reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
            reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
            reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
            reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
            reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
            reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
            reader.IsDBNull(8) ? string.Empty : reader.GetString(8),
            reader.GetDateTime(10).Date,
            null);

        await reader.DisposeAsync();

        if (application.Equals("MANAGER", StringComparison.OrdinalIgnoreCase))
        {
            var periodic = await GetPeriodicValidationAsync(
                connection,
                companyId,
                cancellationToken);
            license = license with { PeriodicValidationDate = periodic };
        }

        if (!_licenseValidationEnabled)
        {
            return new LegacyLicenseStatus(
                true,
                false,
                false,
                LegacyLicenseResult.Inconsistent);
        }

        return new LegacyLicenseValidator().Validate(license, application);
    }

    private static async Task<string?> GetPeriodicValidationAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT valor FROM config " +
            "WHERE chave = @key AND IDEMPRESA = @companyId " +
            "LIMIT 1";
        command.Parameters.AddWithValue("@key", "VALIDACAO_PERIODICA");
        command.Parameters.AddWithValue("@companyId", companyId);

        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null || value is DBNull ? null : Convert.ToString(value);
    }

    private async Task<MySqlConnection> OpenConnectionAsync(
        CancellationToken cancellationToken)
    {
        var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
