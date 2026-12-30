using System.Data;
using System.Globalization;
using Agilium.PDV.Application.Sale;
using MySqlConnector;

namespace Agilium.PDV.Infrastructure.Sale;

public sealed class MySqlSaleRepository : ISaleRepository
{
    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const string SelectOpenCashSql =
        "SELECT C.IDCAIXA, C.IDPDV, C.SQCAIXA, P.IDESTOQUE, P.NMMAQUINA " +
        "FROM caixa AS C " +
        "INNER JOIN pdv AS P ON P.IDPDV = C.IDPDV " +
        "INNER JOIN funcionario AS F ON F.IDFUNC = C.IDFUNC " +
        "WHERE ((C.STCAIXA = 1) OR (C.DTHRFECH IS NULL)) " +
        "AND C.IDEMPRESA = @companyId AND F.IDUSUARIO = @userId " +
        "LIMIT 1 FOR UPDATE";

    internal const string SelectNextSaleNumberSql =
        "SELECT (COALESCE(MAX(SQVENDA), 0) + 1) FROM venda WHERE IDCAIXA = @cashId";

    internal const string SelectConfigSql =
        "SELECT VALOR FROM config WHERE CHAVE = @key AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectCurrenciesSql =
        "SELECT IDMOEDA, CDMOEDA, DSMOEDA, TPMOEDA, STTROCO, TECLA_ATALHO, COR_BOTAO, COR_FONTE " +
        "FROM moeda " +
        "WHERE IDEMPRESA = @companyId AND STMOEDA = @activeStatus ORDER BY DSMOEDA";

    internal const string SelectCustomerSql =
        "SELECT IDCLIENTE FROM cliente WHERE IDCLIENTE = @customerId LIMIT 1";

    internal const string SelectProductSql =
        "SELECT IDPRODUTO, CDPRODUTO, NMPRODUTO, CTPRODUTO, UNVENDA, STPRODUTO, NUPRECO, " +
        "VLCUSTOMEDIO, PCIBPTFED, PCIBPTEST, PCIBPTMUN, PCIBPTIMP " +
        "FROM produto WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectCompositionSql =
        "SELECT P.IDPRODUTO, P.CDPRODUTO, P.NMPRODUTO, P.CTPRODUTO, P.UNVENDA, PC.NUQTD, " +
        "PC.NUPRECO, P.VLCUSTOMEDIO, P.PCIBPTFED, P.PCIBPTEST, P.PCIBPTMUN, P.PCIBPTIMP " +
        "FROM prod_composicao AS PC " +
        "INNER JOIN produto AS P ON P.IDPRODUTO = PC.IDPRODUTO_COMP " +
        "WHERE PC.IDPRODUTO = @productId ORDER BY P.IDPRODUTO";

    internal const string SelectStockQuantitySql =
        "SELECT COALESCE(SUM(NUQTD), 0) FROM estoque_prod " +
        "WHERE IDESTOQUE = @stockId AND IDPRODUTO = @productId";

    internal const string SelectCurrencySql =
        "SELECT IDMOEDA, CDMOEDA, DSMOEDA, STMOEDA, TPMOEDA, STTROCO FROM moeda " +
        "WHERE IDMOEDA = @currencyId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectVoucherSql =
        "SELECT IDVALE, STVALE, VLVALE FROM vale " +
        "WHERE IDVALE = @voucherId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string InsertTmpSaleSql =
        "INSERT INTO tmp_venda (IDVENDA, IDCAIXA, IDCLIENTE, SQVENDA, DTHRVENDA, NUCPFCNPJ, " +
        "VLVENDA, VLACRES, VLDESC, VLTOTAL, STVENDA, DSINFCOMPL, " +
        "VLTOTIBPTFED, VLTOTIBPTEST, VLTOTIBPTMUN, VLTOTIBPTIMP, TPDOC, STEMISSAO, TPORIGEM) " +
        "VALUES (@saleId, @cashId, @customerId, @number, NOW(), @document, " +
        "@amount, @increase, @discount, @total, @status, @observations, " +
        "@ibptFederal, @ibptState, @ibptCity, @ibptImport, @fiscalDoc, @emission, @origin)";

    internal const string InsertTmpSaleItemSql =
        "INSERT INTO tmp_venda_item (IDVENDA_ITEM, IDVENDA, IDPRODUTO, SQITEM, VLUNIT, " +
        "NUQTD, VLITEM, VLACRES, VLDESC, VLTOTAL, VLCUSTOMEDIO, STITEM, " +
        "PCIBPTFED, PCIBPTEST, PCIBPTMUN, PCIBPTIMP) " +
        "VALUES (@itemId, @saleId, @productId, @sequence, @unitPrice, @quantity, @amount, " +
        "@increase, @discount, @total, @averageCost, @status, @ibptFederal, @ibptState, " +
        "@ibptCity, @ibptImport)";

    internal const string InsertTmpSalePaymentSql =
        "INSERT INTO tmp_venda_moeda (IDVENDA_MOEDA, IDVENDA, IDMOEDA, IDVALE, VLPAGO, " +
        "VLTROCO, NSU, NUPARCELAS) " +
        "VALUES (@paymentId, @saleId, @currencyId, @voucherId, @amount, @change, @nsu, " +
        "@installments)";

    internal const string InsertTmpSaleMirrorSql =
        "INSERT INTO tmp_venda_espelho (IDESPELHO, IDVENDA, DSESPELHO) " +
        "VALUES (@mirrorId, @saleId, @mirror)";

    internal const string CopySaleSql =
        "INSERT INTO venda SELECT TMP.* FROM tmp_venda AS TMP WHERE TMP.IDVENDA = @saleId";

    internal const string CopySaleItemsSql =
        "INSERT INTO venda_item SELECT TMP.* FROM tmp_venda_item AS TMP " +
        "WHERE TMP.IDVENDA = @saleId";

    internal const string CopySaleMirrorSql =
        "INSERT INTO venda_espelho SELECT TMP.* FROM tmp_venda_espelho AS TMP " +
        "WHERE TMP.IDVENDA = @saleId";

    internal const string CopySalePaymentsSql =
        "INSERT INTO venda_moeda SELECT TMP.* FROM tmp_venda_moeda AS TMP " +
        "WHERE TMP.IDVENDA = @saleId";

    internal const string SelectSaleItemsForStockSql =
        "SELECT I.IDPRODUTO, I.SQITEM, I.NUQTD, P.CTPRODUTO, P.NMPRODUTO, V.SQVENDA, C.SQCAIXA " +
        "FROM venda_item AS I " +
        "INNER JOIN produto AS P ON I.IDPRODUTO = P.IDPRODUTO " +
        "INNER JOIN venda AS V ON I.IDVENDA = V.IDVENDA " +
        "INNER JOIN caixa AS C ON V.IDCAIXA = C.IDCAIXA " +
        "WHERE I.IDVENDA = @saleId ORDER BY I.SQITEM";

    internal const string SelectCompositionForStockSql =
        "SELECT PC.IDPRODUTO_COMP, PC.IDESTOQUE, PC.NUQTD, P.CTPRODUTO " +
        "FROM prod_composicao AS PC " +
        "INNER JOIN produto AS P ON PC.IDPRODUTO_COMP = P.IDPRODUTO " +
        "WHERE PC.IDPRODUTO = @productId";

