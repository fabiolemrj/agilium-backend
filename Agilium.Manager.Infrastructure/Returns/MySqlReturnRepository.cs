using System.Globalization;
using Agilium.Manager.Application.Returns;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Returns;

public sealed class MySqlReturnRepository : IReturnRepository
{
    internal const string SelectPageSql =
        "SELECT D.IDDEV, D.CDDEV, D.STDEV, D.DTHRDEV, D.VLTOTALDEV, D.DSOBSDEV, " +
        "V.IDVENDA, V.SQVENDA, V.DTHRVENDA, C.SQCAIXA, CLI.NMCLIENTE, M.DSMOTDEV, " +
        "D.IDVALE, VA.CDVALE " +
        "FROM devolucao AS D " +
        "INNER JOIN venda AS V ON V.IDVENDA = D.IDVENDA " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN cliente AS CLI ON CLI.IDCLIENTE = D.IDCLIENTE " +
        "INNER JOIN motivo_devolucao AS M ON M.IDMOTDEV = D.IDMOTDEV " +
        "LEFT JOIN vale AS VA ON VA.IDVALE = D.IDVALE " +
        "WHERE D.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR D.STDEV = @status) " +
        "AND (@pattern IS NULL OR D.CDDEV LIKE @pattern OR CLI.NMCLIENTE LIKE @pattern " +
        "OR M.DSMOTDEV LIKE @pattern) " +
        "ORDER BY D.DTHRDEV DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM devolucao AS D " +
        "INNER JOIN venda AS V ON V.IDVENDA = D.IDVENDA " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN cliente AS CLI ON CLI.IDCLIENTE = D.IDCLIENTE " +
        "INNER JOIN motivo_devolucao AS M ON M.IDMOTDEV = D.IDMOTDEV " +
        "WHERE D.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR D.STDEV = @status) " +
        "AND (@pattern IS NULL OR D.CDDEV LIKE @pattern OR CLI.NMCLIENTE LIKE @pattern " +
        "OR M.DSMOTDEV LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT D.IDDEV, D.CDDEV, D.STDEV, D.DTHRDEV, D.VLTOTALDEV, D.DSOBSDEV, " +
        "V.IDVENDA, V.SQVENDA, V.DTHRVENDA, C.SQCAIXA, D.IDCLIENTE, CLI.NMCLIENTE, " +
        "D.IDMOTDEV, M.DSMOTDEV, D.IDVALE, VA.CDVALE " +
        "FROM devolucao AS D " +
        "INNER JOIN venda AS V ON V.IDVENDA = D.IDVENDA " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN cliente AS CLI ON CLI.IDCLIENTE = D.IDCLIENTE " +
        "INNER JOIN motivo_devolucao AS M ON M.IDMOTDEV = D.IDMOTDEV " +
        "LEFT JOIN vale AS VA ON VA.IDVALE = D.IDVALE " +
        "WHERE D.IDDEV = @returnId AND D.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectReturnExistsSql =
        "SELECT COUNT(*) FROM devolucao WHERE IDDEV = @returnId AND IDEMPRESA = @companyId";

    internal const string SelectReturnForUpdateSql =
        "SELECT D.IDDEV, D.CDDEV, D.STDEV, D.VLTOTALDEV, D.IDVENDA, D.IDCLIENTE, D.IDVALE " +
        "FROM devolucao AS D " +
        "WHERE D.IDDEV = @returnId AND D.IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectReturnForRealizeSql =
        "SELECT D.IDDEV, D.CDDEV, D.STDEV, V.SQVENDA, C.SQCAIXA, PD.IDESTOQUE " +
        "FROM devolucao AS D " +
        "INNER JOIN venda AS V ON V.IDVENDA = D.IDVENDA " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN pdv AS PD ON PD.IDPDV = C.IDPDV " +
        "WHERE D.IDDEV = @returnId AND D.IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectItemsSql =
        "SELECT DI.IDDEV_ITEM, DI.IDVENDA_ITEM, VI.SQITEM, P.CDPRODUTO, P.NMPRODUTO, DI.NUQTD, DI.VLITEM " +
        "FROM devolucao_item AS DI " +
        "INNER JOIN venda_item AS VI ON VI.IDVENDA_ITEM = DI.IDVENDA_ITEM " +
        "INNER JOIN produto AS P ON P.IDPRODUTO = VI.IDPRODUTO " +
        "WHERE DI.IDDEV = @returnId " +
        "ORDER BY P.NMPRODUTO";

