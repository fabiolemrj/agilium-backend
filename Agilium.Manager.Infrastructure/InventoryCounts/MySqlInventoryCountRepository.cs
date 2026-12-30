using System.Globalization;
using Agilium.Manager.Application.InventoryCounts;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.InventoryCounts;

public sealed class MySqlInventoryCountRepository : IInventoryCountRepository
{
    internal const string SelectPageSql =
        "SELECT i.IDINVENT, i.CDINVENT, i.DSINVENT, i.DTINVENT, i.STINVENT, i.TPANALISE, " +
        "i.IDESTOQUE, e.DSESTOQUE, " +
        "(SELECT COUNT(*) FROM inventario_item AS it WHERE it.IDINVENT = i.IDINVENT), " +
        "(SELECT COUNT(*) FROM inventario_item AS it WHERE it.IDINVENT = i.IDINVENT " +
        "AND it.DTHRANALISE IS NOT NULL) " +
        "FROM inventario AS i " +
        "LEFT JOIN estoque AS e ON e.IDESTOQUE = i.IDESTOQUE " +
        "WHERE i.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR i.STINVENT = @status) " +
        "AND (@pattern IS NULL OR i.CDINVENT LIKE @pattern OR i.DSINVENT LIKE @pattern " +
        "OR e.DSESTOQUE LIKE @pattern OR DATE_FORMAT(i.DTINVENT, '%d/%m/%Y') LIKE @pattern) " +
        "ORDER BY i.DTINVENT, i.CDINVENT " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM inventario AS i " +
        "LEFT JOIN estoque AS e ON e.IDESTOQUE = i.IDESTOQUE " +
        "WHERE i.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR i.STINVENT = @status) " +
        "AND (@pattern IS NULL OR i.CDINVENT LIKE @pattern OR i.DSINVENT LIKE @pattern " +
        "OR e.DSESTOQUE LIKE @pattern OR DATE_FORMAT(i.DTINVENT, '%d/%m/%Y') LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT i.IDINVENT, i.CDINVENT, i.DSINVENT, i.DTINVENT, i.STINVENT, i.TPANALISE, " +
        "i.IDESTOQUE, e.DSESTOQUE, i.DSOBS, " +
        "(SELECT COUNT(*) FROM inventario_item AS it WHERE it.IDINVENT = i.IDINVENT), " +
        "(SELECT COUNT(*) FROM inventario_item AS it WHERE it.IDINVENT = i.IDINVENT " +
        "AND it.DTHRANALISE IS NOT NULL) " +
        "FROM inventario AS i " +
        "LEFT JOIN estoque AS e ON e.IDESTOQUE = i.IDESTOQUE " +
        "WHERE i.IDINVENT = @countId AND i.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectForUpdateSql =
        "SELECT i.STINVENT, i.TPANALISE, i.IDESTOQUE, i.DTINVENT FROM inventario AS i " +
        "WHERE i.IDINVENT = @countId AND i.IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectExistsSql =
        "SELECT COUNT(*) FROM inventario WHERE IDINVENT = @countId AND IDEMPRESA = @companyId";

    internal const string SelectStockExistsSql =
        "SELECT COUNT(*) FROM estoque WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDINVENT AS UNSIGNED)), 0) FROM inventario " +
        "WHERE IDEMPRESA = @companyId";

    internal const string SelectNextLossCodeSql =
        "SELECT COALESCE(MAX(CAST(CDPERDA AS UNSIGNED)), 0) FROM perda " +
        "WHERE IDEMPRESA = @companyId";

    internal const string InsertSql =
        "INSERT INTO inventario (IDINVENT, IDEMPRESA, IDESTOQUE, CDINVENT, DSINVENT, " +
        "DTINVENT, STINVENT, DSOBS, TPANALISE) " +
        "VALUES (@id, @companyId, @stockId, @code, @description, @date, @status, " +
        "@observation, @analysisType)";

