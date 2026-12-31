using Agilium.Manager.Application.Audit;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Audit;

public sealed class MySqlAuditLogWriter : IAuditLogWriter
{
    internal const string InsertLogSql =
        "INSERT INTO log_sist (USUARIO, DESCR, TELA, CONTROLE, MAQUINA, DATA_LOG, HORA_LOG, SQL_log, so) " +
        "VALUES (@usuario, @descr, @tela, @controle, @maquina, CURDATE(), " +
        "TIME_FORMAT(NOW(), '%H:%i:%s'), @sql, @so)";

    private readonly string _connectionString;

    public MySqlAuditLogWriter(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task WriteAsync(AuditLogWriteEntry entry, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = InsertLogSql;
        command.Parameters.Add("@usuario", MySqlDbType.VarChar).Value =
            Truncate(entry.UserName, 50) ?? (object)DBNull.Value;
        command.Parameters.Add("@descr", MySqlDbType.Text).Value =
            entry.Description ?? string.Empty;
        command.Parameters.Add("@tela", MySqlDbType.VarChar).Value =
            Truncate(entry.Screen, 50) ?? (object)DBNull.Value;
        command.Parameters.Add("@controle", MySqlDbType.VarChar).Value =
            Truncate(entry.Control, 50) ?? (object)DBNull.Value;
        command.Parameters.Add("@maquina", MySqlDbType.VarChar).Value =
            Truncate(entry.Machine, 50) ?? (object)DBNull.Value;
        command.Parameters.Add("@sql", MySqlDbType.Text).Value =
            string.IsNullOrEmpty(entry.Sql) ? DBNull.Value : entry.Sql;
        command.Parameters.Add("@so", MySqlDbType.VarChar).Value =
            Truncate(entry.OperatingSystem, 255) ?? (object)DBNull.Value;

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string? Truncate(string? value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maximumLength ? trimmed : trimmed[..maximumLength];
    }
}