    internal const string SelectStockProductSql =
        "SELECT IDESTOQUE_PROD FROM estoque_prod " +
        "WHERE IDESTOQUE = @stockId AND IDPRODUTO = @productId LIMIT 1 FOR UPDATE";

    internal const string InsertStockProductSql =
        "INSERT INTO estoque_prod (IDESTOQUE_PROD, IDESTOQUE, IDPRODUTO, NUQTD) " +
        "VALUES (@stockProductId, @stockId, @productId, @quantity)";

    internal const string DecreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD - @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string InsertStockHistorySql =
        "INSERT INTO estoquehst (IDESTOQUEHST, IDESTOQUE, IDPRODUTO, IDITEM, IDLANC, DTHRHST, " +
        "NMUSUARIO, TPHST, DSHST, QTDHST) " +
        "VALUES (@historyId, @stockId, @productId, NULL, NULL, NOW(), @userName, @type, " +
        "@description, @quantity)";

    internal const string UseVouchersSql =
        "UPDATE vale SET STVALE = @usedStatus WHERE IDVALE IN " +
        "(SELECT COALESCE(IDVALE, 0) FROM venda_moeda WHERE IDVENDA = @saleId)";

    internal const string DeleteTmpSalePaymentsSql =
        "DELETE FROM tmp_venda_moeda WHERE IDVENDA = @saleId";

    internal const string DeleteTmpSaleMirrorSql =
        "DELETE FROM tmp_venda_espelho WHERE IDVENDA = @saleId";

    internal const string DeleteTmpSaleItemsSql =
        "DELETE FROM tmp_venda_item WHERE IDVENDA = @saleId";

    internal const string DeleteTmpSaleSql = "DELETE FROM tmp_venda WHERE IDVENDA = @saleId";

    internal const string SelectSaleForCancelSql =
        "SELECT V.STVENDA, C.STCAIXA, V.SQVENDA FROM venda AS V " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "WHERE V.IDVENDA = @saleId AND C.IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectSaleFiscalSql =
        "SELECT VF.TPDOC FROM venda AS V " +
        "INNER JOIN venda_fiscal AS VF ON V.IDVENDA = VF.IDVENDA " +
        "WHERE V.IDVENDA = @saleId LIMIT 1";

    internal const string CancelSaleSql =
        "UPDATE venda SET STVENDA = @cancelledStatus, STEMISSAO = @cancelledEmission " +
        "WHERE IDVENDA = @saleId";

    internal const string InsertSaleCancellationSql =
        "INSERT INTO venda_cancel (IDVENDACANCEL, IDVENDA, IDUSUARIOCANCEL, DTHRCANCEL, " +
        "DSMOTIVO, DSPROTOCOLO, DSXML) " +
        "VALUES (@cancellationId, @saleId, @userId, NOW(), @reason, @protocol, @xml)";

    internal const string SelectOpenCashStockSql =
        "SELECT P.IDESTOQUE FROM caixa AS C " +
        "INNER JOIN pdv AS P ON P.IDPDV = C.IDPDV " +
        "INNER JOIN funcionario AS F ON F.IDFUNC = C.IDFUNC " +
        "WHERE ((C.STCAIXA = 1) OR (C.DTHRFECH IS NULL)) " +
        "AND C.IDEMPRESA = @companyId AND F.IDUSUARIO = @userId LIMIT 1";

    internal const string SelectOpenCashIdSql =
        "SELECT C.IDCAIXA FROM caixa AS C " +
        "INNER JOIN funcionario AS F ON F.IDFUNC = C.IDFUNC " +
        "WHERE ((C.STCAIXA = 1) OR (C.DTHRFECH IS NULL)) " +
        "AND C.IDEMPRESA = @companyId AND F.IDUSUARIO = @userId LIMIT 1";

    internal const string SelectSaleIdByNumberSql =
        "SELECT V.IDVENDA FROM venda AS V " +
        "WHERE V.IDCAIXA = @cashId AND V.SQVENDA = @number " +
        "ORDER BY V.IDVENDA DESC LIMIT 1";

    internal const string SelectProductSearchSql =
        "SELECT P.IDPRODUTO, P.CDPRODUTO, P.NMPRODUTO, P.CTPRODUTO, P.UNVENDA, P.NUPRECO, " +
        "P.VLCUSTOMEDIO, P.PCIBPTFED, P.PCIBPTEST, P.PCIBPTMUN, P.PCIBPTIMP, " +
        "COALESCE((SELECT SUM(EP.NUQTD) FROM estoque_prod AS EP " +
        "WHERE EP.IDESTOQUE = @stockId AND EP.IDPRODUTO = P.IDPRODUTO), 0) " +
        "FROM produto AS P " +
        "WHERE P.IDEMPRESA = @companyId AND P.STPRODUTO = 1 " +
        "AND (P.CDPRODUTO = @query OR P.IDPRODUTO = @numericQuery " +
        "OR P.NMPRODUTO LIKE @pattern " +
        "OR EXISTS (SELECT 1 FROM prod_barra AS PB " +
        "WHERE PB.IDPRODUTO = P.IDPRODUTO AND PB.CDBARRA = @query)) " +
        "ORDER BY CASE " +
        "WHEN P.CDPRODUTO = @query THEN 0 " +
        "WHEN P.IDPRODUTO = @numericQuery THEN 0 " +
        "WHEN EXISTS (SELECT 1 FROM prod_barra AS PB " +
        "WHERE PB.IDPRODUTO = P.IDPRODUTO AND PB.CDBARRA = @query) THEN 0 " +
        "ELSE 1 END, P.NMPRODUTO, P.IDPRODUTO " +
        "LIMIT @limit";

    internal const string SelectCustomerSearchSql =
        "SELECT C.IDCLIENTE, C.CDCLIENTE, C.NMCLIENTE, COALESCE(PF.NUCPF, PJ.NUCNPJ) " +
        "FROM cliente AS C " +
        "LEFT JOIN clientepf AS PF ON PF.IDCLIENTE = C.IDCLIENTE " +
        "LEFT JOIN clientepj AS PJ ON PJ.IDCLIENTE = C.IDCLIENTE " +
        "WHERE C.STCLIENTE = 1 " +
        "AND (C.CDCLIENTE = @query OR C.NMCLIENTE LIKE @pattern " +
        "OR PF.NUCPF = @query OR PJ.NUCNPJ = @query) " +
        "ORDER BY CASE WHEN C.CDCLIENTE = @query THEN 0 ELSE 1 END, " +
        "C.NMCLIENTE, C.IDCLIENTE LIMIT @limit";

    internal const string SelectVoucherByCodeSql =
        "SELECT IDVALE, CDVALE, CDBARRA, TPVALE, STVALE, VLVALE FROM vale " +
        "WHERE IDEMPRESA = @companyId AND (CDBARRA = @code OR CDVALE = @code) LIMIT 1";

