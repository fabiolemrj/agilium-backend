using System.Globalization;
using Agilium.Manager.Application.Companies;
using Agilium.Manager.Infrastructure.Users;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Companies;

public sealed class MySqlCompanyDirectoryRepository : ICompanyDirectoryRepository
{
    internal const string ListSql =
        "SELECT e.IDEMPRESA, e.NMFANTASIA, COUNT(a.IDUSUARIO) " +
        "FROM empresa AS e " +
        "LEFT JOIN emp_auth AS a ON a.IDEMPRESA = e.IDEMPRESA " +
        "GROUP BY e.IDEMPRESA, e.NMFANTASIA " +
        "ORDER BY e.NMFANTASIA, e.IDEMPRESA";

    internal const string SelectCompanySql =
        "SELECT IDEMPRESA, NMFANTASIA FROM empresa WHERE IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectUsersSql =
        "SELECT u.id_usuario, u.nome, u.usuario, u.ativo " +
        "FROM emp_auth AS a " +
        "INNER JOIN ca_usuarios AS u ON u.id_usuario = a.IDUSUARIO " +
        "WHERE a.IDEMPRESA = @companyId " +
        "ORDER BY u.nome, u.id_usuario";

    private readonly string _connectionString;

    public MySqlCompanyDirectoryRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<IReadOnlyList<CompanySummary>> ListAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = ListSql;

        var items = new List<CompanySummary>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var companyId = Convert.ToInt64(
                reader.GetValue(0),
                CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            var displayName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var authorizedCount = Convert.ToInt64(
                reader.GetValue(2),
                CultureInfo.InvariantCulture);

            items.Add(new CompanySummary(companyId, displayName, authorizedCount));
        }

        return items;
    }

    public async Task<CompanyUsers?> GetUsersAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var companyCommand = connection.CreateCommand();
        companyCommand.CommandText = SelectCompanySql;
        companyCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        string displayName;
        await using (var companyReader = await companyCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await companyReader.ReadAsync(cancellationToken))
            {
                return null;
            }

            displayName = companyReader.IsDBNull(1) ? string.Empty : companyReader.GetString(1);
        }

        await using var usersCommand = connection.CreateCommand();
        usersCommand.CommandText = SelectUsersSql;
        usersCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var users = new List<CompanyUserEntry>();
        await using var reader = await usersCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var userId = reader.GetInt64(0).ToString(CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var userName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            var active = MySqlUserDirectoryRepository.IsActiveStatus(
                reader.IsDBNull(3) ? null : reader.GetString(3));

            users.Add(new CompanyUserEntry(userId, name, userName, active));
        }

        return new CompanyUsers(
            companyId.ToString(CultureInfo.InvariantCulture),
            displayName,
            users);
    }
}