    internal const string SelectReturnSaleItemsSql =
        "SELECT VI.IDVENDA_ITEM, VI.SQITEM, P.CDPRODUTO, P.NMPRODUTO, VI.NUQTD, VI.VLTOTAL, VI.STITEM, " +
        "COALESCE(DI.NUQTD, 0), COALESCE(DI.VLITEM, 0), " +
        "CASE WHEN DI.IDDEV_ITEM IS NULL THEN 0 ELSE 1 END " +
        "FROM venda_item AS VI " +
        "INNER JOIN produto AS P ON P.IDPRODUTO = VI.IDPRODUTO " +
        "INNER JOIN devolucao AS D ON D.IDVENDA = VI.IDVENDA " +
        "AND D.IDDEV = @returnId AND D.IDEMPRESA = @companyId " +
        "LEFT JOIN devolucao_item AS DI ON DI.IDVENDA_ITEM = VI.IDVENDA_ITEM AND DI.IDDEV = D.IDDEV " +
        "ORDER BY VI.SQITEM";

    internal const string SelectSaleItemsSql =
        "SELECT VI.IDVENDA_ITEM, VI.SQITEM, P.CDPRODUTO, P.NMPRODUTO, VI.NUQTD, VI.VLTOTAL, VI.STITEM " +
        "FROM venda_item AS VI " +
        "INNER JOIN produto AS P ON P.IDPRODUTO = VI.IDPRODUTO " +
        "WHERE VI.IDVENDA = @saleId AND VI.STITEM = 1 " +
        "ORDER BY VI.SQITEM";

    internal const string SelectSaleSql =
        "SELECT V.IDVENDA, V.SQVENDA, C.SQCAIXA, V.DTHRVENDA, V.VLTOTAL, V.IDCLIENTE, CLI.NMCLIENTE " +
        "FROM venda AS V " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN cliente AS CLI ON CLI.IDCLIENTE = V.IDCLIENTE " +
        "WHERE V.IDVENDA = @saleId AND C.IDEMPRESA = @companyId AND V.STVENDA = 1 LIMIT 1";

    internal const string SelectReasonsSql =
        "SELECT IDMOTDEV, DSMOTDEV FROM motivo_devolucao " +
        "WHERE IDEMPRESA = @companyId AND STMOTDEV = 1 ORDER BY DSMOTDEV";

    internal const string SelectSaleOptionsSql =
        "SELECT V.IDVENDA, V.SQVENDA, C.SQCAIXA, V.DTHRVENDA, V.VLTOTAL, V.IDCLIENTE, CLI.NMCLIENTE " +
        "FROM venda AS V " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN cliente AS CLI ON CLI.IDCLIENTE = V.IDCLIENTE " +
        "WHERE C.IDEMPRESA = @companyId AND V.STVENDA = 1 " +
        "AND (@date IS NULL OR DATE(V.DTHRVENDA) = @date) " +
        "ORDER BY C.SQCAIXA DESC, V.SQVENDA DESC " +
        "LIMIT 200";

    internal const string ReasonExistsSql =
        "SELECT COUNT(*) FROM motivo_devolucao " +
        "WHERE IDMOTDEV = @reasonId AND IDEMPRESA = @companyId AND STMOTDEV = 1";