    internal const string SelectSaleDetailSql =
        "SELECT V.IDVENDA, V.SQVENDA, V.IDCAIXA, C.SQCAIXA, V.DTHRVENDA, V.IDCLIENTE, " +
        "CLI.NMCLIENTE, V.NUCPFCNPJ, V.VLVENDA, V.VLACRES, V.VLDESC, V.VLTOTAL, V.STVENDA, " +
        "V.STEMISSAO, V.TPDOC, V.DSINFCOMPL " +
        "FROM venda AS V " +
        "INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA " +
        "LEFT JOIN cliente AS CLI ON CLI.IDCLIENTE = V.IDCLIENTE " +
        "WHERE V.IDVENDA = @saleId AND C.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectSaleItemDetailSql =
        "SELECT I.IDVENDA_ITEM, I.IDPRODUTO, P.CDPRODUTO, P.NMPRODUTO, I.SQITEM, I.VLUNIT, " +
        "I.NUQTD, I.VLITEM, I.VLACRES, I.VLDESC, I.VLTOTAL, I.STITEM " +
        "FROM venda_item AS I LEFT JOIN produto AS P ON P.IDPRODUTO = I.IDPRODUTO " +
        "WHERE I.IDVENDA = @saleId ORDER BY I.SQITEM, I.IDVENDA_ITEM";

    internal const string SelectSalePaymentDetailSql =
        "SELECT VM.IDVENDA_MOEDA, VM.IDMOEDA, M.DSMOEDA, M.TPMOEDA, VM.IDVALE, VM.VLPAGO, " +
        "VM.VLTROCO, VM.NSU, VM.NUPARCELAS " +
        "FROM venda_moeda AS VM LEFT JOIN moeda AS M ON M.IDMOEDA = VM.IDMOEDA " +
        "WHERE VM.IDVENDA = @saleId ORDER BY VM.IDVENDA_MOEDA";

    internal const string DefaultButtonColor = "#f0f0f0";
    internal const string DefaultFontColor = "#000000";

    private static readonly Dictionary<string, string> LegacyNamedColors = new(
        StringComparer.OrdinalIgnoreCase)
    {
        ["clBlack"] = "#000000",
        ["clMaroon"] = "#800000",
        ["clGreen"] = "#008000",
        ["clOlive"] = "#808000",
        ["clNavy"] = "#000080",
        ["clPurple"] = "#800080",
        ["clTeal"] = "#008080",
        ["clGray"] = "#808080",
        ["clSilver"] = "#c0c0c0",
        ["clRed"] = "#ff0000",
        ["clLime"] = "#00ff00",
        ["clYellow"] = "#ffff00",
        ["clBlue"] = "#0000ff",
        ["clFuchsia"] = "#ff00ff",
        ["clAqua"] = "#00ffff",
        ["clWhite"] = "#ffffff",
        ["clMoneyGreen"] = "#c0dcc0",
        ["clSkyBlue"] = "#a6caf0",
        ["clCream"] = "#fffbf0",
        ["clMedGray"] = "#a4a0a0",
        ["clBtnFace"] = "#f0f0f0",
        ["clWindow"] = "#ffffff",
        ["clBtnText"] = "#000000",
        ["clWindowText"] = "#000000",
        ["clHighlight"] = "#0078d7",
        ["clGrayText"] = "#6d6d6d"
    };

    private readonly string _connectionString;

