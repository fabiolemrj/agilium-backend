using System.Globalization;
using System.Text;
using Agilium.Manager.Application.Audit;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Audit;

public sealed class MySqlAuditLogRepository : IAuditLogRepository
{
    internal const string SelectLogColumnsSql =
        "ID_LOG, USUARIO, DESCR, TELA, CONTROLE, MAQUINA, DATA_LOG, HORA_LOG, " +
        "CASE WHEN SQL_LOG IS NULL OR SQL_LOG = '' THEN 0 ELSE 1 END AS TEM_SQL";

    internal const string SelectErrorColumnsSql =
        "ID_LOGERRO, USUARIO, ERRO, TIPO, TELA, CONTROLE, MAQUINA, DATA_ERRO, HORA_ERRO, " +
        "CASE WHEN SQL_ERRO IS NULL OR SQL_ERRO = '' THEN 0 ELSE 1 END AS TEM_SQL";

    internal const string DeleteCleanableSql =
        "DELETE FROM log_sist WHERE DATA_LOG < @cutoff " +
        "AND DESCR NOT LIKE '%logon%' AND DESCR NOT LIKE '%logoff%'";

    internal const string SelectCleanableSql =
        "SELECT ID_LOG, USUARIO, DESCR, TELA, CONTROLE, MAQUINA, DATA_LOG, HORA_LOG, SQL_LOG, SO " +
        "FROM log_sist WHERE DATA_LOG < @cutoff " +
        "AND DESCR NOT LIKE '%logon%' AND DESCR NOT LIKE '%logoff%' " +
        "ORDER BY DATA_LOG, HORA_LOG, ID_LOG";

    private readonly string _connectionString;

    public MySqlAuditLogRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<AuditLogPage> GetPageAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        var filter = new SqlFilter(query.Search, query.User, query.From, query.To);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var totalCount = await CountAsync(connection, filter, cancellationToken);
        var items = new List<AuditLogItem>(query.PageSize);

