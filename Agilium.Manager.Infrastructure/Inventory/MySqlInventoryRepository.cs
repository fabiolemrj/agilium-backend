using System.Globalization;
using Agilium.Manager.Application.Inventory;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Inventory;

public sealed class MySqlInventoryRepository : IInventoryRepository
{
    internal const string SelectPageSql =
        "SELECT e.IDESTOQUE, e.DSESTOQUE, e.TPESTOQUE, e.NUCAPACIDADE, e.STESTOQUE, " +
        "(SELECT COUNT(*) FROM estoque_prod AS ep WHERE ep.IDESTOQUE = e.IDESTOQUE) " +
        "FROM estoque AS e " +
        "WHERE e.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR e.DSESTOQUE LIKE @pattern) " +
        "AND (@status IS NULL OR e.STESTOQUE = @status) " +
        "AND (@type IS NULL OR e.TPESTOQUE = @type) " +
        "ORDER BY e.DSESTOQUE " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM estoque AS e " +
        "WHERE e.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR e.DSESTOQUE LIKE @pattern) " +
        "AND (@status IS NULL OR e.STESTOQUE = @status) " +
        "AND (@type IS NULL OR e.TPESTOQUE = @type)";

    internal const string SelectByIdSql =
        "SELECT e.IDESTOQUE, e.DSESTOQUE, e.TPESTOQUE, e.NUCAPACIDADE, e.STESTOQUE, " +
        "(SELECT COUNT(*) FROM estoque_prod AS ep WHERE ep.IDESTOQUE = e.IDESTOQUE) " +
        "FROM estoque AS e " +
        "WHERE e.IDESTOQUE = @stockId AND e.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectForUpdateSql =
        "SELECT e.STESTOQUE, e.TPESTOQUE, e.NUCAPACIDADE FROM estoque AS e " +
        "WHERE e.IDESTOQUE = @stockId AND e.IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectStockExistsSql =
        "SELECT COUNT(*) FROM estoque WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId";

    internal const string StockInUseSql =
        "SELECT (SELECT COUNT(*) FROM estoque_prod WHERE IDESTOQUE = @stockId) " +
        "+ (SELECT COUNT(*) FROM estoquehst WHERE IDESTOQUE = @stockId) " +
        "+ (SELECT COUNT(*) FROM prod_composicao WHERE IDESTOQUE = @stockId)";

    internal const string InsertSql =
        "INSERT INTO estoque (IDESTOQUE, IDEMPRESA, DSESTOQUE, TPESTOQUE, NUCAPACIDADE, STESTOQUE) " +
        "VALUES (@id, @companyId, @description, @type, @capacity, @status)";