    internal const string SelectSaleItemsForUpdateSql =
        "SELECT VI.IDVENDA_ITEM, VI.NUQTD, VI.STITEM FROM venda_item AS VI " +
        "WHERE VI.IDVENDA = @saleId FOR UPDATE";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDDEV AS UNSIGNED)), 0) FROM devolucao";

    internal const string SelectNextVoucherCodeSql =
        "SELECT COALESCE(MAX(CAST(CDVALE AS UNSIGNED)), 0) FROM vale";

    internal const string VoucherBarcodeExistsSql =
        "SELECT COUNT(*) FROM vale WHERE CDBARRA = @barcode";

    internal const string InsertSql =
        "INSERT INTO devolucao (IDDEV, IDEMPRESA, IDVENDA, IDCLIENTE, IDMOTDEV, IDVALE, CDDEV, " +
        "DTHRDEV, VLTOTALDEV, DSOBSDEV, STDEV) " +
        "VALUES (@id, @companyId, @saleId, @clientId, @reasonId, NULL, @code, NOW(), @total, " +
        "@observation, @status)";

    internal const string UpdateSql =
        "UPDATE devolucao SET IDVENDA = @saleId, IDCLIENTE = @clientId, IDMOTDEV = @reasonId, " +
        "VLTOTALDEV = @total, DSOBSDEV = @observation " +
        "WHERE IDDEV = @returnId AND IDEMPRESA = @companyId";

    internal const string DeleteItemsSql = "DELETE FROM devolucao_item WHERE IDDEV = @returnId";

    internal const string InsertItemSql =
        "INSERT INTO devolucao_item (IDDEV_ITEM, IDDEV, IDVENDA_ITEM, NUQTD, VLITEM) " +
        "VALUES (@id, @returnId, @saleItemId, @quantity, @value)";

    internal const string CancelSql =
        "UPDATE devolucao SET STDEV = @cancelledStatus " +
        "WHERE IDDEV = @returnId AND IDEMPRESA = @companyId";

    internal const string RealizeSql =
        "UPDATE devolucao SET STDEV = @realizedStatus " +
        "WHERE IDDEV = @returnId AND IDEMPRESA = @companyId";

    internal const string SelectReturnItemsForRealizeSql =
        "SELECT DI.IDVENDA_ITEM, VI.IDPRODUTO, VI.STITEM, DI.NUQTD " +
        "FROM devolucao_item AS DI " +
        "INNER JOIN venda_item AS VI ON VI.IDVENDA_ITEM = DI.IDVENDA_ITEM " +
        "WHERE DI.IDDEV = @returnId ORDER BY DI.IDDEV_ITEM";

    internal const string SelectStockProductSql =
        "SELECT IDESTOQUE_PROD FROM estoque_prod " +
        "WHERE IDESTOQUE = @stockId AND IDPRODUTO = @productId LIMIT 1 FOR UPDATE";

    internal const string InsertStockProductSql =
        "INSERT INTO estoque_prod (IDESTOQUE_PROD, IDESTOQUE, IDPRODUTO, NUQTD) " +
        "VALUES (@id, @stockId, @productId, @quantity)";

    internal const string IncreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD + @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string InsertStockHistorySql =
        "INSERT INTO estoquehst (IDESTOQUEHST, IDESTOQUE, IDPRODUTO, IDITEM, IDLANC, DTHRHST, " +
        "NMUSUARIO, TPHST, DSHST, QTDHST) " +
        "VALUES (@id, @stockId, @productId, NULL, NULL, NOW(), @userName, @type, @description, @quantity)";

    internal const string MarkSaleItemReturnedSql =
        "UPDATE venda_item SET STITEM = @returnedItemStatus WHERE IDVENDA_ITEM = @saleItemId";

    internal const string SelectVoucherSql =
        "SELECT VA.IDVALE, VA.CDVALE, VA.CDBARRA, VA.TPVALE, VA.STVALE, VA.VLVALE, VA.DTHRVALE " +
        "FROM devolucao AS D " +
        "INNER JOIN vale AS VA ON VA.IDVALE = D.IDVALE " +
        "WHERE D.IDDEV = @returnId AND D.IDEMPRESA = @companyId LIMIT 1";

    internal const string InsertVoucherSql =
        "INSERT INTO vale (IDVALE, IDEMPRESA, IDCLIENTE, CDVALE, DTHRVALE, TPVALE, STVALE, " +
        "VLVALE, CDBARRA) " +
        "VALUES (@id, @companyId, @clientId, @code, NOW(), @type, @status, @value, @barcode)";

    internal const string LinkVoucherSql =
        "UPDATE devolucao SET IDVALE = @voucherId " +
        "WHERE IDDEV = @returnId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int CancelledStatus = 0;
    internal const int OpenStatus = 1;
    internal const int RealizedStatus = 2;
    internal const int SaleItemActiveStatus = 1;
    internal const int SaleItemReturnedStatus = 2;
    internal const int VoucherExchangeType = 1;
    internal const int VoucherActiveStatus = 1;
    internal const int StockEntryType = 1;
    internal const int MaximumSaleOptions = 200;
    internal const int MaximumBarcodeAttempts = 100;

    private readonly string _connectionString;

    public MySqlReturnRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<ReturnPage> GetPageAsync(
        long companyId,
        ReturnQuery query,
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

        var items = new List<ReturnListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new ReturnListItem(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
                ReadDateTime(reader, 3),
                ReadDouble(reader, 4),
                ReadString(reader, 5),
                ReadInt64AsString(reader, 6),
                ReadNullableNumberAsString(reader, 7),
                ReadDateTime(reader, 8),
                ReadNullableNumberAsString(reader, 9),
                ReadString(reader, 10),
                ReadString(reader, 11),
                reader.IsDBNull(12) ? null : ReadInt64AsString(reader, 12),
                ReadString(reader, 13)));
        }

        return new ReturnPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<ReturnDetail?> GetByIdAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        string returnCode;
        int status;
        DateTime? createdAt;
        double total;
        string? observation;
        string? saleId;
        string? saleNumber;
        DateTime? saleAt;
        string? cashierNumber;
        string? clientId;
        string? clientName;
        string? reasonId;
        string? reasonName;
        string? voucherId;
        string? voucherCode;

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectByIdSql;
            command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            returnCode = ReadString(reader, 1) ?? string.Empty;
            status = reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2);
            createdAt = ReadDateTime(reader, 3);
            total = ReadDouble(reader, 4);
            observation = ReadString(reader, 5);
            saleId = ReadInt64AsString(reader, 6);
            saleNumber = ReadNullableNumberAsString(reader, 7);
            saleAt = ReadDateTime(reader, 8);
            cashierNumber = ReadNullableNumberAsString(reader, 9);
            clientId = ReadNullableIdAsString(reader, 10);
            clientName = ReadString(reader, 11);
            reasonId = ReadNullableIdAsString(reader, 12);
            reasonName = ReadString(reader, 13);
            voucherId = ReadNullableIdAsString(reader, 14);
            voucherCode = ReadString(reader, 15);
        }

        var items = await ReadReturnItemsAsync(connection, null, returnId, cancellationToken);
        var saleItems = await ReadReturnSaleItemsAsync(
            connection,
            null,
            companyId,
            returnId,
            cancellationToken);

        return new ReturnDetail(
            returnId.ToString(CultureInfo.InvariantCulture),
            returnCode,
            status,
            createdAt,
            total,
            observation,
            saleId,
            saleNumber,
            saleAt,
            cashierNumber,
            clientId,
            clientName,
            reasonId,
            reasonName,
            voucherId,
            voucherCode,
            items,
            saleItems);
    }

    public async Task<ReturnLookups> GetLookupsAsync(
        long companyId,
        DateTime? date,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var reasons = new List<ReturnReason>();
        await using (var reasonCommand = connection.CreateCommand())
        {
            reasonCommand.CommandText = SelectReasonsSql;
            reasonCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await reasonCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                reasons.Add(new ReturnReason(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty));
            }
        }

        var sales = new List<ReturnSaleOption>();
        await using (var saleCommand = connection.CreateCommand())
        {
            saleCommand.CommandText = SelectSaleOptionsSql;
            saleCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            saleCommand.Parameters.Add("@date", MySqlDbType.Date).Value =
                date is null ? DBNull.Value : date.Value.Date;
            await using var reader = await saleCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                sales.Add(ReadSaleOption(reader));
            }
        }

        return new ReturnLookups([.. reasons], [.. sales]);
    }

    public async Task<ReturnSaleItems?> GetSaleItemsAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        ReturnSaleOption? sale = null;
        await using (var saleCommand = connection.CreateCommand())
        {
            saleCommand.CommandText = SelectSaleSql;
            saleCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            saleCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await saleCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                sale = ReadSaleOption(reader);
            }
        }

        if (sale is null)
        {
            return null;
        }

        var items = new List<ReturnSaleItem>();
        await using (var itemCommand = connection.CreateCommand())
        {
            itemCommand.CommandText = SelectSaleItemsSql;
            itemCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await using var reader = await itemCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new ReturnSaleItem(
                    ReadInt64AsString(reader, 0),
                    reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
                    ReadString(reader, 2) ?? string.Empty,
                    ReadString(reader, 3) ?? string.Empty,
                    ReadDouble(reader, 4),
                    ReadDouble(reader, 5),
                    reader.IsDBNull(6) ? 0 : ReadInt32(reader, 6),
                    0,
                    0,
                    false));
            }
        }

        return new ReturnSaleItems(sale, [.. items]);
    }

    public async Task<ReturnItem[]?> GetItemsAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ReturnExistsAsync(connection, companyId, returnId, cancellationToken))
        {
            return null;
        }

        return await ReadReturnItemsAsync(connection, null, returnId, cancellationToken);
    }

    public async Task<ReturnSaleItem[]?> GetReturnSaleItemsAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ReturnExistsAsync(connection, companyId, returnId, cancellationToken))
        {
            return null;
        }

        return await ReadReturnSaleItemsAsync(connection, null, companyId, returnId, cancellationToken);
    }

    public async Task<ReturnVoucherInfo?> GetVoucherAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ReturnExistsAsync(connection, companyId, returnId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectVoucherSql;
        command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new ReturnVoucherInfo(false, null);
        }

        return new ReturnVoucherInfo(
            true,
            new ReturnVoucher(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1),
                ReadString(reader, 2),
                reader.IsDBNull(3) ? 0 : ReadInt32(reader, 3),
                reader.IsDBNull(4) ? 0 : ReadInt32(reader, 4),
                ReadDouble(reader, 5),
                ReadDateTime(reader, 6)));
    }

    public async Task<ReturnWriteResult> CreateAsync(
        long companyId,
        ReturnWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var sale = await ReadSaleForWriteAsync(
            connection,
            transaction,
            companyId,
            input.SaleId,
            cancellationToken);
        if (sale is null)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidSale, Field: "saleId");
        }

        if (!await ReasonExistsAsync(connection, transaction, companyId, input.ReasonId, cancellationToken))
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidReason, Field: "reasonId");
        }

        var validation = await ValidateItemsAsync(
            connection,
            transaction,
            input.SaleId,
            input.Items,
            cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        var returnId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = await NextCodeAsync(connection, transaction, SelectNextCodeSql, cancellationToken);
        var total = input.Items.Sum(item => item.Value);

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = returnId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = input.SaleId;
            insertCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value =
                sale.ClientId ?? (object)DBNull.Value;
            insertCommand.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = input.ReasonId;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@total", MySqlDbType.Double).Value = total;
            insertCommand.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                input.Observation is null ? DBNull.Value : input.Observation;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = OpenStatus;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertItemsAsync(connection, transaction, returnId, input.Items, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ReturnWriteResult(
            ReturnWriteOutcome.Success,
            returnId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ReturnWriteResult> UpdateAsync(
        long companyId,
        long returnId,
        ReturnWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadReturnForUpdateAsync(
            connection,
            transaction,
            companyId,
            returnId,
            cancellationToken);
        if (current is null)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.NotFound);
        }

        if (current.Status != OpenStatus)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.NotOpen);
        }

        var sale = await ReadSaleForWriteAsync(
            connection,
            transaction,
            companyId,
            input.SaleId,
            cancellationToken);
        if (sale is null)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidSale, Field: "saleId");
        }

        if (!await ReasonExistsAsync(connection, transaction, companyId, input.ReasonId, cancellationToken))
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidReason, Field: "reasonId");
        }

        var validation = await ValidateItemsAsync(
            connection,
            transaction,
            input.SaleId,
            input.Items,
            cancellationToken);
        if (validation is not null)
        {
            return validation;
        }

        var total = input.Items.Sum(item => item.Value);
        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            updateCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            updateCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = input.SaleId;
            updateCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value =
                sale.ClientId ?? (object)DBNull.Value;
            updateCommand.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = input.ReasonId;
            updateCommand.Parameters.Add("@total", MySqlDbType.Double).Value = total;
            updateCommand.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                input.Observation is null ? DBNull.Value : input.Observation;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteItemsSql;
            deleteCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertItemsAsync(connection, transaction, returnId, input.Items, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ReturnWriteResult(
            ReturnWriteOutcome.Success,
            returnId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ReturnWriteResult> CancelAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadReturnForUpdateAsync(
            connection,
            transaction,
            companyId,
            returnId,
            cancellationToken);
        if (current is null)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.NotFound);
        }

        if (current.Status != OpenStatus)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.NotOpen);
        }

        await using (var cancelCommand = connection.CreateCommand())
        {
            cancelCommand.Transaction = transaction;
            cancelCommand.CommandText = CancelSql;
            cancelCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            cancelCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            cancelCommand.Parameters.Add("@cancelledStatus", MySqlDbType.Int32).Value = CancelledStatus;
            await cancelCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReturnWriteResult(
            ReturnWriteOutcome.Success,
            returnId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ReturnWriteResult> RealizeAsync(
        long companyId,
        string userName,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        string code;
        int status;
        string? saleNumber;
        string? cashierNumber;
        long? stockId;

        await using (var headCommand = connection.CreateCommand())
        {
            headCommand.Transaction = transaction;
            headCommand.CommandText = SelectReturnForRealizeSql;
            headCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            headCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await headCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ReturnWriteResult(ReturnWriteOutcome.NotFound);
            }

            code = ReadString(reader, 1) ?? string.Empty;
            status = reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2);
            saleNumber = ReadNullableNumberAsString(reader, 3);
            cashierNumber = ReadNullableNumberAsString(reader, 4);
            stockId = reader.IsDBNull(5) ? null : Convert.ToInt64(
                reader.GetValue(5),
                CultureInfo.InvariantCulture);
        }

        if (status != OpenStatus)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.NotOpen);
        }

        var items = new List<(long SaleItemId, long ProductId, int ItemStatus, double Quantity)>();
        await using (var itemCommand = connection.CreateCommand())
        {
            itemCommand.Transaction = transaction;
            itemCommand.CommandText = SelectReturnItemsForRealizeSql;
            itemCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            await using var reader = await itemCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add((
                    Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                    Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                    reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
                    ReadDouble(reader, 3)));
            }
        }

        if (items.Count == 0)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
        }

        if (stockId is null || stockId <= 0)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.WithoutStock);
        }

        var description =
            $"Entrada pela devolução nº {code}, referente a venda nº {saleNumber} do caixa nº {cashierNumber}";

        foreach (var item in items)
        {
            if (item.ItemStatus != SaleItemActiveStatus)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.ItemNotActive);
            }

            var stockProductId = await ReadStockProductIdAsync(
                connection,
                transaction,
                stockId.Value,
                item.ProductId,
                cancellationToken);
            if (stockProductId is null)
            {
                var newStockProductId = await NextUuidAsync(connection, transaction, cancellationToken);
                await using var insertStockCommand = connection.CreateCommand();
                insertStockCommand.Transaction = transaction;
                insertStockCommand.CommandText = InsertStockProductSql;
                insertStockCommand.Parameters.Add("@id", MySqlDbType.Int64).Value =
                    newStockProductId;
                insertStockCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value =
                    stockId.Value;
                insertStockCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                    item.ProductId;
                insertStockCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                    item.Quantity;
                await insertStockCommand.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                await using var updateStockCommand = connection.CreateCommand();
                updateStockCommand.Transaction = transaction;
                updateStockCommand.CommandText = IncreaseStockProductSql;
                updateStockCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value =
                    stockProductId.Value;
                updateStockCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                    item.Quantity;
                await updateStockCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using (var historyCommand = connection.CreateCommand())
            {
                historyCommand.Transaction = transaction;
                historyCommand.CommandText = InsertStockHistorySql;
                historyCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = historyId;
                historyCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value =
                    stockId.Value;
                historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                    item.ProductId;
                historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = userName;
                historyCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = StockEntryType;
                historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                    description;
                historyCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                    item.Quantity;
                await historyCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var markCommand = connection.CreateCommand())
            {
                markCommand.Transaction = transaction;
                markCommand.CommandText = MarkSaleItemReturnedSql;
                markCommand.Parameters.Add("@saleItemId", MySqlDbType.Int64).Value =
                    item.SaleItemId;
                markCommand.Parameters.Add("@returnedItemStatus", MySqlDbType.Int32).Value =
                    SaleItemReturnedStatus;
                await markCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await using (var realizeCommand = connection.CreateCommand())
        {
            realizeCommand.Transaction = transaction;
            realizeCommand.CommandText = RealizeSql;
            realizeCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            realizeCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            realizeCommand.Parameters.Add("@realizedStatus", MySqlDbType.Int32).Value =
                RealizedStatus;
            await realizeCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReturnWriteResult(
            ReturnWriteOutcome.Success,
            returnId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ReturnWriteResult> GenerateVoucherAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int status;
        double total;
        long? clientId;

        await using (var headCommand = connection.CreateCommand())
        {
            headCommand.Transaction = transaction;
            headCommand.CommandText = SelectReturnForUpdateSql;
            headCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            headCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await headCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ReturnWriteResult(ReturnWriteOutcome.NotFound);
            }

            status = reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2);
            total = ReadDouble(reader, 3);
            clientId = reader.IsDBNull(5)
                ? null
                : Convert.ToInt64(reader.GetValue(5), CultureInfo.InvariantCulture);
        }

        if (status != RealizedStatus)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.NotRealized);
        }

        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText =
                "SELECT IDVALE FROM devolucao WHERE IDDEV = @returnId AND IDEMPRESA = @companyId LIMIT 1";
            existingCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var existing = await existingCommand.ExecuteScalarAsync(cancellationToken);
            if (existing is not null && existing is not DBNull)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.VoucherExists);
            }
        }

        var code = await NextCodeAsync(
            connection,
            transaction,
            SelectNextVoucherCodeSql,
            cancellationToken);
        var barcode = await NextBarcodeAsync(connection, transaction, cancellationToken);
        if (barcode is null)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.Conflict);
        }

        var voucherId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertVoucherSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = voucherId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value =
                clientId is > 0 ? clientId.Value : DBNull.Value;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = VoucherExchangeType;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = VoucherActiveStatus;
            insertCommand.Parameters.Add("@value", MySqlDbType.Double).Value = total;
            insertCommand.Parameters.Add("@barcode", MySqlDbType.VarChar).Value = barcode;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var linkCommand = connection.CreateCommand())
        {
            linkCommand.Transaction = transaction;
            linkCommand.CommandText = LinkVoucherSql;
            linkCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
            linkCommand.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            linkCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await linkCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ReturnWriteResult(
            ReturnWriteOutcome.Success,
            returnId.ToString(CultureInfo.InvariantCulture),
            code,
            barcode,
            total);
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

    internal static string BuildBarcode(DateTime timestamp, int random) =>
        timestamp.ToString("yyMMdd", CultureInfo.InvariantCulture)
        + random.ToString("D4", CultureInfo.InvariantCulture);

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        ReturnQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private async Task<ReturnItem[]> ReadReturnItemsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectItemsSql;
        command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
        var items = new List<ReturnItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new ReturnItem(
                ReadInt64AsString(reader, 0),
                ReadInt64AsString(reader, 1),
                reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
                ReadString(reader, 3) ?? string.Empty,
                ReadString(reader, 4) ?? string.Empty,
                ReadDouble(reader, 5),
                ReadDouble(reader, 6)));
        }

        return [.. items];
    }

    private async Task<ReturnSaleItem[]> ReadReturnSaleItemsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectReturnSaleItemsSql;
        command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var items = new List<ReturnSaleItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new ReturnSaleItem(
                ReadInt64AsString(reader, 0),
                reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
                ReadString(reader, 2) ?? string.Empty,
                ReadString(reader, 3) ?? string.Empty,
                ReadDouble(reader, 4),
                ReadDouble(reader, 5),
                reader.IsDBNull(6) ? 0 : ReadInt32(reader, 6),
                ReadDouble(reader, 7),
                ReadDouble(reader, 8),
                !reader.IsDBNull(9) && ReadInt32(reader, 9) == 1));
        }

        return [.. items];
    }

    private static async Task<bool> ReturnExistsAsync(
        MySqlConnection connection,
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectReturnExistsSql;
        command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private async Task<ReturnSaleOption?> ReadSaleForWriteAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectSaleSql;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadSaleOption(reader) : null;
    }

    private async Task<bool> ReasonExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long reasonId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ReasonExistsSql;
        command.Parameters.Add("@reasonId", MySqlDbType.Int64).Value = reasonId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private async Task<ReturnWriteResult?> ValidateItemsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long saleId,
        IReadOnlyList<ReturnItemInput> items,
        CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
        }

        var seen = new HashSet<long>();
        foreach (var item in items)
        {
            if (!seen.Add(item.SaleItemId))
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }

            if (double.IsNaN(item.Quantity)
                || double.IsInfinity(item.Quantity)
                || item.Quantity <= 0)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }

            if (double.IsNaN(item.Value) || double.IsInfinity(item.Value) || item.Value < 0)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }
        }

        var saleItems = new Dictionary<long, (double Sold, int Status)>();
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = SelectSaleItemsForUpdateSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                saleItems[Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture)] = (
                    ReadDouble(reader, 1),
                    reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2));
            }
        }

        foreach (var item in items)
        {
            if (!saleItems.TryGetValue(item.SaleItemId, out var saleItem))
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }

            if (saleItem.Status != SaleItemActiveStatus)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.ItemNotActive, Field: "items");
            }

            if (item.Quantity > saleItem.Sold)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }
        }

        return null;
    }

    private static async Task InsertItemsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long returnId,
        IReadOnlyList<ReturnItemInput> items,
        CancellationToken cancellationToken)
    {
        foreach (var item in items)
        {
            var itemId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = InsertItemSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = itemId;
            command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
            command.Parameters.Add("@saleItemId", MySqlDbType.Int64).Value = item.SaleItemId;
            command.Parameters.Add("@quantity", MySqlDbType.Double).Value = item.Quantity;
            command.Parameters.Add("@value", MySqlDbType.Double).Value = item.Value;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private sealed record ReturnHead(int Status, long? VoucherId);

    private async Task<ReturnHead?> ReadReturnForUpdateAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectReturnForUpdateSql;
        command.Parameters.Add("@returnId", MySqlDbType.Int64).Value = returnId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ReturnHead(
            reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
            reader.IsDBNull(6)
                ? null
                : Convert.ToInt64(reader.GetValue(6), CultureInfo.InvariantCulture));
    }

    private static async Task<long?> ReadStockProductIdAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long stockId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectStockProductSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<string> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        var current = result is null || result is DBNull
            ? 0L
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
        return FormatCode(current + 1);
    }

    private static async Task<string?> NextBarcodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var timestamp = DateTime.Now;
        for (var attempt = 0; attempt < MaximumBarcodeAttempts; attempt++)
        {
            var candidate = BuildBarcode(timestamp, Random.Shared.Next(1, 10_000));
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = VoucherBarcodeExistsSql;
            command.Parameters.Add("@barcode", MySqlDbType.VarChar).Value = candidate;
            var count = Convert.ToInt64(
                await command.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (count == 0)
            {
                return candidate;
            }
        }

        return null;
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

    private static ReturnSaleOption ReadSaleOption(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadNullableNumberAsString(reader, 1),
            ReadNullableNumberAsString(reader, 2),
            ReadDateTime(reader, 3),
            ReadDouble(reader, 4),
            ReadNullableIdAsString(reader, 5),
            ReadString(reader, 6));

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadNullableIdAsString(MySqlDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var value = Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
        return value > 0 ? value.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? ReadNullableNumberAsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateTime? ReadDateTime(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static double ReadDouble(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0d
            : Convert.ToDouble(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
}