        await using var command = connection.CreateCommand();
        command.CommandText =
            $"SELECT {SelectLogColumnsSql} FROM log_sist{filter.Where} " +
            "ORDER BY DATA_LOG DESC, HORA_LOG DESC, ID_LOG DESC LIMIT @limit OFFSET @offset";
        filter.AddParameters(command);
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int32).Value = (query.Page - 1) * query.PageSize;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new AuditLogItem(
                reader.GetInt64(0),
                ReadString(reader, 1),
                ReadString(reader, 2),
                ReadString(reader, 3),
                ReadString(reader, 4),
                ReadString(reader, 5),
                ReadDate(reader, 6),
                ReadString(reader, 7),
                reader.GetInt64(8) != 0));
        }

        return new AuditLogPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<AuditLogDetail?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT ID_LOG, USUARIO, DESCR, TELA, CONTROLE, MAQUINA, DATA_LOG, HORA_LOG, SQL_LOG, SO " +
            "FROM log_sist WHERE ID_LOG = @id";
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new AuditLogDetail(
            reader.GetInt64(0),
            ReadString(reader, 1),
            ReadString(reader, 2),
            ReadString(reader, 3),
            ReadString(reader, 4),
            ReadString(reader, 5),
            ReadDate(reader, 6),
            ReadString(reader, 7),
            ReadString(reader, 8),
            ReadString(reader, 9));
    }

    public async Task<AuditErrorPage> GetErrorPageAsync(
        AuditErrorQuery query,
        CancellationToken cancellationToken)
    {
        var filter = new SqlFilter(query.Search, query.User, query.From, query.To, IsError: true);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var totalCount = await CountAsync(connection, filter, cancellationToken);
        var items = new List<AuditErrorItem>(query.PageSize);

        await using var command = connection.CreateCommand();
        command.CommandText =
            $"SELECT {SelectErrorColumnsSql} FROM logerro{filter.Where} " +
            "ORDER BY DATA_ERRO DESC, HORA_ERRO DESC, ID_LOGERRO DESC LIMIT @limit OFFSET @offset";
        filter.AddParameters(command);
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int32).Value = (query.Page - 1) * query.PageSize;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new AuditErrorItem(
                reader.GetInt64(0),
                ReadString(reader, 1),
                ReadString(reader, 2),
                ReadString(reader, 3),
                ReadString(reader, 4),
                ReadString(reader, 5),
                ReadString(reader, 6),
                ReadDate(reader, 7),
                ReadString(reader, 8),
                reader.GetInt64(9) != 0));
        }

        return new AuditErrorPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<AuditErrorDetail?> GetErrorByIdAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT ID_LOGERRO, USUARIO, ERRO, TIPO, TELA, CONTROLE, MAQUINA, DATA_ERRO, HORA_ERRO, SQL_ERRO " +
            "FROM logerro WHERE ID_LOGERRO = @id";
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new AuditErrorDetail(
            reader.GetInt64(0),
            ReadString(reader, 1),
            ReadString(reader, 2),
            ReadString(reader, 3),
            ReadString(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            ReadDate(reader, 7),
            ReadString(reader, 8),
            ReadString(reader, 9));
    }

    public async Task<AuditLogExport> ExportAsync(
        AuditLogExportQuery query,
        string? actorName,
        CancellationToken cancellationToken)
    {
        var filter = new SqlFilter(query.Search, query.User, query.From, query.To);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT ID_LOG, USUARIO, DESCR, TELA, CONTROLE, MAQUINA, DATA_LOG, HORA_LOG, SQL_LOG, SO " +
            $"FROM log_sist{filter.Where} " +
            "ORDER BY DATA_LOG DESC, HORA_LOG DESC, ID_LOG DESC LIMIT @limit";
        filter.AddParameters(command);
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value = AuditLogRules.MaximumExportRows;

        var builder = new StringBuilder();
        builder.AppendLine("ID;USUARIO;DESCRICAO;TELA;CONTROLE;MAQUINA;DATA;HORA;SISTEMA_OPERACIONAL;SQL");

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var columns = new[]
            {
                reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadString(reader, 3) ?? string.Empty,
                ReadString(reader, 4) ?? string.Empty,
                ReadString(reader, 5) ?? string.Empty,
                ReadDate(reader, 6)?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty,
                ReadString(reader, 7) ?? string.Empty,
                ReadString(reader, 9) ?? string.Empty,
                ReadString(reader, 8) ?? string.Empty
            };
            builder.AppendLine(string.Join(';', columns.Select(ToCsvField)));
        }

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        return new AuditLogExport(
            $"log_sistema_{timestamp}.csv",
            "text/csv",
            builder.ToString());
    }

    public async Task<AuditLogClearResult> ClearAsync(
        string? actorName,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTime.Now;
        var cutoff = AuditLogRules.CurrentMonthCutoff(DateOnly.FromDateTime(startedAt));

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var rows = new List<string>();
        await using (var select = connection.CreateCommand())
        {
            select.Transaction = transaction;
            select.CommandText = SelectCleanableSql;
            select.Parameters.Add("@cutoff", MySqlDbType.Date).Value =
                cutoff.ToDateTime(TimeOnly.MinValue);
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var values = new[]
                {
                    reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                    ReadString(reader, 1) ?? string.Empty,
                    ReadString(reader, 2) ?? string.Empty,
                    ReadString(reader, 3) ?? string.Empty,
                    ReadString(reader, 4) ?? string.Empty,
                    ReadString(reader, 5) ?? string.Empty,
                    ReadDate(reader, 6)?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty,
                    ReadString(reader, 7) ?? string.Empty,
                    ReadString(reader, 8) ?? string.Empty,
                    ReadString(reader, 9) ?? string.Empty
                };
                rows.Add("25|" + string.Join('|', values.Select(ToPipeField)));
            }
        }

        int deleted;
        await using (var delete = connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = DeleteCleanableSql;
            delete.Parameters.Add("@cutoff", MySqlDbType.Date).Value =
                cutoff.ToDateTime(TimeOnly.MinValue);
            deleted = await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        var builder = new StringBuilder();
        builder.Append("10|log_sist|")
            .Append(startedAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture))
            .Append('|')
            .AppendLine(ToPipeField(actorName ?? string.Empty));
        builder.AppendLine("20|ID_LOG|USUARIO|DESCR|TELA|CONTROLE|MAQUINA|DATA_LOG|HORA_LOG|SQL_LOG|SO");
        builder.AppendLine("21|14|1|16|1|1|1|9|1|16|1");
        foreach (var row in rows)
        {
            builder.AppendLine(row);
        }

        builder.Append("90|")
            .Append(rows.Count.ToString(CultureInfo.InvariantCulture))
            .Append('|')
            .AppendLine((DateTime.Now - startedAt).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture));

        return new AuditLogClearResult(
            cutoff,
            rows.Count,
            deleted,
            $"log_sistema_{cutoff:yyyyMMdd}.txt",
            builder.ToString());
    }

    private static async Task<long> CountAsync(
        MySqlConnection connection,
        SqlFilter filter,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {filter.TableName}{filter.Where}";
        filter.AddParameters(command);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static string EscapeLike(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);

    private static string ToCsvField(string value)
    {
        if (value.Contains(';', StringComparison.Ordinal)
            || value.Contains('"', StringComparison.Ordinal)
            || value.Contains('\n', StringComparison.Ordinal)
            || value.Contains('\r', StringComparison.Ordinal))
        {
            return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        return value;
    }

    private static string ToPipeField(string value) => value
        .Replace("\r\n", " ", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal)
        .Replace("|", "_", StringComparison.Ordinal);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateOnly? ReadDate(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : DateOnly.FromDateTime(reader.GetDateTime(ordinal));

    private sealed record SqlFilter(
        string? Search,
        string? User,
        DateOnly? From,
        DateOnly? To,
        bool IsError = false)
    {
        public string TableName => IsError ? "logerro" : "log_sist";

        public string Where
        {
            get
            {
                var clauses = new List<string>();
                if (!string.IsNullOrWhiteSpace(Search))
                {
                    clauses.Add(IsError
                        ? "(ERRO LIKE @search OR TIPO LIKE @search OR USUARIO LIKE @search OR TELA LIKE @search)"
                        : "(DESCR LIKE @search OR USUARIO LIKE @search OR TELA LIKE @search)");
                }

                if (!string.IsNullOrWhiteSpace(User))
                {
                    clauses.Add("USUARIO LIKE @user");
                }

                var dateColumn = IsError ? "DATA_ERRO" : "DATA_LOG";
                if (From.HasValue)
                {
                    clauses.Add($"{dateColumn} >= @from");
                }

                if (To.HasValue)
                {
                    clauses.Add($"{dateColumn} <= @to");
                }

                return clauses.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", clauses);
            }
        }

        public void AddParameters(MySqlCommand command)
        {
            if (!string.IsNullOrWhiteSpace(Search))
            {
                command.Parameters.Add("@search", MySqlDbType.VarChar).Value =
                    $"%{EscapeLike(Search.Trim())}%";
            }

            if (!string.IsNullOrWhiteSpace(User))
            {
                command.Parameters.Add("@user", MySqlDbType.VarChar).Value =
                    $"%{EscapeLike(User.Trim())}%";
            }

            if (From.HasValue)
            {
                command.Parameters.Add("@from", MySqlDbType.Date).Value =
                    From.Value.ToDateTime(TimeOnly.MinValue);
            }

            if (To.HasValue)
            {
                command.Parameters.Add("@to", MySqlDbType.Date).Value =
                    To.Value.ToDateTime(TimeOnly.MinValue);
            }
        }
    }
}