    internal const string UpdateSql =
        "UPDATE estoque SET DSESTOQUE = @description, TPESTOQUE = @type, " +
        "NUCAPACIDADE = @capacity, STESTOQUE = @status " +
        "WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM estoque WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const string SelectProductsSql =
        "SELECT p.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, ep.NUQTD, p.VLCUSTOMEDIO, p.VLULTIMACOMPRA " +
        "FROM estoque_prod AS ep " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = ep.IDPRODUTO " +
        "WHERE ep.IDESTOQUE = @stockId " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern) " +
        "ORDER BY p.NMPRODUTO " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountProductsSql =
        "SELECT COUNT(*) FROM estoque_prod AS ep " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = ep.IDPRODUTO " +
        "WHERE ep.IDESTOQUE = @stockId " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern)";

    internal const string SelectMovementsSql =
        "SELECT h.IDESTOQUEHST, h.DTHRHST, p.CDPRODUTO, p.NMPRODUTO, h.TPHST, h.QTDHST, " +
        "h.NMUSUARIO, h.DSHST " +
        "FROM estoquehst AS h " +
        "LEFT JOIN produto AS p ON p.IDPRODUTO = h.IDPRODUTO " +
        "WHERE h.IDESTOQUE = @stockId " +
        "ORDER BY h.DTHRHST DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountMovementsSql =
        "SELECT COUNT(*) FROM estoquehst AS h WHERE h.IDESTOQUE = @stockId";

    internal const string SelectCompositionSql =
        "SELECT c.IDCOMPOSICAO, p.CDPRODUTO, p.NMPRODUTO, pc.CDPRODUTO, pc.NMPRODUTO, " +
        "c.NUQTD, c.NUPRECO " +
        "FROM prod_composicao AS c " +
        "LEFT JOIN produto AS p ON p.IDPRODUTO = c.IDPRODUTO " +
        "LEFT JOIN produto AS pc ON pc.IDPRODUTO = c.IDPRODUTO_COMP " +
        "WHERE c.IDESTOQUE = @stockId " +
        "ORDER BY p.NMPRODUTO, pc.NMPRODUTO " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountCompositionSql =
        "SELECT COUNT(*) FROM prod_composicao AS c WHERE c.IDESTOQUE = @stockId";

    internal const int DefaultType = 1;
    internal const int DefaultActiveStatus = 1;
    internal const double DefaultCapacity = 0;

    private readonly string _connectionString;

    public MySqlInventoryRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<InventoryPage> GetPageAsync(
        long companyId,
        InventoryQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountSql;
        AddFilterParameters(countCommand, companyId, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddFilterParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<InventoryListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new InventoryPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<InventoryDetail?> GetByIdAsync(
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var item = ReadListItem(reader);
        return new InventoryDetail(
            item.StockId,
            item.Description,
            item.Type,
            item.Capacity,
            item.Status,
            item.ProductCount);
    }

    public async Task<InventoryWriteResult> CreateAsync(
        long companyId,
        InventoryWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var stockId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = stockId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                input.Description;
            insertCommand.Parameters.Add("@type", MySqlDbType.Int32).Value =
                input.Type ?? DefaultType;
            insertCommand.Parameters.Add("@capacity", MySqlDbType.Double).Value =
                input.Capacity ?? DefaultCapacity;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? DefaultActiveStatus;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryWriteResult(
            InventoryWriteOutcome.Success,
            stockId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<InventoryWriteResult> UpdateAsync(
        long companyId,
        long stockId,
        InventoryWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int existingStatus;
        int existingType;
        double existingCapacity;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectForUpdateSql;
            existingCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new InventoryWriteResult(InventoryWriteOutcome.NotFound);
            }

            existingStatus = reader.IsDBNull(0) ? DefaultActiveStatus : ReadInt32(reader, 0);
            existingType = reader.IsDBNull(1) ? DefaultType : ReadInt32(reader, 1);
            existingCapacity = reader.IsDBNull(2) ? DefaultCapacity : ReadDouble(reader, 2);
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            updateCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            updateCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                input.Description;
            updateCommand.Parameters.Add("@type", MySqlDbType.Int32).Value =
                input.Type ?? existingType;
            updateCommand.Parameters.Add("@capacity", MySqlDbType.Double).Value =
                input.Capacity ?? existingCapacity;
            updateCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? existingStatus;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryWriteResult(
            InventoryWriteOutcome.Success,
            stockId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<InventoryWriteResult> DeleteAsync(
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectStockExistsSql;
            existingCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var exists = Convert.ToInt64(
                await existingCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (exists == 0)
            {
                return new InventoryWriteResult(InventoryWriteOutcome.NotFound);
            }
        }

        await using (var usageCommand = connection.CreateCommand())
        {
            usageCommand.Transaction = transaction;
            usageCommand.CommandText = StockInUseSql;
            usageCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            var references = Convert.ToInt64(
                await usageCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (references > 0)
            {
                return new InventoryWriteResult(InventoryWriteOutcome.InUse);
            }
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteSql;
            deleteCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            deleteCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return new InventoryWriteResult(InventoryWriteOutcome.NotFound);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryWriteResult(
            InventoryWriteOutcome.Success,
            stockId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<InventoryProductPage?> GetProductsAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await StockExistsAsync(connection, companyId, stockId, cancellationToken))
        {
            return null;
        }

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountProductsSql;
        countCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        countCommand.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectProductsSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;
        var items = new List<InventoryProduct>(query.PageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new InventoryProduct(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadDouble(reader, 3),
                ReadDouble(reader, 4),
                ReadDouble(reader, 5)));
        }

        return new InventoryProductPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<InventoryMovementPage?> GetMovementsAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken)
    {
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await StockExistsAsync(connection, companyId, stockId, cancellationToken))
        {
            return null;
        }

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountMovementsSql;
        countCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectMovementsSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;
        var items = new List<InventoryMovement>(query.PageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new InventoryMovement(
                ReadInt64AsString(reader, 0),
                reader.IsDBNull(1) ? null : reader.GetDateTime(1),
                ReadString(reader, 2),
                ReadString(reader, 3),
                reader.IsDBNull(4) ? 0 : ReadInt32(reader, 4),
                ReadDouble(reader, 5),
                ReadString(reader, 6),
                ReadString(reader, 7)));
        }

        return new InventoryMovementPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<InventoryCompositionPage?> GetCompositionAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken)
    {
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await StockExistsAsync(connection, companyId, stockId, cancellationToken))
        {
            return null;
        }

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountCompositionSql;
        countCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectCompositionSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;
        var items = new List<InventoryComposition>(query.PageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new InventoryComposition(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1),
                ReadString(reader, 2),
                ReadString(reader, 3),
                ReadString(reader, 4),
                ReadDouble(reader, 5),
                ReadDouble(reader, 6)));
        }

        return new InventoryCompositionPage(items, query.Page, query.PageSize, totalCount);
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

    private static InventoryListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? DefaultType : ReadInt32(reader, 2),
            reader.IsDBNull(3) ? DefaultCapacity : ReadDouble(reader, 3),
            reader.IsDBNull(4) ? DefaultActiveStatus : ReadInt32(reader, 4),
            reader.IsDBNull(5) ? 0 : Convert.ToInt64(reader.GetValue(5), CultureInfo.InvariantCulture));

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        InventoryQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@type", MySqlDbType.Int32).Value =
            query.Type is null ? DBNull.Value : query.Type.Value;
    }

    private static async Task<bool> StockExistsAsync(
        MySqlConnection connection,
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectStockExistsSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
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

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    internal static int NullableToInt32(object? value) =>
        value is null or DBNull
            ? 0
            : Convert.ToInt32(value, CultureInfo.InvariantCulture);

    internal static double NullableToDouble(object? value) =>
        value is null or DBNull
            ? 0d
            : Convert.ToDouble(value, CultureInfo.InvariantCulture);

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        NullableToInt32(reader.GetValue(ordinal));

    private static double ReadDouble(MySqlDataReader reader, int ordinal) =>
        NullableToDouble(reader.GetValue(ordinal));
}