    public MySqlSaleRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<SaleLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var currencies = new List<SaleCurrencyOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectCurrenciesSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@activeStatus", MySqlDbType.Int32).Value =
                SaleRules.ActiveCurrencyStatus;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                currencies.Add(new SaleCurrencyOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty,
                    ReadString(reader, 2) ?? string.Empty,
                    reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
                    !reader.IsDBNull(4) && Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture) == 1,
                    ReadString(reader, 5) is { Length: > 0 } shortcut ? shortcut.Trim() : null,
                    LegacyColorToHex(ReadString(reader, 6)) ?? DefaultButtonColor,
                    LegacyColorToHex(ReadString(reader, 7)) ?? DefaultFontColor));
            }
        }

        var negativeStock = IsConfigValue(
            await ReadConfigAsync(connection, null, SaleRules.NegativeStockConfigKey, companyId, cancellationToken),
            SaleRules.NegativeStockEnabledValue);
        var noCoupon = IsConfigValue(
            await ReadConfigAsync(connection, null, SaleRules.NoCouponConfigKey, companyId, cancellationToken),
            SaleRules.CouponSkippedValue);
        var preSaleActive = IsConfigValue(
            await ReadConfigAsync(connection, null, SaleRules.PreSaleConfigKey, companyId, cancellationToken),
            SaleRules.PreSaleEnabledValue);

        return new SaleLookups(
            currencies,
            negativeStock,
            !noCoupon && !preSaleActive);
    }

    public async Task<IReadOnlyList<SaleProductOption>> SearchProductsAsync(
        long companyId,
        long userId,
        string query,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var stockId = await SelectOpenCashStockAsync(
            connection,
            companyId,
            userId,
            cancellationToken);
        long.TryParse(query, NumberStyles.None, CultureInfo.InvariantCulture, out var numericQuery);

        var products = new List<SaleProductOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectProductSearchSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId ?? 0L;
            command.Parameters.Add("@query", MySqlDbType.VarChar).Value = query;
            command.Parameters.Add("@numericQuery", MySqlDbType.Int64).Value = numericQuery;
            command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value = $"%{query}%";
            command.Parameters.Add("@limit", MySqlDbType.Int32).Value = SaleRules.SearchResultLimit;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                products.Add(new SaleProductOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty,
                    ReadString(reader, 2) ?? string.Empty,
                    ReadString(reader, 3) ?? string.Empty,
                    ProductTypeLabel(ReadString(reader, 3)),
                    ReadString(reader, 4) ?? string.Empty,
                    ReadMoney(reader, 5),
                    ReadMoney(reader, 6),
                    ReadQuantity(reader, 11),
                    ReadPercent(reader, 7),
                    ReadPercent(reader, 8),
                    ReadPercent(reader, 9),
                    ReadPercent(reader, 10),
                    []));
            }
        }

        if (products.Count == 0)
        {
            return products;
        }

        var components = new Dictionary<long, List<SaleProductComponentOption>>();
        foreach (var product in products.Where(item => item.ProductType == SaleRules.ProductTypeCombo))
        {
            var rows = await SelectCompositionAsync(
                connection,
                null,
                long.Parse(product.ProductId, CultureInfo.InvariantCulture),
                cancellationToken);
            components[long.Parse(product.ProductId, CultureInfo.InvariantCulture)] = rows
                .Select(row => new SaleProductComponentOption(
                    row.Id.ToString(CultureInfo.InvariantCulture),
                    row.Code,
                    row.Name,
                    row.Type,
                    row.Unit,
                    SaleRules.RoundQuantity(row.Quantity),
                    row.Price,
                    row.AverageCost,
                    row.PibptFederal,
                    row.PibptState,
                    row.PibptCity,
                    row.PibptImport))
                .ToList();
        }

        return products
            .Select(product => components.TryGetValue(
                long.Parse(product.ProductId, CultureInfo.InvariantCulture),
                out var list)
                ? product with { Components = list }
                : product)
            .ToArray();
    }

    public async Task<IReadOnlyList<SaleCustomerOption>> SearchCustomersAsync(
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var customers = new List<SaleCustomerOption>();
        await using var command = connection.CreateCommand();
        command.CommandText = SelectCustomerSearchSql;
        command.Parameters.Add("@query", MySqlDbType.VarChar).Value = query;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value = $"%{query}%";
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value = limit;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            customers.Add(new SaleCustomerOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadString(reader, 3)));
        }

        return customers;
    }

    public async Task<SaleVoucherOption?> FindVoucherAsync(
        long companyId,
        string code,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectVoucherByCodeSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new SaleVoucherOption(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadInt32(reader, 3),
            ReadInt32(reader, 4),
            ReadMoney(reader, 5));
    }

    public async Task<SaleDetail?> GetAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return await ReadDetailAsync(connection, companyId, saleId, cancellationToken);
    }

    public async Task<SaleNumberLookupResult> GetByNumberAsync(
        long companyId,
        long userId,
        int number,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var cashId = await SelectOpenCashIdAsync(connection, companyId, userId, cancellationToken);
        if (cashId is null)
        {
            return new SaleNumberLookupResult(SaleNumberLookupOutcome.CashNotOpen);
        }

        long? saleId = null;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectSaleIdByNumberSql;
            command.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId.Value;
            command.Parameters.Add("@number", MySqlDbType.Int32).Value = number;
            var result = await command.ExecuteScalarAsync(cancellationToken);
            if (result is not null && result is not DBNull)
            {
                saleId = Convert.ToInt64(result, CultureInfo.InvariantCulture);
            }
        }

        if (saleId is null)
        {
            return new SaleNumberLookupResult(SaleNumberLookupOutcome.NotFound);
        }

        var detail = await ReadDetailAsync(connection, companyId, saleId.Value, cancellationToken);
        return detail is null
            ? new SaleNumberLookupResult(SaleNumberLookupOutcome.NotFound)
            : new SaleNumberLookupResult(SaleNumberLookupOutcome.Found, detail);
    }

    private static async Task<long?> SelectOpenCashIdAsync(
        MySqlConnection connection,
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectOpenCashIdSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<SaleDetail?> ReadDetailAsync(
        MySqlConnection connection,
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        SaleDetail? detail = null;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectSaleDetailSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                detail = new SaleDetail(
                    ReadInt64AsString(reader, 0),
                    ReadInt32(reader, 1),
                    ReadInt64AsString(reader, 2),
                    ReadInt32(reader, 3),
                    reader.IsDBNull(4)
                        ? null
                        : reader.GetDateTime(4).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    reader.IsDBNull(5) ? null : ReadInt64AsString(reader, 5),
                    ReadString(reader, 6),
                    ReadString(reader, 7),
                    ReadMoney(reader, 8),
                    ReadMoney(reader, 9),
                    ReadMoney(reader, 10),
                    ReadMoney(reader, 11),
                    ReadInt32(reader, 12),
                    ReadInt32(reader, 13),
                    ReadInt32(reader, 14),
                    ReadString(reader, 15),
                    [],
                    []);
            }
        }

        if (detail is null)
        {
            return null;
        }

        var items = new List<SaleDetailItem>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectSaleItemDetailSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new SaleDetailItem(
                    ReadInt64AsString(reader, 0),
                    ReadInt64AsString(reader, 1),
                    ReadString(reader, 2) ?? string.Empty,
                    ReadString(reader, 3) ?? string.Empty,
                    ReadInt32(reader, 4),
                    ReadMoney(reader, 5),
                    ReadQuantity(reader, 6),
                    ReadMoney(reader, 7),
                    ReadMoney(reader, 8),
                    ReadMoney(reader, 9),
                    ReadMoney(reader, 10),
                    ReadInt32(reader, 11)));
            }
        }

        var payments = new List<SaleDetailPayment>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectSalePaymentDetailSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                payments.Add(new SaleDetailPayment(
                    ReadInt64AsString(reader, 0),
                    ReadInt64AsString(reader, 1),
                    ReadString(reader, 2) ?? string.Empty,
                    ReadInt32(reader, 3),
                    reader.IsDBNull(4) ? null : ReadInt64(reader, 4),
                    ReadMoney(reader, 5),
                    ReadMoney(reader, 6),
                    ReadString(reader, 7),
                    ReadInt32(reader, 8)));
            }
        }

        return detail with { Items = items, Payments = payments };
    }

    public async Task<SaleCompleteResult> CompleteAsync(
        long companyId,
        long userId,
        string? userName,
        CompleteSaleCommand command,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var cash = await SelectOpenCashAsync(connection, transaction, companyId, userId, cancellationToken);
        if (cash is null)
        {
            return new SaleCompleteResult(SaleCompleteOutcome.CashNotOpen);
        }

        if (cash.StockId is null or <= 0)
        {
            return new SaleCompleteResult(SaleCompleteOutcome.StockNotAssociated);
        }

        var machineName = command.MachineName?.Trim();
        if (!string.IsNullOrEmpty(machineName)
            && !string.Equals(cash.MachineName?.Trim(), machineName, StringComparison.OrdinalIgnoreCase))
        {
            return new SaleCompleteResult(
                SaleCompleteOutcome.MachineMismatch,
                OpenMachineName: cash.MachineName);
        }

        var noCoupon = IsConfigValue(
            await ReadConfigAsync(connection, transaction, SaleRules.NoCouponConfigKey, companyId, cancellationToken),
            SaleRules.CouponSkippedValue);
        var preSaleActive = IsConfigValue(
            await ReadConfigAsync(connection, transaction, SaleRules.PreSaleConfigKey, companyId, cancellationToken),
            SaleRules.PreSaleEnabledValue);
        if (!noCoupon && !preSaleActive)
        {
            return new SaleCompleteResult(SaleCompleteOutcome.FiscalEmissionRequired);
        }

        if (command.CustomerId is > 0
            && !await CustomerExistsAsync(connection, transaction, command.CustomerId.Value, cancellationToken))
        {
            return new SaleCompleteResult(SaleCompleteOutcome.CustomerNotFound);
        }

        var lines = new List<SaleLine>();
        foreach (var item in command.Items)
        {
            var product = await SelectProductAsync(
                connection,
                transaction,
                companyId,
                item.ProductId,
                cancellationToken);
            if (product is null)
            {
                return new SaleCompleteResult(
                    SaleCompleteOutcome.ProductNotFound,
                    ProductId: item.ProductId.ToString(CultureInfo.InvariantCulture));
            }

            if (product.Status != SaleRules.ActiveProductStatus)
            {
                return new SaleCompleteResult(
                    SaleCompleteOutcome.ProductInactive,
                    ProductId: product.Id.ToString(CultureInfo.InvariantCulture),
                    ProductName: product.Name);
            }

            var quantity = SaleRules.RoundQuantity(item.Quantity);
            if (quantity <= 0 || quantity > SaleRules.MaximumQuantity)
            {
                return new SaleCompleteResult(
                    SaleCompleteOutcome.InvalidItemQuantity,
                    ProductId: product.Id.ToString(CultureInfo.InvariantCulture),
                    ProductName: product.Name);
            }

            if (product.Type == SaleRules.ProductTypeCombo)
            {
                var components = await SelectCompositionAsync(
                    connection,
                    transaction,
                    item.ProductId,
                    cancellationToken);
                if (components.Count > 0)
                {
                    foreach (var component in components)
                    {
                        var componentQuantity = SaleRules.RoundQuantity(quantity * component.Quantity);
                        if (componentQuantity <= 0)
                        {
                            continue;
                        }

                        lines.Add(SaleLine.FromComponent(component, componentQuantity));
                    }

                    continue;
                }
            }

            lines.Add(SaleLine.FromProduct(product, quantity));
        }

        var negativeStockAllowed = IsConfigValue(
            await ReadConfigAsync(connection, transaction, SaleRules.NegativeStockConfigKey, companyId, cancellationToken),
            SaleRules.NegativeStockEnabledValue);
        if (!negativeStockAllowed)
        {
            foreach (var group in lines.GroupBy(line => line.ProductId))
            {
                var required = SaleRules.RoundQuantity(group.Sum(line => line.Quantity));
                var available = SaleRules.RoundQuantity(await SelectStockQuantityAsync(
                    connection,
                    transaction,
                    cash.StockId.Value,
                    group.Key,
                    cancellationToken));
                if (required > available)
                {
                    var first = group.First();
                    return new SaleCompleteResult(
                        SaleCompleteOutcome.InsufficientStock,
                        ProductId: first.ProductId.ToString(CultureInfo.InvariantCulture),
                        ProductName: first.ProductName,
                        AvailableQuantity: available);
                }
            }
        }

        foreach (var line in lines)
        {
            line.Amount = SaleRules.RoundMoney(line.UnitPrice * line.Quantity);
            line.Total = line.Amount;
        }

        var baseTotal = SaleRules.RoundMoney(lines.Sum(line => line.Amount));
        var increase = SaleRules.RoundMoney(command.Increase);
        var discount = SaleRules.RoundMoney(command.Discount);
        if (discount > 0 && discount >= baseTotal)
        {
            return new SaleCompleteResult(SaleCompleteOutcome.DiscountExceedsSaleTotal, Total: baseTotal);
        }

        DistributeIncreaseAndDiscount(lines, increase, discount);
        var total = SaleRules.RoundMoney(lines.Sum(line => line.Total));

        var payments = new List<SalePaymentLine>();
        foreach (var payment in command.Payments)
        {
            var currency = await SelectCurrencyAsync(
                connection,
                transaction,
                companyId,
                payment.CurrencyId,
                cancellationToken);
            if (currency is null)
            {
                return new SaleCompleteResult(SaleCompleteOutcome.CurrencyNotFound);
            }

            if (currency.Status != SaleRules.ActiveCurrencyStatus)
            {
                return new SaleCompleteResult(
                    SaleCompleteOutcome.CurrencyInactive,
                    CurrencyName: currency.Name);
            }

            decimal? amount = payment.Amount;
            long? voucherId = null;
            if (payment.VoucherId is > 0)
            {
                var voucher = await SelectVoucherAsync(
                    connection,
                    transaction,
                    companyId,
                    payment.VoucherId.Value,
                    cancellationToken);
                if (voucher is null)
                {
                    return new SaleCompleteResult(
                        SaleCompleteOutcome.VoucherNotFound,
                        CurrencyName: currency.Name);
                }

                if (voucher.Status != SaleRules.VoucherStatusActive)
                {
                    return new SaleCompleteResult(
                        SaleCompleteOutcome.VoucherNotActive,
                        CurrencyName: currency.Name);
                }

                amount ??= voucher.Value;
                voucherId = voucher.Id;
            }

            if (amount is null or <= 0 || amount > SaleRules.MaximumAmount)
            {
                return new SaleCompleteResult(
                    SaleCompleteOutcome.InvalidPayment,
                    CurrencyName: currency.Name);
            }

            var roundedAmount = SaleRules.RoundMoney(amount.Value);
            var nsu = currency.UsesNsu
                ? Truncate(payment.Nsu?.Trim(), SaleRules.MaximumNsuLength)
                : null;
            var installments = currency.Type == SaleRules.CurrencyTypeCreditCard
                ? Math.Max(0, payment.Installments ?? 0)
                : 0;
            payments.Add(new SalePaymentLine(
                currency.Id,
                currency.Name,
                currency.Type,
                voucherId,
                roundedAmount,
                currency.AllowsChange,
                nsu,
                installments));
        }

        var totalPaid = SaleRules.RoundMoney(payments.Sum(payment => payment.Amount));
        if (totalPaid < total)
        {
            return new SaleCompleteResult(SaleCompleteOutcome.InsufficientPayment, Total: total);
        }

        var change = SaleRules.RoundMoney(totalPaid - total);
        var noChangePaid = SaleRules.RoundMoney(
            payments.Where(payment => !payment.AllowsChange).Sum(payment => payment.Amount));
        if (noChangePaid == total && change > 0)
        {
            return new SaleCompleteResult(
                SaleCompleteOutcome.ChangeNotAllowed,
                Total: total,
                Change: change);
        }

        var remainingChange = change;
        foreach (var payment in payments)
        {
            if (!payment.AllowsChange)
            {
                payment.Change = 0m;
                continue;
            }

            payment.Change = remainingChange;
            remainingChange = Math.Max(0m, remainingChange - payment.Amount);
        }

        var saleId = await NextUuidAsync(connection, transaction, cancellationToken);
        var saleNumber = await NextSaleNumberAsync(
            connection,
            transaction,
            cash.CashId,
            cancellationToken);
        var ibptFederal = SaleRules.RoundMoney(
            lines.Sum(line => SaleRules.RoundMoney(line.Total * line.PibptFederal / 100m)));
        var ibptState = SaleRules.RoundMoney(
            lines.Sum(line => SaleRules.RoundMoney(line.Total * line.PibptState / 100m)));
        var ibptCity = SaleRules.RoundMoney(
            lines.Sum(line => SaleRules.RoundMoney(line.Total * line.PibptCity / 100m)));
        var ibptImport = SaleRules.RoundMoney(
            lines.Sum(line => SaleRules.RoundMoney(line.Total * line.PibptImport / 100m)));

        await InsertTmpSaleAsync(
            connection,
            transaction,
            saleId,
            cash.CashId,
            saleNumber,
            command,
            baseTotal,
            increase,
            discount,
            total,
            ibptFederal,
            ibptState,
            ibptCity,
            ibptImport,
            cancellationToken);

        var sequence = 0;
        foreach (var line in lines)
        {
            sequence++;
            line.ItemId = await NextUuidAsync(connection, transaction, cancellationToken);
            await InsertTmpSaleItemAsync(
                connection,
                transaction,
                saleId,
                sequence,
                line,
                cancellationToken);
        }

        foreach (var payment in payments)
        {
            payment.PaymentId = await NextUuidAsync(connection, transaction, cancellationToken);
            await InsertTmpSalePaymentAsync(
                connection,
                transaction,
                saleId,
                payment,
                cancellationToken);
        }

        var mirror = string.IsNullOrWhiteSpace(command.Mirror) ? null : command.Mirror;
        if (mirror is not null)
        {
            await InsertTmpSaleMirrorAsync(
                connection,
                transaction,
                saleId,
                mirror,
                cancellationToken);
        }

        await ExecuteForSaleAsync(connection, transaction, CopySaleSql, saleId, cancellationToken);
        await ExecuteForSaleAsync(connection, transaction, CopySaleItemsSql, saleId, cancellationToken);
        await WithdrawStockAsync(
            connection,
            transaction,
            saleId,
            cash.StockId.Value,
            Truncate(userName?.Trim(), SaleRules.MaximumUserNameLength) ?? string.Empty,
            cancellationToken);
        if (mirror is not null)
        {
            await ExecuteForSaleAsync(connection, transaction, CopySaleMirrorSql, saleId, cancellationToken);
        }

        await ExecuteForSaleAsync(connection, transaction, CopySalePaymentsSql, saleId, cancellationToken);

        await using (var useVoucherCommand = connection.CreateCommand())
        {
            useVoucherCommand.Transaction = transaction;
            useVoucherCommand.CommandText = UseVouchersSql;
            useVoucherCommand.Parameters.Add("@usedStatus", MySqlDbType.Int32).Value =
                SaleRules.VoucherStatusUsed;
            useVoucherCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await useVoucherCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await ExecuteForSaleAsync(connection, transaction, DeleteTmpSalePaymentsSql, saleId, cancellationToken);
        await ExecuteForSaleAsync(connection, transaction, DeleteTmpSaleMirrorSql, saleId, cancellationToken);
        await ExecuteForSaleAsync(connection, transaction, DeleteTmpSaleItemsSql, saleId, cancellationToken);
        await ExecuteForSaleAsync(connection, transaction, DeleteTmpSaleSql, saleId, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new SaleCompleteResult(
            SaleCompleteOutcome.Success,
            SaleId: saleId.ToString(CultureInfo.InvariantCulture),
            Number: saleNumber,
            Total: total,
            Change: change);
    }

    public async Task<SaleCancelResult> CancelAsync(
        long companyId,
        long userId,
        long saleId,
        string reason,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        int status;
        int cashStatus;
        int number;
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = SelectSaleForCancelSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new SaleCancelResult(SaleCancelOutcome.NotFound);
            }

            status = ReadInt32(reader, 0);
            cashStatus = ReadInt32(reader, 1);
            number = ReadInt32(reader, 2);
        }

        if (status != SaleRules.ActiveSaleStatus || cashStatus != SaleRules.OpenCashStatus)
        {
            return new SaleCancelResult(SaleCancelOutcome.NotCancellable);
        }

        int? fiscalDocType = null;
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = SelectSaleFiscalSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            var result = await command.ExecuteScalarAsync(cancellationToken);
            if (result is not null and not DBNull)
            {
                fiscalDocType = Convert.ToInt32(result, CultureInfo.InvariantCulture);
            }
        }

        if (fiscalDocType is not null)
        {
            return new SaleCancelResult(
                SaleCancelOutcome.HasFiscalDocument,
                SaleId: saleId.ToString(CultureInfo.InvariantCulture),
                Number: number,
                FiscalDocumentType: fiscalDocType);
        }

        var cancellationId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = CancelSaleSql;
            command.Parameters.Add("@cancelledStatus", MySqlDbType.Int32).Value =
                SaleRules.CancelledSaleStatus;
            command.Parameters.Add("@cancelledEmission", MySqlDbType.Int32).Value =
                SaleRules.CancelledEmissionStatus;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSaleCancellationSql;
            command.Parameters.Add("@cancellationId", MySqlDbType.Int64).Value = cancellationId;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            command.Parameters.Add("@reason", MySqlDbType.VarChar).Value = reason;
            command.Parameters.Add("@protocol", MySqlDbType.VarChar).Value = string.Empty;
            command.Parameters.Add("@xml", MySqlDbType.LongText).Value = string.Empty;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UseVouchersSql;
            command.Parameters.Add("@usedStatus", MySqlDbType.Int32).Value =
                SaleRules.VoucherStatusActive;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new SaleCancelResult(
            SaleCancelOutcome.Success,
            SaleId: saleId.ToString(CultureInfo.InvariantCulture),
            Number: number);
    }

    internal static void DistributeIncreaseAndDiscount(
        IList<SaleLine> lines,
        decimal increase,
        decimal discount)
    {
        if (increase == 0 && discount == 0)
        {
            return;
        }

        var isDiscount = discount > 0;
        var remaining = isDiscount ? discount : increase;
        foreach (var line in lines)
        {
            if (isDiscount)
            {
                if (remaining < line.Amount)
                {
                    line.Discount = remaining;
                    remaining = 0;
                }
                else
                {
                    line.Discount = Math.Max(0m, line.Amount - 0.01m);
                    remaining -= line.Discount;
                }
            }
            else
            {
                line.Increase = remaining;
                remaining = 0;
            }

            line.Total = SaleRules.RoundMoney(line.Amount + line.Increase - line.Discount);
            if (remaining == 0)
            {
                break;
            }
        }
    }

    internal static string? LegacyColorToHex(string? legacyColor)
    {
        if (string.IsNullOrWhiteSpace(legacyColor))
        {
            return null;
        }

        var value = legacyColor.Trim();
        if (value.StartsWith('$'))
        {
            var digits = value[1..];
            if (digits.Length != 8 || !digits.All(Uri.IsHexDigit))
            {
                return null;
            }

            var blue = digits[2..4];
            var green = digits[4..6];
            var red = digits[6..8];
            return $"#{red}{green}{blue}".ToLowerInvariant();
        }

        return LegacyNamedColors.TryGetValue(value, out var hex) ? hex : null;
    }

    internal static string ProductTypeLabel(string? productType) => productType switch
    {
        "1" => "Simples",
        "2" => "Composto",
        "3" => "Combo",
        "4" => "Insumo",
        _ => "Indefinido"
    };

    internal static bool IsConfigValue(string? value, string expected) =>
        string.Equals(value?.Trim(), expected, StringComparison.OrdinalIgnoreCase);

    private static async Task<OpenCashInfo?> SelectOpenCashAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectOpenCashSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new OpenCashInfo(
            ReadInt64(reader, 0),
            ReadInt32(reader, 2),
            reader.IsDBNull(3) ? null : ReadInt64(reader, 3),
            ReadString(reader, 4));
    }

    private static async Task<int> NextSaleNumberAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long cashId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectNextSaleNumberSql;
        command.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    private static async Task<string?> ReadConfigAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string key,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectConfigSql;
        command.Parameters.Add("@key", MySqlDbType.VarChar).Value = key;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    private static async Task<bool> CustomerExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long customerId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCustomerSql;
        command.Parameters.Add("@customerId", MySqlDbType.Int64).Value = customerId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null and not DBNull;
    }

    private static async Task<ProductRow?> SelectProductAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectProductSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ProductRow(
            ReadInt64(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadString(reader, 3) ?? string.Empty,
            ReadString(reader, 4) ?? string.Empty,
            ReadInt32(reader, 5),
            ReadMoney(reader, 6),
            ReadMoney(reader, 7),
            ReadPercent(reader, 8),
            ReadPercent(reader, 9),
            ReadPercent(reader, 10),
            ReadPercent(reader, 11));
    }

    private static async Task<long?> SelectOpenCashStockAsync(
        MySqlConnection connection,
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectOpenCashStockSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<List<CompositionRow>> SelectCompositionAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long productId,
        CancellationToken cancellationToken)
    {
        var rows = new List<CompositionRow>();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCompositionSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new CompositionRow(
                ReadInt64(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadString(reader, 3) ?? string.Empty,
                ReadString(reader, 4) ?? string.Empty,
                ReadQuantity(reader, 5),
                ReadMoney(reader, 6),
                ReadMoney(reader, 7),
                ReadPercent(reader, 8),
                ReadPercent(reader, 9),
                ReadPercent(reader, 10),
                ReadPercent(reader, 11)));
        }

        return rows;
    }

    private static async Task<decimal> SelectStockQuantityAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long stockId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectStockQuantitySql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0m
            : Convert.ToDecimal(result, CultureInfo.InvariantCulture);
    }

    private static async Task<CurrencyRow?> SelectCurrencyAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long currencyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCurrencySql;
        command.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new CurrencyRow(
            ReadInt64(reader, 0),
            ReadString(reader, 2) ?? string.Empty,
            ReadInt32(reader, 3),
            ReadInt32(reader, 4),
            !reader.IsDBNull(5) && ReadInt32(reader, 5) == 1);
    }

    private static async Task<VoucherRow?> SelectVoucherAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectVoucherSql;
        command.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new VoucherRow(ReadInt64(reader, 0), ReadInt32(reader, 1), ReadMoney(reader, 2));
    }

    private static async Task InsertTmpSaleAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long saleId,
        long cashId,
        int saleNumber,
        CompleteSaleCommand command,
        decimal amount,
        decimal increase,
        decimal discount,
        decimal total,
        decimal ibptFederal,
        decimal ibptState,
        decimal ibptCity,
        decimal ibptImport,
        CancellationToken cancellationToken)
    {
        await using var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = InsertTmpSaleSql;
        insertCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        insertCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
        insertCommand.Parameters.Add("@customerId", MySqlDbType.Int64).Value =
            command.CustomerId is > 0 ? command.CustomerId.Value : DBNull.Value;
        insertCommand.Parameters.Add("@number", MySqlDbType.Int32).Value = saleNumber;
        insertCommand.Parameters.Add("@document", MySqlDbType.VarChar).Value =
            Truncate(command.CustomerDocument?.Trim(), SaleRules.MaximumCustomerDocumentLength)
                ?? (object)DBNull.Value;
        insertCommand.Parameters.Add("@amount", MySqlDbType.Decimal).Value = amount;
        insertCommand.Parameters.Add("@increase", MySqlDbType.Decimal).Value = increase;
        insertCommand.Parameters.Add("@discount", MySqlDbType.Decimal).Value = discount;
        insertCommand.Parameters.Add("@total", MySqlDbType.Decimal).Value = total;
        insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = SaleRules.ActiveSaleStatus;
        insertCommand.Parameters.Add("@observations", MySqlDbType.VarChar).Value =
            Truncate(command.Observations?.Trim(), SaleRules.MaximumObservationLength)
                ?? string.Empty;
        insertCommand.Parameters.Add("@ibptFederal", MySqlDbType.Decimal).Value = ibptFederal;
        insertCommand.Parameters.Add("@ibptState", MySqlDbType.Decimal).Value = ibptState;
        insertCommand.Parameters.Add("@ibptCity", MySqlDbType.Decimal).Value = ibptCity;
        insertCommand.Parameters.Add("@ibptImport", MySqlDbType.Decimal).Value = ibptImport;
        insertCommand.Parameters.Add("@fiscalDoc", MySqlDbType.Int32).Value = SaleRules.FiscalDocNfce;
        insertCommand.Parameters.Add("@emission", MySqlDbType.Int32).Value = 0;
        insertCommand.Parameters.Add("@origin", MySqlDbType.Int32).Value = SaleRules.DirectSaleOrigin;
        await insertCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertTmpSaleItemAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long saleId,
        int sequence,
        SaleLine line,
        CancellationToken cancellationToken)
    {
        await using var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = InsertTmpSaleItemSql;
        insertCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value = line.ItemId;
        insertCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = line.ProductId;
        insertCommand.Parameters.Add("@sequence", MySqlDbType.Int32).Value = sequence;
        insertCommand.Parameters.Add("@unitPrice", MySqlDbType.Decimal).Value = line.UnitPrice;
        insertCommand.Parameters.Add("@quantity", MySqlDbType.Decimal).Value = line.Quantity;
        insertCommand.Parameters.Add("@amount", MySqlDbType.Decimal).Value = line.Amount;
        insertCommand.Parameters.Add("@increase", MySqlDbType.Decimal).Value = line.Increase;
        insertCommand.Parameters.Add("@discount", MySqlDbType.Decimal).Value = line.Discount;
        insertCommand.Parameters.Add("@total", MySqlDbType.Decimal).Value = line.Total;
        insertCommand.Parameters.Add("@averageCost", MySqlDbType.Decimal).Value = line.AverageCost;
        insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = SaleRules.ActiveItemStatus;
        insertCommand.Parameters.Add("@ibptFederal", MySqlDbType.Decimal).Value = line.PibptFederal;
        insertCommand.Parameters.Add("@ibptState", MySqlDbType.Decimal).Value = line.PibptState;
        insertCommand.Parameters.Add("@ibptCity", MySqlDbType.Decimal).Value = line.PibptCity;
        insertCommand.Parameters.Add("@ibptImport", MySqlDbType.Decimal).Value = line.PibptImport;
        await insertCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertTmpSalePaymentAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long saleId,
        SalePaymentLine payment,
        CancellationToken cancellationToken)
    {
        await using var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = InsertTmpSalePaymentSql;
        insertCommand.Parameters.Add("@paymentId", MySqlDbType.Int64).Value = payment.PaymentId;
        insertCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        insertCommand.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = payment.CurrencyId;
        insertCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value =
            payment.VoucherId is > 0 ? payment.VoucherId.Value : DBNull.Value;
        insertCommand.Parameters.Add("@amount", MySqlDbType.Decimal).Value = payment.Amount;
        insertCommand.Parameters.Add("@change", MySqlDbType.Decimal).Value = payment.Change;
        insertCommand.Parameters.Add("@nsu", MySqlDbType.VarChar).Value =
            payment.Nsu is null ? DBNull.Value : payment.Nsu;
        insertCommand.Parameters.Add("@installments", MySqlDbType.Int32).Value = payment.Installments;
        await insertCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertTmpSaleMirrorAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long saleId,
        string mirror,
        CancellationToken cancellationToken)
    {
        var mirrorId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = InsertTmpSaleMirrorSql;
        insertCommand.Parameters.Add("@mirrorId", MySqlDbType.Int64).Value = mirrorId;
        insertCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        insertCommand.Parameters.Add("@mirror", MySqlDbType.LongText).Value = mirror;
        await insertCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ExecuteForSaleAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task WithdrawStockAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long saleId,
        long stockId,
        string userName,
        CancellationToken cancellationToken)
    {
        var items = new List<StockWithdrawalItem>();
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = SelectSaleItemsForStockSql;
            command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new StockWithdrawalItem(
                    ReadInt64(reader, 0),
                    ReadQuantity(reader, 2),
                    ReadString(reader, 3) ?? string.Empty,
                    ReadString(reader, 4) ?? string.Empty,
                    ReadInt32(reader, 5),
                    ReadInt32(reader, 6)));
            }
        }

        foreach (var item in items)
        {
            var baseDescription =
                $"Retirada pela venda nº {item.SaleNumber} do caixa nº {item.CashNumber}";
            if (item.ProductType is SaleRules.ProductTypeComposite or SaleRules.ProductTypeCombo)
            {
                var description =
                    $"{baseDescription} produto {ProductTypeLabel(item.ProductType)} {item.ProductName}";
                await WithdrawCompositionAsync(
                    connection,
                    transaction,
                    item.ProductId,
                    item.Quantity,
                    stockId,
                    userName,
                    description,
                    cancellationToken);
            }
            else
            {
                await WithdrawProductAsync(
                    connection,
                    transaction,
                    stockId,
                    item.ProductId,
                    item.Quantity,
                    userName,
                    baseDescription,
                    cancellationToken);
            }
        }
    }

    private static async Task WithdrawCompositionAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long productId,
        decimal parentQuantity,
        long saleStockId,
        string userName,
        string description,
        CancellationToken cancellationToken)
    {
        var components = new List<CompositionStockRow>();
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = SelectCompositionForStockSql;
            command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                components.Add(new CompositionStockRow(
                    ReadInt64(reader, 0),
                    ReadInt64(reader, 1),
                    ReadQuantity(reader, 2),
                    ReadString(reader, 3) ?? string.Empty));
            }
        }

        foreach (var component in components)
        {
            var quantity = SaleRules.RoundQuantity(parentQuantity * component.Quantity);
            if (component.ProductType is SaleRules.ProductTypeComposite or SaleRules.ProductTypeCombo)
            {
                await WithdrawCompositionAsync(
                    connection,
                    transaction,
                    component.ProductId,
                    quantity,
                    saleStockId,
                    userName,
                    description,
                    cancellationToken);
                continue;
            }

            var stockId = component.StockId > 0 ? component.StockId : saleStockId;
            await WithdrawProductAsync(
                connection,
                transaction,
                stockId,
                component.ProductId,
                quantity,
                userName,
                description,
                cancellationToken);
        }
    }

    private static async Task WithdrawProductAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long stockId,
        long productId,
        decimal quantity,
        string userName,
        string description,
        CancellationToken cancellationToken)
    {
        long? stockProductId = null;
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = SelectStockProductSql;
            command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            var result = await command.ExecuteScalarAsync(cancellationToken);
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
            insertCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value = newStockProductId;
            insertCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            insertCommand.Parameters.Add("@quantity", MySqlDbType.Decimal).Value = -quantity;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            await using var updateCommand = connection.CreateCommand();
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = DecreaseStockProductSql;
            updateCommand.Parameters.Add("@quantity", MySqlDbType.Decimal).Value = quantity;
            updateCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value =
                stockProductId.Value;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using var historyCommand = connection.CreateCommand();
        historyCommand.Transaction = transaction;
        historyCommand.CommandText = InsertStockHistorySql;
        historyCommand.Parameters.Add("@historyId", MySqlDbType.Int64).Value = historyId;
        historyCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = userName;
        historyCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = SaleRules.StockHistoryExit;
        historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
            Truncate(description, SaleRules.MaximumStockDescriptionLength) ?? string.Empty;
        historyCommand.Parameters.Add("@quantity", MySqlDbType.Decimal).Value = quantity;
        await historyCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<long> NextUuidAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectUuidShortSql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static string? Truncate(string? value, int maximumLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length <= maximumLength ? value : value[..maximumLength];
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

    private static long ReadInt64(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0L
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static decimal ReadMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : SaleRules.RoundMoney(Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture));

    private static decimal ReadQuantity(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : SaleRules.RoundQuantity(Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture));

    private static decimal ReadPercent(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private sealed record OpenCashInfo(long CashId, int CashNumber, long? StockId, string? MachineName);

    internal sealed record ProductRow(
        long Id,
        string Code,
        string Name,
        string Type,
        string Unit,
        int Status,
        decimal Price,
        decimal AverageCost,
        decimal PibptFederal,
        decimal PibptState,
        decimal PibptCity,
        decimal PibptImport);

    internal sealed record CompositionRow(
        long Id,
        string Code,
        string Name,
        string Type,
        string Unit,
        decimal Quantity,
        decimal Price,
        decimal AverageCost,
        decimal PibptFederal,
        decimal PibptState,
        decimal PibptCity,
        decimal PibptImport);

    private sealed record CompositionStockRow(
        long ProductId,
        long StockId,
        decimal Quantity,
        string ProductType);

    private sealed record StockWithdrawalItem(
        long ProductId,
        decimal Quantity,
        string ProductType,
        string ProductName,
        int SaleNumber,
        int CashNumber);

    private sealed record CurrencyRow(
        long Id,
        string Name,
        int Status,
        int Type,
        bool AllowsChange)
    {
        public bool UsesNsu => Type is SaleRules.CurrencyTypeCreditCard or SaleRules.CurrencyTypeDebitCard;
    }

    private sealed record VoucherRow(long Id, int Status, decimal Value);

    internal sealed class SaleLine
    {
        public SaleLine(
            long productId,
            string productName,
            decimal unitPrice,
            decimal quantity,
            decimal averageCost,
            decimal pibptFederal,
            decimal pibptState,
            decimal pibptCity,
            decimal pibptImport)
        {
            ProductId = productId;
            ProductName = productName;
            UnitPrice = unitPrice;
            Quantity = quantity;
            AverageCost = averageCost;
            PibptFederal = pibptFederal;
            PibptState = pibptState;
            PibptCity = pibptCity;
            PibptImport = pibptImport;
        }

        public long ItemId { get; set; }

        public long ProductId { get; }

        public string ProductName { get; }

        public decimal UnitPrice { get; }

        public decimal Quantity { get; }

        public decimal AverageCost { get; }

        public decimal PibptFederal { get; }

        public decimal PibptState { get; }

        public decimal PibptCity { get; }

        public decimal PibptImport { get; }

        public decimal Amount { get; set; }

        public decimal Increase { get; set; }

        public decimal Discount { get; set; }

        public decimal Total { get; set; }

        public static SaleLine FromProduct(ProductRow product, decimal quantity) =>
            new(
                product.Id,
                product.Name,
                product.Price,
                quantity,
                product.AverageCost,
                product.PibptFederal,
                product.PibptState,
                product.PibptCity,
                product.PibptImport);

        public static SaleLine FromComponent(CompositionRow component, decimal quantity) =>
            new(
                component.Id,
                component.Name,
                component.Price,
                quantity,
                component.AverageCost,
                component.PibptFederal,
                component.PibptState,
                component.PibptCity,
                component.PibptImport);
    }

    private sealed class SalePaymentLine
    {
        public SalePaymentLine(
            long currencyId,
            string currencyName,
            int currencyType,
            long? voucherId,
            decimal amount,
            bool allowsChange,
            string? nsu,
            int installments)
        {
            CurrencyId = currencyId;
            CurrencyName = currencyName;
            CurrencyType = currencyType;
            VoucherId = voucherId;
            Amount = amount;
            AllowsChange = allowsChange;
            Nsu = nsu;
            Installments = installments;
        }

        public long PaymentId { get; set; }

        public long CurrencyId { get; }

        public string CurrencyName { get; }

        public int CurrencyType { get; }

        public long? VoucherId { get; }

        public decimal Amount { get; }

        public bool AllowsChange { get; }

        public string? Nsu { get; }

        public int Installments { get; }

        public decimal Change { get; set; }
    }
}
