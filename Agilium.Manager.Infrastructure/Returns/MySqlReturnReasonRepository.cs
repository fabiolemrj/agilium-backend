using System.Globalization;
using Agilium.Manager.Application.Returns;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Returns;

public sealed class MySqlReturnReasonRepository : IReturnReasonRepository
{
    internal const string SelectPageSql =
        "SELECT M.IDMOTDEV, M.DSMOTDEV, M.STMOTDEV, " +
        "(SELECT COUNT(*) FROM devolucao AS D WHERE D.IDMOTDEV = M.IDMOTDEV) " +
        "FROM motivo_devolucao AS M " +
        "WHERE M.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR M.STMOTDEV = @status) " +
        "AND (@pattern IS NULL OR M.DSMOTDEV LIKE @pattern) " +
        "ORDER BY M.DSMOTDEV " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountPageSql =
        "SELECT COUNT(*) FROM motivo_devolucao AS M " +
        "WHERE M.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR M.STMOTDEV = @status) " +
        "AND (@pattern IS NULL OR M.DSMOTDEV LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT M.IDMOTDEV, M.DSMOTDEV, M.STMOTDEV, " +
        "(SELECT COUNT(*) FROM devolucao AS D WHERE D.IDMOTDEV = M.IDMOTDEV) " +
        "FROM motivo_devolucao AS M " +
        "WHERE M.IDMOTDEV = @reasonId AND M.IDEMPRESA = @companyId LIMIT 1";

    internal const string ExistsSql =
        "SELECT COUNT(*) FROM motivo_devolucao " +
        "WHERE IDMOTDEV = @reasonId AND IDEMPRESA = @companyId";

    internal const string InUseSql =
        "SELECT COUNT(*) FROM devolucao WHERE IDMOTDEV = @reasonId";

    internal const string InsertSql =
        "INSERT INTO motivo_devolucao (IDMOTDEV, IDEMPRESA, DSMOTDEV, STMOTDEV) " +
        "VALUES (@id, @companyId, @name, @status)";

    internal const string UpdateSql =
        "UPDATE motivo_devolucao SET DSMOTDEV = @name, STMOTDEV = @status " +
        "WHERE IDMOTDEV = @reasonId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM motivo_devolucao WHERE IDMOTDEV = @reasonId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int ActiveStatus = 1;

    private readonly string _connectionString;

    public MySqlReturnReasonRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<ReturnReasonPage> GetPageAsync(
        long companyId,
        ReturnReasonQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountPageSql;
        AddListParameters(countCommand, companyId, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddListParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<ReturnReasonItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader));
        }

        return new ReturnReasonPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<ReturnReasonItem?> GetByIdAsync(
        long companyId,
        long reasonId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = reasonId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadItem(reader) : null;
    }

    public async Task<ReturnReasonWriteResult> CreateAsync(
        long companyId,
        ReturnReasonWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var id = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReturnReasonWriteResult(
            ReturnReasonOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ReturnReasonWriteResult> UpdateAsync(
        long companyId,
        long reasonId,
        ReturnReasonWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(connection, transaction, companyId, reasonId, cancellationToken))
        {
            return new ReturnReasonWriteResult(ReturnReasonOutcome.NotFound);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            command.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = reasonId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReturnReasonWriteResult(
            ReturnReasonOutcome.Success,
            reasonId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ReturnReasonWriteResult> DeleteAsync(
        long companyId,
        long reasonId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(connection, transaction, companyId, reasonId, cancellationToken))
        {
            return new ReturnReasonWriteResult(ReturnReasonOutcome.NotFound);
        }

        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = InUseSql;
            countCommand.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = reasonId;
            var inUse = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new ReturnReasonWriteResult(ReturnReasonOutcome.InUse);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSql;
            command.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = reasonId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReturnReasonWriteResult(ReturnReasonOutcome.Success);
    }

    internal static string? BuildSearchPattern(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        var escaped = search.Trim()
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
        return $"%{escaped}%";
    }

    private static async Task<bool> ExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long reasonId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ExistsSql;
        command.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = reasonId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<long> NextUuidAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectUuidShortSql;
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        ReturnReasonQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static ReturnReasonItem ReadItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture),
            Convert.ToInt64(reader.GetValue(3), CultureInfo.InvariantCulture));

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
