using System.Globalization;
using Agilium.Manager.Application.Finance;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Finance;

public sealed class MySqlFinancialCategoryRepository : IFinancialCategoryRepository
{
    internal const string SelectPageSql =
        "SELECT C.IDCATEG, C.NMCATEG, C.STCATEG " +
        "FROM categ_financ AS C " +
        "WHERE (@status IS NULL OR C.STCATEG = @status) " +
        "AND (@pattern IS NULL OR C.NMCATEG LIKE @pattern) " +
        "ORDER BY C.NMCATEG, C.IDCATEG " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountPageSql =
        "SELECT COUNT(*) FROM categ_financ AS C " +
        "WHERE (@status IS NULL OR C.STCATEG = @status) " +
        "AND (@pattern IS NULL OR C.NMCATEG LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT C.IDCATEG, C.NMCATEG, C.STCATEG FROM categ_financ AS C " +
        "WHERE C.IDCATEG = @categoryId LIMIT 1";

    internal const string ExistsSql =
        "SELECT COUNT(*) FROM categ_financ WHERE IDCATEG = @categoryId";

    internal const string InUseSql =
        "SELECT (SELECT COUNT(*) FROM contas_pagar WHERE IDCATEG_FINANC = @categoryId) + " +
        "(SELECT COUNT(*) FROM contas_receber WHERE IDCATEG_FINANC = @categoryId)";

    internal const string InsertSql =
        "INSERT INTO categ_financ (IDCATEG, NMCATEG, STCATEG) VALUES (@id, @name, @status)";

    internal const string UpdateSql =
        "UPDATE categ_financ SET NMCATEG = @name, STCATEG = @status WHERE IDCATEG = @categoryId";

    internal const string DeleteSql =
        "DELETE FROM categ_financ WHERE IDCATEG = @categoryId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int ActiveStatus = 1;

    private readonly string _connectionString;

    public MySqlFinancialCategoryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<FinancialCategoryPage> GetPageAsync(
        FinancialCategoryQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountPageSql;
        AddListParameters(countCommand, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddListParameters(pageCommand, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<FinancialCategoryItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader));
        }

        return new FinancialCategoryPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<FinancialCategoryItem?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = categoryId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadItem(reader) : null;
    }

    public async Task<FinancialCategoryWriteResult> CreateAsync(
        FinancialCategoryWriteInput input,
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
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new FinancialCategoryWriteResult(
            FinancialCategoryOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinancialCategoryWriteResult> UpdateAsync(
        long categoryId,
        FinancialCategoryWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(connection, transaction, categoryId, cancellationToken))
        {
            return new FinancialCategoryWriteResult(FinancialCategoryOutcome.NotFound);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            command.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = categoryId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new FinancialCategoryWriteResult(
            FinancialCategoryOutcome.Success,
            categoryId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinancialCategoryWriteResult> DeleteAsync(
        long categoryId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(connection, transaction, categoryId, cancellationToken))
        {
            return new FinancialCategoryWriteResult(FinancialCategoryOutcome.NotFound);
        }

        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = InUseSql;
            countCommand.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = categoryId;
            var inUse = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new FinancialCategoryWriteResult(FinancialCategoryOutcome.InUse);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSql;
            command.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = categoryId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new FinancialCategoryWriteResult(FinancialCategoryOutcome.Success);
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
        long categoryId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ExistsSql;
        command.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = categoryId;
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
        string? pattern,
        FinancialCategoryQuery query)
    {
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static FinancialCategoryItem ReadItem(MySqlDataReader reader) =>
        new(
            reader.IsDBNull(0)
                ? string.Empty
                : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
            reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
            reader.IsDBNull(2)
                ? 0
                : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture));
}