    internal const string UpdateSql =
        "UPDATE inventario SET IDESTOQUE = @stockId, DSINVENT = @description, " +
        "DTINVENT = @date, TPANALISE = @analysisType, DSOBS = @observation " +
        "WHERE IDINVENT = @countId AND IDEMPRESA = @companyId";

    internal const string UpdateStatusSql =
        "UPDATE inventario SET STINVENT = @status " +
        "WHERE IDINVENT = @countId AND IDEMPRESA = @companyId";

    internal const string UpdateStockQuantitiesSql =
        "UPDATE inventario_item AS it " +
        "INNER JOIN inventario AS i ON i.IDINVENT = it.IDINVENT AND i.IDEMPRESA = @companyId " +
        "INNER JOIN estoque_prod AS ep ON ep.IDPRODUTO = it.IDPRODUTO " +
        "AND ep.IDESTOQUE = i.IDESTOQUE " +
        "SET it.NUQTDESTOQUE = ep.NUQTD, it.DTHRANALISE = NOW(), " +
        "it.IDUSUARIOANALISE = @userId " +
        "WHERE it.IDINVENT = @countId";

    internal const string CountPendingItemsSql =
        "SELECT COUNT(*) FROM inventario_item " +
        "WHERE IDINVENT = @countId AND DTHRANALISE IS NULL";

    internal const string SelectItemsForFinishSql =
        "SELECT it.IDINVENTITEM, it.IDPRODUTO, it.NUQTDESTOQUE, it.NUQTDANALISE, " +
        "i.IDESTOQUE, i.CDINVENT, i.IDEMPRESA, p.CTPRODUTO, p.VLCUSTOMEDIO " +
        "FROM inventario AS i " +
        "INNER JOIN inventario_item AS it ON it.IDINVENT = i.IDINVENT " +
        "LEFT JOIN produto AS p ON p.IDPRODUTO = it.IDPRODUTO " +
        "WHERE i.IDINVENT = @countId " +
        "ORDER BY it.IDINVENTITEM";

    internal const string UpdateItemCostSql =
        "UPDATE inventario_item SET VLCUSTOMEDIO = @cost WHERE IDINVENTITEM = @itemId";

    internal const string InsertLossSql =
        "INSERT INTO perda (IDPERDA, IDEMPRESA, IDESTOQUE, IDPRODUTO, IDUSUARIO, CDPERDA, " +
        "DTHRPERDA, TPPERDA, NUQTDPERDA, DSOBS, TPMOV) " +
        "VALUES (@id, @companyId, @stockId, @productId, @userId, @code, NOW(), @type, " +
        "@quantity, @observation, @movement)";

    internal const string UpdateLossHistorySql =
        "UPDATE perda SET IDESTOQUEHST = @historyId WHERE IDPERDA = @lossId";

    internal const string SelectStockProductSql =
        "SELECT IDESTOQUE_PROD FROM estoque_prod " +
        "WHERE IDESTOQUE = @stockId AND IDPRODUTO = @productId LIMIT 1";

    internal const string InsertStockProductSql =
        "INSERT INTO estoque_prod (IDESTOQUE_PROD, IDESTOQUE, IDPRODUTO, NUQTD) " +
        "VALUES (@stockProductId, @stockId, @productId, @quantity)";

    internal const string IncreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD + @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string DecreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD - @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string InsertStockHistorySql =
        "INSERT INTO estoquehst (IDESTOQUEHST, IDESTOQUE, IDPRODUTO, IDITEM, DTHRHST, " +
        "NMUSUARIO, TPHST, DSHST, QTDHST) " +
        "VALUES (@historyId, @stockId, @productId, NULL, NOW(), @userName, @type, " +
        "@description, @quantity)";

