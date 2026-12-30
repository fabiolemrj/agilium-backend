using System.Globalization;
using Agilium.Manager.Application.Settings;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Settings;

public sealed class MySqlManagerSettingsRepository : IManagerSettingsRepository
{
    internal const string SelectConfigSql =
        "SELECT CHAVE, VALOR FROM config WHERE IDEMPRESA = @companyId";

    private readonly string _connectionString;

    public MySqlManagerSettingsRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<ManagerSettings> GetAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var values = await SelectConfigAsync(connection, companyId, cancellationToken);
        var groups = ManagerSettingsCatalog.Groups
            .Select(definition => ManagerSettingsCatalog.BuildGroup(definition, values))
            .ToList();

        return new ManagerSettings(companyId.ToString(CultureInfo.InvariantCulture), groups);
    }

    private static async Task<Dictionary<string, string?>> SelectConfigAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectConfigSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.IsDBNull(0))
            {
                continue;
            }

            var key = reader.GetString(0).Trim();
            if (key.Length == 0)
            {
                continue;
            }

            values[key] = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        return values;
    }
}