    internal const string SelectItemsSql =
        "SELECT it.IDINVENTITEM, it.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, g.NMGRUPO, " +
        "COALESCE(f.NMFUNC, u.NOME), it.DTHRANALISE, it.NUQTDANALISE, it.NUQTDESTOQUE, " +
        "it.VLCUSTOMEDIO " +
        "FROM inventario_item AS it " +
        "INNER JOIN inventario AS i ON i.IDINVENT = it.IDINVENT AND i.IDEMPRESA = @companyId " +
        "LEFT JOIN produto AS p ON p.IDPRODUTO = it.IDPRODUTO " +
        "LEFT JOIN prod_grupo AS g ON g.IDGRUPO = p.IDGRUPO " +
        "LEFT JOIN funcionario AS f ON f.IDUSUARIO = it.IDUSUARIOANALISE " +
        "LEFT JOIN ca_usuarios AS u ON u.ID_USUARIO = it.IDUSUARIOANALISE " +
        "WHERE it.IDINVENT = @countId " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern) " +
        "ORDER BY p.NMPRODUTO, it.IDINVENTITEM " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountItemsSql =
        "SELECT COUNT(*) FROM inventario_item AS it " +
        "INNER JOIN inventario AS i ON i.IDINVENT = it.IDINVENT AND i.IDEMPRESA = @companyId " +
        "LEFT JOIN produto AS p ON p.IDPRODUTO = it.IDPRODUTO " +
        "WHERE it.IDINVENT = @countId " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern)";

    internal const string SelectProductsSql =
        "SELECT DISTINCT p.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, g.NMGRUPO " +
        "FROM produto AS p " +
        "LEFT JOIN prod_barra AS pb ON pb.IDPRODUTO = p.IDPRODUTO " +
        "LEFT JOIN prod_grupo AS g ON g.IDGRUPO = p.IDGRUPO " +
        "WHERE p.STPRODUTO = 1 AND p.IDEMPRESA = @companyId " +
        "AND (@groupId IS NULL OR p.IDGRUPO = @groupId) " +
        "AND p.IDPRODUTO NOT IN (SELECT it.IDPRODUTO FROM inventario_item AS it " +
        "WHERE it.IDINVENT = @countId) " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern " +
        "OR pb.CDBARRA LIKE @pattern) " +
        "ORDER BY p.NMPRODUTO " +
        "LIMIT @limit";

    internal const string SelectLookupStocksSql =
        "SELECT IDESTOQUE, DSESTOQUE FROM estoque " +
        "WHERE IDEMPRESA = @companyId AND STESTOQUE = 1 ORDER BY DSESTOQUE";

    internal const string SelectLookupGroupsSql =
        "SELECT IDGRUPO, NMGRUPO FROM prod_grupo " +
        "WHERE IDEMPRESA = @companyId AND STATIVO = 1 ORDER BY NMGRUPO";

    internal const string SelectStockProductsSql =
        "SELECT ep.IDPRODUTO FROM estoque_prod AS ep " +
        "INNER JOIN inventario AS i ON i.IDESTOQUE = ep.IDESTOQUE " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = ep.IDPRODUTO " +
        "WHERE ep.IDESTOQUE = @stockId AND i.IDINVENT = @countId";

    internal const string SelectItemExistsSql =
        "SELECT COUNT(*) FROM inventario_item WHERE IDINVENT = @countId AND IDPRODUTO = @productId";

    internal const string SelectExistingProductsSql =
        "SELECT IDPRODUTO FROM inventario_item WHERE IDINVENT = @countId";

    internal const string SelectCompanyProductsSql =
        "SELECT IDPRODUTO FROM produto WHERE IDEMPRESA = @companyId AND IDPRODUTO IN (@productIds)";

    internal const string InsertItemSql =
        "INSERT INTO inventario_item (IDINVENTITEM, IDINVENT, IDPRODUTO) " +
        "VALUES (@itemId, @countId, @productId)";

    internal const string UpdateItemAnalysisSql =
        "UPDATE inventario_item AS it " +
        "INNER JOIN inventario AS i ON i.IDINVENT = it.IDINVENT AND i.IDEMPRESA = @companyId " +
        "SET it.DTHRANALISE = NOW(), it.NUQTDANALISE = @quantity, " +
        "it.IDUSUARIOANALISE = @userId " +
        "WHERE it.IDINVENTITEM = @itemId AND it.IDINVENT = @countId";

    internal const string DeleteItemSql =
        "DELETE it FROM inventario_item AS it " +
        "INNER JOIN inventario AS i ON i.IDINVENT = it.IDINVENT AND i.IDEMPRESA = @companyId " +
        "WHERE it.IDINVENTITEM = @itemId AND it.IDINVENT = @countId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int LossTypeBalanceAdjustment = 4;
    internal const int MovementLoss = 1;
    internal const int MovementSurplus = 2;
    internal const int StockHistoryEntry = 1;
    internal const int StockHistoryExit = 2;
    internal const int MaximumHistoryDescriptionLength = 250;
    internal const int MaximumLossObservationLength = 200;
    internal const int MaximumProductOptions = 200;

    private readonly string _connectionString;

    public MySqlInventoryCountRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<InventoryCountPage> GetPageAsync(
        long companyId,
        InventoryCountQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountSql;
        AddListParameters(countCommand, companyId, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddListParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<InventoryCountListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new InventoryCountPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<InventoryCountDetail?> GetByIdAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new InventoryCountDetail(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            reader.IsDBNull(3) ? null : reader.GetDateTime(3),
            reader.IsDBNull(4) ? InventoryCountStatus.Open : ReadInt32(reader, 4),
            reader.IsDBNull(5) ? InventoryCountAnalysisType.Manual : ReadInt32(reader, 5),
            ReadInt64AsString(reader, 6),
            ReadString(reader, 7) ?? string.Empty,
            ReadString(reader, 8),
            reader.IsDBNull(9) ? 0 : ReadInt32(reader, 9),
            reader.IsDBNull(10) ? 0 : ReadInt32(reader, 10));
    }

    public async Task<InventoryCountLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var stocks = new List<InventoryCountStockOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectLookupStocksSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                stocks.Add(new InventoryCountStockOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty));
            }
        }

        var groups = new List<InventoryCountGroupOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectLookupGroupsSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                groups.Add(new InventoryCountGroupOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty));
            }
        }

        return new InventoryCountLookups([.. stocks], [.. groups]);
    }

    public async Task<InventoryCountProductOption[]?> SearchProductsAsync(
        long companyId,
        long countId,
        string? search,
        long? groupId,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(search);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await CountExistsAsync(connection, null, companyId, countId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectProductsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value =
            groupId is null ? DBNull.Value : groupId.Value;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value = MaximumProductOptions;
        var options = new List<InventoryCountProductOption>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            options.Add(new InventoryCountProductOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadString(reader, 3)));
        }

        return [.. options];
    }

    public async Task<InventoryCountItemPage?> GetItemsAsync(
        long companyId,
        long countId,
        InventoryCountItemQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await CountExistsAsync(connection, null, companyId, countId, cancellationToken))
        {
            return null;
        }

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountItemsSql;
        countCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        countCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        countCommand.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectItemsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;
        var items = new List<InventoryCountItem>(query.PageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader));
        }

        return new InventoryCountItemPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<InventoryCountWriteResult> CreateAsync(
        long companyId,
        InventoryCountWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await StockExistsAsync(
                connection,
                transaction,
                companyId,
                input.StockId,
                cancellationToken))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.StockNotFound);
        }

        var countId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = FormatCode(
            await NextCodeValueAsync(
                connection,
                transaction,
                SelectNextCodeSql,
                companyId,
                cancellationToken) + 1);

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = countId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = input.StockId;
            command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            command.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                input.Description;
            command.Parameters.Add("@date", MySqlDbType.Date).Value =
                (input.Date ?? DateTime.Today).Date;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value =
                InventoryCountStatus.Open;
            command.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                input.Observation is null ? DBNull.Value : input.Observation;
            command.Parameters.Add("@analysisType", MySqlDbType.Int32).Value =
                input.AnalysisType ?? InventoryCountAnalysisType.Manual;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<InventoryCountWriteResult> UpdateAsync(
        long companyId,
        long countId,
        InventoryCountWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status != InventoryCountStatus.Open)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable);
        }

        if (!await StockExistsAsync(
                connection,
                transaction,
                companyId,
                input.StockId,
                cancellationToken))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.StockNotFound);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = input.StockId;
            command.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                input.Description;
            command.Parameters.Add("@date", MySqlDbType.Date).Value =
                (input.Date ?? current.Date ?? DateTime.Today).Date;
            command.Parameters.Add("@analysisType", MySqlDbType.Int32).Value =
                input.AnalysisType ?? current.AnalysisType;
            command.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                input.Observation is null ? DBNull.Value : input.Observation;
            command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture));
    }

    public Task<InventoryCountWriteResult> CancelAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken) =>
        ChangeStatusAsync(
            companyId,
            countId,
            InventoryCountStatus.Cancelled,
            allowedStatuses: [InventoryCountStatus.Open, InventoryCountStatus.InProgress],
            blockedOutcome: InventoryCountWriteOutcome.NotEditable,
            cancellationToken);

    public Task<InventoryCountWriteResult> StartAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken) =>
        StartCoreAsync(companyId, countId, userId, cancellationToken);

    public async Task<InventoryCountWriteResult> RefreshStockQuantitiesAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await CountExistsAsync(
                connection,
                transaction,
                companyId,
                countId,
                cancellationToken))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        await UpdateStockQuantitiesAsync(
            connection,
            transaction,
            companyId,
            countId,
            userId,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<InventoryCountWriteResult> FinishAsync(
        long companyId,
        long countId,
        long userId,
        string userName,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status != InventoryCountStatus.InProgress)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotInProgress);
        }

        await using (var pendingCommand = connection.CreateCommand())
        {
            pendingCommand.Transaction = transaction;
            pendingCommand.CommandText = CountPendingItemsSql;
            pendingCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            var pending = Convert.ToInt64(
                await pendingCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (pending > 0)
            {
                return new InventoryCountWriteResult(InventoryCountWriteOutcome.PendingItems);
            }
        }

        await SetStatusAsync(
            connection,
            transaction,
            companyId,
            countId,
            InventoryCountStatus.Finished,
            cancellationToken);

        var items = new List<FinishItem>();
        await using (var itemsCommand = connection.CreateCommand())
        {
            itemsCommand.Transaction = transaction;
            itemsCommand.CommandText = SelectItemsForFinishSql;
            itemsCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            await using var reader = await itemsCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new FinishItem(
                    reader.IsDBNull(0) ? 0 : reader.GetInt64(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? null : reader.GetDouble(2),
                    reader.IsDBNull(3) ? null : reader.GetDouble(3),
                    reader.IsDBNull(4) ? 0 : reader.GetInt64(4),
                    ReadString(reader, 5) ?? string.Empty,
                    reader.IsDBNull(6) ? companyId : reader.GetInt64(6),
                    ReadString(reader, 7),
                    reader.IsDBNull(8) ? null : reader.GetDouble(8)));
            }
        }

        var movements = 0;
        foreach (var item in items)
        {
            await using (var costCommand = connection.CreateCommand())
            {
                costCommand.Transaction = transaction;
                costCommand.CommandText = UpdateItemCostSql;
                costCommand.Parameters.Add("@cost", MySqlDbType.Double).Value =
                    item.AverageCost is null ? DBNull.Value : item.AverageCost.Value;
                costCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value = item.ItemId;
                await costCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var difference = (item.StockQuantity ?? 0) - (item.AnalyzedQuantity ?? 0);
            if (difference == 0)
            {
                continue;
            }

            var isLoss = difference > 0;
            var quantity = Math.Round(isLoss ? difference : -difference, 3);
            if (quantity <= 0)
            {
                continue;
            }

            if (item.ProductType is "2" or "3")
            {
                return new InventoryCountWriteResult(InventoryCountWriteOutcome.BlockedProduct);
            }

            await RegisterMovementAsync(
                connection,
                transaction,
                item,
                userId,
                userName,
                isLoss,
                quantity,
                cancellationToken);
            movements++;
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture),
            movements);
    }

    public async Task<InventoryCountWriteResult> AddItemsAsync(
        long companyId,
        long countId,
        long userId,
        IReadOnlyList<long> productIds,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable);
        }

        var existing = new HashSet<long>();
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectExistingProductsSql;
            existingCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    existing.Add(reader.GetInt64(0));
                }
            }
        }

        var distinctIds = productIds.Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                countId.ToString(CultureInfo.InvariantCulture),
                0);
        }

        var validIds = new HashSet<long>();
        var placeholders = string.Join(", ", distinctIds.Select((_, index) => $"@p{index}"));
        await using (var validCommand = connection.CreateCommand())
        {
            validCommand.Transaction = transaction;
            validCommand.CommandText = SelectCompanyProductsSql.Replace(
                "@productIds",
                placeholders,
                StringComparison.Ordinal);
            validCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            for (var index = 0; index < distinctIds.Length; index++)
            {
                validCommand.Parameters.Add($"@p{index}", MySqlDbType.Int64).Value =
                    distinctIds[index];
            }

            await using var reader = await validCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    validIds.Add(reader.GetInt64(0));
                }
            }
        }

        if (distinctIds.Any(id => !validIds.Contains(id)))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.ProductNotFound);
        }

        var inserted = 0;
        foreach (var productId in distinctIds)
        {
            if (existing.Contains(productId))
            {
                continue;
            }

            var itemId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertItemSql;
            insertCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value = itemId;
            insertCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            inserted++;
        }

        if (inserted > 0
            && current.Status == InventoryCountStatus.InProgress
            && current.AnalysisType == InventoryCountAnalysisType.Manual)
        {
            await UpdateStockQuantitiesAsync(
                connection,
                transaction,
                companyId,
                countId,
                userId,
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture),
            inserted);
    }

    public async Task<InventoryCountWriteResult> AddStockItemsAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable);
        }

        var stockProducts = new List<long>();
        await using (var stockCommand = connection.CreateCommand())
        {
            stockCommand.Transaction = transaction;
            stockCommand.CommandText = SelectStockProductsSql;
            stockCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = current.StockId;
            stockCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            await using var reader = await stockCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    stockProducts.Add(reader.GetInt64(0));
                }
            }
        }

        var existing = new HashSet<long>();
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectExistingProductsSql;
            existingCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    existing.Add(reader.GetInt64(0));
                }
            }
        }

        var inserted = 0;
        foreach (var productId in stockProducts.Distinct())
        {
            if (!existing.Add(productId))
            {
                continue;
            }

            var itemId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertItemSql;
            insertCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value = itemId;
            insertCommand.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            inserted++;
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture),
            inserted);
    }

    public async Task<InventoryCountWriteResult> UpdateItemAsync(
        long companyId,
        long countId,
        long itemId,
        long userId,
        double quantity,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateItemAnalysisSql;
            command.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
            command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            command.Parameters.Add("@itemId", MySqlDbType.Int64).Value = itemId;
            command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var affected = await command.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return new InventoryCountWriteResult(InventoryCountWriteOutcome.ItemNotFound);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            itemId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<InventoryCountWriteResult> RemoveItemAsync(
        long companyId,
        long countId,
        long itemId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteItemSql;
            command.Parameters.Add("@itemId", MySqlDbType.Int64).Value = itemId;
            command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var affected = await command.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return new InventoryCountWriteResult(InventoryCountWriteOutcome.ItemNotFound);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            itemId.ToString(CultureInfo.InvariantCulture));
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

    internal static string FormatCode(long value) =>
        value.ToString("D6", CultureInfo.InvariantCulture);

    internal static string BuildBalance(double? stockQuantity, double? analyzedQuantity)
    {
        var difference = (stockQuantity ?? 0) - (analyzedQuantity ?? 0);
        if (difference > 0)
        {
            return "P";
        }

        return difference < 0 ? "S" : string.Empty;
    }

    internal static double AbsoluteDifference(double? stockQuantity, double? analyzedQuantity) =>
        Math.Round(Math.Abs((stockQuantity ?? 0) - (analyzedQuantity ?? 0)), 3);

    internal static string BuildLossObservation(bool isLoss, string code) =>
        $"{(isLoss ? "Perda" : "Sobra")} gerada pelo inventário código {code}";

    internal static string BuildHistoryDescription(bool isLoss, string lossCode, string observation)
    {
        var prefix = isLoss ? "Baixa" : "Entrada";
        var movement = isLoss ? "Perda" : "Sobra";
        var description =
            $"{prefix} pelo lançamento de {movement} nº {lossCode} | motivo: Acerto de Saldo " +
            $"| Obs: {observation}";
        return description.Length > MaximumHistoryDescriptionLength
            ? description[..MaximumHistoryDescriptionLength]
            : description;
    }

    internal static string Clamp(string? value, int length)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length > length ? value[..length] : value;
    }

    private async Task<InventoryCountWriteResult> StartCoreAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (current.Status != InventoryCountStatus.Open)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotOpen);
        }

        if (current.AnalysisType == InventoryCountAnalysisType.Manual)
        {
            await UpdateStockQuantitiesAsync(
                connection,
                transaction,
                companyId,
                countId,
                userId,
                cancellationToken);
        }

        await SetStatusAsync(
            connection,
            transaction,
            companyId,
            countId,
            InventoryCountStatus.InProgress,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture));
    }

    private async Task<InventoryCountWriteResult> ChangeStatusAsync(
        long companyId,
        long countId,
        int status,
        int[] allowedStatuses,
        InventoryCountWriteOutcome blockedOutcome,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadForUpdateAsync(
            connection,
            transaction,
            companyId,
            countId,
            cancellationToken);
        if (current is null)
        {
            return new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound);
        }

        if (!allowedStatuses.Contains(current.Status))
        {
            return new InventoryCountWriteResult(blockedOutcome);
        }

        await SetStatusAsync(connection, transaction, companyId, countId, status, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InventoryCountWriteResult(
            InventoryCountWriteOutcome.Success,
            countId.ToString(CultureInfo.InvariantCulture));
    }

    private async Task RegisterMovementAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        FinishItem item,
        long userId,
        string userName,
        bool isLoss,
        double quantity,
        CancellationToken cancellationToken)
    {
        var lossId = await NextUuidAsync(connection, transaction, cancellationToken);
        var lossCode = FormatCode(
            await NextCodeValueAsync(
                connection,
                transaction,
                SelectNextLossCodeSql,
                item.CompanyId,
                cancellationToken) + 1);
        var observation = Clamp(
            BuildLossObservation(isLoss, item.Code),
            MaximumLossObservationLength);

        await using (var lossCommand = connection.CreateCommand())
        {
            lossCommand.Transaction = transaction;
            lossCommand.CommandText = InsertLossSql;
            lossCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = lossId;
            lossCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = item.CompanyId;
            lossCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = item.StockId;
            lossCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = item.ProductId;
            lossCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            lossCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = lossCode;
            lossCommand.Parameters.Add("@type", MySqlDbType.Int32).Value =
                LossTypeBalanceAdjustment;
            lossCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
            lossCommand.Parameters.Add("@observation", MySqlDbType.VarChar).Value = observation;
            lossCommand.Parameters.Add("@movement", MySqlDbType.Int32).Value =
                isLoss ? MovementLoss : MovementSurplus;
            await lossCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var historyId = await MoveStockAsync(
            connection,
            transaction,
            item.StockId,
            item.ProductId,
            userName,
            isLoss,
            quantity,
            BuildHistoryDescription(isLoss, lossCode, observation),
            cancellationToken);

        await using (var linkCommand = connection.CreateCommand())
        {
            linkCommand.Transaction = transaction;
            linkCommand.CommandText = UpdateLossHistorySql;
            linkCommand.Parameters.Add("@historyId", MySqlDbType.Int64).Value = historyId;
            linkCommand.Parameters.Add("@lossId", MySqlDbType.Int64).Value = lossId;
            await linkCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<long> MoveStockAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long stockId,
        long productId,
        string userName,
        bool isLoss,
        double quantity,
        string description,
        CancellationToken cancellationToken)
    {
        long? stockProductId = null;
        await using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = SelectStockProductSql;
            selectCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            selectCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            var result = await selectCommand.ExecuteScalarAsync(cancellationToken);
            if (result is not null and not DBNull)
            {
                stockProductId = Convert.ToInt64(result, CultureInfo.InvariantCulture);
            }
        }

        if (stockProductId is null)
        {
            var newStockProductId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertStockProductSql;
            insertCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value =
                newStockProductId;
            insertCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            insertCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                isLoss ? -quantity : quantity;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            await using var updateCommand = connection.CreateCommand();
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = isLoss
                ? DecreaseStockProductSql
                : IncreaseStockProductSql;
            updateCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value =
                stockProductId.Value;
            updateCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var historyCommand = connection.CreateCommand())
        {
            historyCommand.Transaction = transaction;
            historyCommand.CommandText = InsertStockHistorySql;
            historyCommand.Parameters.Add("@historyId", MySqlDbType.Int64).Value = historyId;
            historyCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value =
                Clamp(userName, 50);
            historyCommand.Parameters.Add("@type", MySqlDbType.Int32).Value =
                isLoss ? StockHistoryExit : StockHistoryEntry;
            historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                description;
            historyCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
            await historyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        return historyId;
    }

    private static async Task UpdateStockQuantitiesAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpdateStockQuantitiesSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task SetStatusAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long countId,
        int status,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UpdateStatusSql;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value = status;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<CountRecord?> ReadForUpdateAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectForUpdateSql;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new CountRecord(
            reader.IsDBNull(0) ? InventoryCountStatus.Open : ReadInt32(reader, 0),
            reader.IsDBNull(1) ? InventoryCountAnalysisType.Manual : ReadInt32(reader, 1),
            reader.IsDBNull(2) ? 0 : reader.GetInt64(2),
            reader.IsDBNull(3) ? null : reader.GetDateTime(3));
    }

    private static async Task<bool> CountExistsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectExistsSql;
        command.Parameters.Add("@countId", MySqlDbType.Int64).Value = countId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<bool> StockExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectStockExistsSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<long> NextCodeValueAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull
            ? 0L
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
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

    private static InventoryCountListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            reader.IsDBNull(3) ? null : reader.GetDateTime(3),
            reader.IsDBNull(4) ? InventoryCountStatus.Open : ReadInt32(reader, 4),
            reader.IsDBNull(5) ? InventoryCountAnalysisType.Manual : ReadInt32(reader, 5),
            ReadInt64AsString(reader, 6),
            ReadString(reader, 7) ?? string.Empty,
            reader.IsDBNull(8) ? 0 : ReadInt32(reader, 8),
            reader.IsDBNull(9) ? 0 : ReadInt32(reader, 9));

    private static InventoryCountItem ReadItem(MySqlDataReader reader)
    {
        var stockQuantity = reader.IsDBNull(8) ? (double?)null : reader.GetDouble(8);
        var analyzedQuantity = reader.IsDBNull(7) ? (double?)null : reader.GetDouble(7);
        return new InventoryCountItem(
            ReadInt64AsString(reader, 0),
            ReadInt64AsString(reader, 1),
            ReadString(reader, 2) ?? string.Empty,
            ReadString(reader, 3) ?? string.Empty,
            ReadString(reader, 4),
            ReadString(reader, 5),
            reader.IsDBNull(6) ? null : reader.GetDateTime(6),
            analyzedQuantity,
            stockQuantity,
            reader.IsDBNull(9) ? null : reader.GetDouble(9),
            AbsoluteDifference(stockQuantity, analyzedQuantity),
            BuildBalance(stockQuantity, analyzedQuantity));
    }

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        InventoryCountQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private sealed record CountRecord(
        int Status,
        int AnalysisType,
        long StockId,
        DateTime? Date);

    private sealed record FinishItem(
        long ItemId,
        long ProductId,
        double? StockQuantity,
        double? AnalyzedQuantity,
        long StockId,
        string Code,
        long CompanyId,
        string? ProductType,
        double? AverageCost);
}
