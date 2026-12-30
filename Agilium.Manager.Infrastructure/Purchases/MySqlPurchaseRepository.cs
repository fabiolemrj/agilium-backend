using System.Globalization;
using Agilium.Manager.Application.Purchases;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Purchases;

public sealed class MySqlPurchaseRepository : IPurchaseRepository
{
    internal const string SelectPageSql =
        "SELECT C.IDCOMPRA, C.CDCOMPRA, C.STCOMPRA, C.DTCOMPRA, C.DTCAD, C.IDFORN, F.NMFANTASIA, " +
        "T.DTTURNO, T.NUTURNO, C.NUNF, C.DSSERIENF, C.TPCOMPROVANTE, C.VLTOTPROD, C.VLTOTAL, " +
        "C.STIMPORTADA, " +
        "(SELECT COUNT(*) FROM compra_item AS CI WHERE CI.IDCOMPRA = C.IDCOMPRA), " +
        "(SELECT COUNT(*) FROM compra_item AS CI " +
        "WHERE CI.IDCOMPRA = C.IDCOMPRA AND CI.IDPRODUTO IS NULL) " +
        "FROM compra AS C " +
        "LEFT JOIN fornecedor AS F ON F.IDFORN = C.IDFORN " +
        "LEFT JOIN turno AS T ON T.IDTURNO = C.IDTURNO " +
        "WHERE C.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR C.STCOMPRA = @status) " +
        "AND (@pattern IS NULL OR C.CDCOMPRA LIKE @pattern OR C.NUNF LIKE @pattern " +
        "OR F.NMFANTASIA LIKE @pattern " +
        "OR DATE_FORMAT(C.DTCOMPRA, '%d/%m/%Y') LIKE @pattern) " +
        "ORDER BY C.CDCOMPRA DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM compra AS C " +
        "LEFT JOIN fornecedor AS F ON F.IDFORN = C.IDFORN " +
        "WHERE C.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR C.STCOMPRA = @status) " +
        "AND (@pattern IS NULL OR C.CDCOMPRA LIKE @pattern OR C.NUNF LIKE @pattern " +
        "OR F.NMFANTASIA LIKE @pattern " +
        "OR DATE_FORMAT(C.DTCOMPRA, '%d/%m/%Y') LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT C.IDCOMPRA, C.CDCOMPRA, C.STCOMPRA, C.DTCOMPRA, C.DTCAD, C.IDFORN, F.NMFANTASIA, " +
        "C.IDTURNO, T.DTTURNO, T.NUTURNO, C.TPCOMPROVANTE, C.DTNF, C.NUNF, C.DSSERIENF, " +
        "C.DSCHAVENFE, C.NUCFOP, C.VLICMSRETIDO, C.VLICMS, C.VLIPI, C.VLFRETE, C.VLSEGURO, " +
        "C.VLOUTROS, C.VLDESCONTO, C.VLISENCAO, C.VLTOTPROD, C.VLTOTAL, C.DSOBS, C.STIMPORTADA, " +
        "(SELECT COALESCE(MAX(CF.STMANIFESTO), 0) FROM compra_fiscal AS CF " +
        "WHERE CF.IDCOMPRA = C.IDCOMPRA), " +
        "(SELECT COUNT(*) FROM compra_fiscal AS CF WHERE CF.IDCOMPRA = C.IDCOMPRA " +
        "AND CF.DSXML IS NOT NULL AND CF.DSXML <> '') " +
        "FROM compra AS C " +
        "LEFT JOIN fornecedor AS F ON F.IDFORN = C.IDFORN " +
        "LEFT JOIN turno AS T ON T.IDTURNO = C.IDTURNO " +
        "WHERE C.IDCOMPRA = @purchaseId AND C.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectFiscalSql =
        "SELECT C.IDCOMPRA, " +
        "(SELECT COALESCE(MAX(CF.STMANIFESTO), 0) FROM compra_fiscal AS CF " +
        "WHERE CF.IDCOMPRA = C.IDCOMPRA), " +
        "(SELECT COUNT(*) FROM compra_fiscal AS CF WHERE CF.IDCOMPRA = C.IDCOMPRA " +
        "AND CF.DSXML IS NOT NULL AND CF.DSXML <> ''), " +
        "C.DSCHAVENFE, C.NUNF, C.DSSERIENF, C.DTNF " +
        "FROM compra AS C " +
        "WHERE C.IDCOMPRA = @purchaseId AND C.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectItemsSql =
        "SELECT CI.IDITEM, CI.IDPRODUTO, P.CDPRODUTO, P.NMPRODUTO, CI.DSPRODUTO, CI.SGUN, " +
        "CI.NUQTD, CI.NURELACAO, CI.VLUNIT, CI.VLTOTAL, CI.IDESTOQUE, E.DSESTOQUE, CI.NUCFOP, " +
        "CI.CDEAN, CI.CDNCM, CI.CDCEST, CI.DTVALIDADE, CI.VLNOVOPRECOVENDA, P.STPRODUTO, " +
        "P.NURELACAO " +
        "FROM compra_item AS CI " +
        "INNER JOIN compra AS C ON C.IDCOMPRA = CI.IDCOMPRA AND C.IDEMPRESA = @companyId " +
        "LEFT JOIN produto AS P ON P.IDPRODUTO = CI.IDPRODUTO " +
        "LEFT JOIN estoque AS E ON E.IDESTOQUE = CI.IDESTOQUE " +
        "WHERE CI.IDCOMPRA = @purchaseId " +
        "ORDER BY P.NMPRODUTO, CI.IDITEM";

    internal const string SelectLookupSuppliersSql =
        "SELECT IDFORN, NMFANTASIA FROM fornecedor ORDER BY NMFANTASIA, IDFORN";

    internal const string SelectLookupShiftsSql =
        "SELECT IDTURNO, DTTURNO, NUTURNO FROM turno WHERE IDEMPRESA = @companyId " +
        "ORDER BY DTTURNO DESC, NUTURNO DESC LIMIT @limit";

    internal const string SelectLookupStocksSql =
        "SELECT IDESTOQUE, DSESTOQUE FROM estoque " +
        "WHERE IDEMPRESA = @companyId AND STESTOQUE = 1 ORDER BY DSESTOQUE";

    internal const string SelectLookupUnitsSql =
        "SELECT NMSIGLA, DSSIGLA FROM unidade WHERE STATIVO = 1 ORDER BY DSSIGLA";

    internal const string SelectProductsSql =
        "SELECT P.IDPRODUTO, P.CDPRODUTO, P.NMPRODUTO, COALESCE(P.NURELACAO, 1), " +
        "COALESCE(P.NUPRECO, 0) " +
        "FROM produto AS P " +
        "WHERE P.IDEMPRESA = @companyId AND P.STPRODUTO = 1 AND P.CTPRODUTO IN ('1', '4') " +
        "AND (@pattern IS NULL OR P.CDPRODUTO LIKE @pattern OR P.NMPRODUTO LIKE @pattern) " +
        "ORDER BY P.NMPRODUTO " +
        "LIMIT @limit";

    internal const string SupplierExistsSql =
        "SELECT COUNT(*) FROM fornecedor WHERE IDFORN = @supplierId";

    internal const string ShiftExistsSql =
        "SELECT COUNT(*) FROM turno WHERE IDTURNO = @shiftId AND IDEMPRESA = @companyId";

    internal const string StockExistsSql =
        "SELECT COUNT(*) FROM estoque " +
        "WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId AND STESTOQUE = 1";

    internal const string DefaultStockSql =
        "SELECT IDESTOQUE FROM estoque " +
        "WHERE IDEMPRESA = @companyId AND STESTOQUE = 1 ORDER BY DSESTOQUE LIMIT 1";

    internal const string ProductInfoSql =
        "SELECT COALESCE(NURELACAO, 0), COALESCE(STPRODUTO, 0) FROM produto " +
        "WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string DuplicateKeySql =
        "SELECT COUNT(*) FROM compra WHERE DSCHAVENFE = @invoiceKey " +
        "AND IDEMPRESA = @companyId AND STCOMPRA <> @cancelledStatus " +
        "AND (@purchaseId IS NULL OR IDCOMPRA <> @purchaseId)";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDCOMPRA AS UNSIGNED)), 0) FROM compra";

    internal const string SelectNextProductCodeSql =
        "SELECT COALESCE(MAX(CAST(CDPRODUTO AS UNSIGNED)), 0) FROM produto";

    internal const string SelectPurchaseExistsSql =
        "SELECT COUNT(*) FROM compra WHERE IDCOMPRA = @purchaseId AND IDEMPRESA = @companyId";

    internal const string SelectPurchaseForUpdateSql =
        "SELECT IDCOMPRA, CDCOMPRA, STCOMPRA, STIMPORTADA FROM compra " +
        "WHERE IDCOMPRA = @purchaseId AND IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string InsertSql =
        "INSERT INTO compra (IDCOMPRA, IDEMPRESA, IDFORN, IDTURNO, DTCOMPRA, DTCAD, CDCOMPRA, " +
        "STCOMPRA, DTNF, NUNF, DSSERIENF, DSCHAVENFE, TPCOMPROVANTE, NUCFOP, VLICMSRETIDO, " +
        "VLICMS, VLISENCAO, VLTOTPROD, VLFRETE, VLSEGURO, VLDESCONTO, VLOUTROS, VLIPI, VLTOTAL, " +
        "DSOBS, STIMPORTADA) " +
        "VALUES (@id, @companyId, @supplierId, @shiftId, @purchasedAt, NOW(), @code, @status, " +
        "@invoiceDate, @invoiceNumber, @invoiceSerie, @invoiceKey, @documentType, @cfop, " +
        "@icmsWithheld, @icms, @exemption, @totalProducts, @freight, @insurance, @discount, " +
        "@others, @ipi, @total, @observation, 0)";

    internal const string UpdateSql =
        "UPDATE compra SET IDFORN = @supplierId, IDTURNO = @shiftId, DTCOMPRA = @purchasedAt, " +
        "DTNF = @invoiceDate, NUNF = @invoiceNumber, DSSERIENF = @invoiceSerie, " +
        "DSCHAVENFE = @invoiceKey, TPCOMPROVANTE = @documentType, NUCFOP = @cfop, " +
        "VLICMSRETIDO = @icmsWithheld, VLICMS = @icms, VLISENCAO = @exemption, " +
        "VLTOTPROD = @totalProducts, VLFRETE = @freight, VLSEGURO = @insurance, " +
        "VLDESCONTO = @discount, VLOUTROS = @others, VLIPI = @ipi, VLTOTAL = @total, " +
        "DSOBS = @observation " +
        "WHERE IDCOMPRA = @purchaseId AND IDEMPRESA = @companyId";

    internal const string DeleteItemsSql = "DELETE FROM compra_item WHERE IDCOMPRA = @purchaseId";

    internal const string InsertItemSql =
        "INSERT INTO compra_item (IDITEM, IDCOMPRA, IDPRODUTO, IDESTOQUE, DSPRODUTO, SGUN, NUQTD, " +
        "NURELACAO, VLUNIT, VLTOTAL, NUCFOP, CDEAN, CDNCM, CDCEST, VLNOVOPRECOVENDA, VLOUTROS, " +
        "VLBSRET, PCICMSRET, PCREDUCAO, VLALIQPIS, VLALIQCOFINS, VLALIQICMS, VLALIQIPI, " +
        "VLBSCALCPIS, VLBSCALCCOFINS, VLBSCALCICMS, VLBSCALCIPI, VLICMS, VLPIS, VLCOFINS, VLIPI) " +
        "VALUES (@id, @purchaseId, @productId, @stockId, @description, @unit, @quantity, " +
        "@relation, @unitPrice, @total, @cfop, @ean, @ncm, @cest, @newSalePrice, 0, " +
        "0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)";

    internal const string CancelSql =
        "UPDATE compra SET STCOMPRA = @cancelledStatus " +
        "WHERE IDCOMPRA = @purchaseId AND IDEMPRESA = @companyId";

    internal const string SelectCancellationMovementsSql =
        "SELECT CI.IDITEM, CI.IDPRODUTO, CI.IDESTOQUE, CI.DSPRODUTO, HST.IDESTOQUEHST, " +
        "HST.QTDHST, HST.IDLANC " +
        "FROM compra_item AS CI " +
        "INNER JOIN estoquehst AS HST ON HST.IDITEM = CI.IDITEM AND HST.TPHST = @entryType " +
        "WHERE CI.IDCOMPRA = @purchaseId " +
        "ORDER BY CI.IDITEM, HST.IDESTOQUEHST";

    internal const string SelectItemsForRealizeSql =
        "SELECT CI.IDITEM, CI.IDPRODUTO, CI.IDESTOQUE, CI.DSPRODUTO, CI.NUQTD, CI.NURELACAO, " +
        "CI.VLUNIT, CI.CDEAN, CI.VLNOVOPRECOVENDA, P.NURELACAO, P.STPRODUTO, P.CTPRODUTO " +
        "FROM compra_item AS CI " +
        "LEFT JOIN produto AS P ON P.IDPRODUTO = CI.IDPRODUTO " +
        "WHERE CI.IDCOMPRA = @purchaseId " +
        "ORDER BY CI.IDITEM";

    internal const string SelectStockProductSql =
        "SELECT IDESTOQUE_PROD FROM estoque_prod " +
        "WHERE IDESTOQUE = @stockId AND IDPRODUTO = @productId LIMIT 1 FOR UPDATE";

    internal const string InsertStockProductSql =
        "INSERT INTO estoque_prod (IDESTOQUE_PROD, IDESTOQUE, IDPRODUTO, NUQTD) " +
        "VALUES (@id, @stockId, @productId, @quantity)";

    internal const string IncreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD + @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string DecreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD - @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string InsertStockHistorySql =
        "INSERT INTO estoquehst (IDESTOQUEHST, IDESTOQUE, IDPRODUTO, IDITEM, IDLANC, DTHRHST, " +
        "NMUSUARIO, TPHST, DSHST, QTDHST) " +
        "VALUES (@id, @stockId, @productId, @itemId, NULL, NOW(), @userName, @type, @description, " +
        "@quantity)";

    internal const string SelectProductCostSql =
        "SELECT (SELECT COALESCE(SUM(NUQTD), 0) FROM estoque_prod WHERE IDPRODUTO = @productId), " +
        "(SELECT COALESCE(VLCUSTOMEDIO, 0) FROM produto " +
        "WHERE IDPRODUTO = @productId LIMIT 1)";

    internal const string UpdateProductCostSql =
        "UPDATE produto SET VLCUSTOMEDIO = @averageCost, VLULTIMACOMPRA = @lastPurchaseValue " +
        "WHERE IDPRODUTO = @productId";

    internal const string SelectSalePriceSql =
        "SELECT COALESCE(NUPRECO, 0) FROM produto WHERE IDPRODUTO = @productId LIMIT 1";

    internal const string InsertPriceHistorySql =
        "INSERT INTO prod_preco (IDPROD_PRECO, IDPRODUTO, USUARIO, NUPRECO_NEW, NUPRECO_OLD, " +
        "DTPROD_PRECO) VALUES (@id, @productId, @userName, @newPrice, @oldPrice, NOW())";

    internal const string UpdateSalePriceSql =
        "UPDATE produto SET NUPRECO = @newPrice WHERE IDPRODUTO = @productId";

    internal const string BarcodeExistsSql =
        "SELECT COUNT(*) FROM prod_barra WHERE CDBARRA = @barcode";

    internal const string InsertBarcodeSql =
        "INSERT INTO prod_barra (IDPROD_BARRA, IDPRODUTO, CDBARRA) " +
        "VALUES (@id, @productId, @barcode)";

    internal const string RealizeSql =
        "UPDATE compra SET STCOMPRA = @realizedStatus " +
        "WHERE IDCOMPRA = @purchaseId AND IDEMPRESA = @companyId";

    internal const string SelectPendingItemsSql =
        "SELECT CI.IDITEM, CI.DSPRODUTO, CI.SGUN, CI.CDNCM, CI.CDCEST, CI.NURELACAO, " +
        "CI.VLNOVOPRECOVENDA " +
        "FROM compra_item AS CI " +
        "INNER JOIN compra AS C ON C.IDCOMPRA = CI.IDCOMPRA AND C.IDEMPRESA = @companyId " +
        "WHERE CI.IDCOMPRA = @purchaseId AND CI.IDPRODUTO IS NULL " +
        "ORDER BY CI.IDITEM";

    internal const string InsertPendingProductSql =
        "INSERT INTO produto (IDPRODUTO, IDEMPRESA, CDPRODUTO, NMPRODUTO, CTPRODUTO, TPPRODUTO, " +
        "UNCOMPRA, NURELACAO, CDNCM, CDCEST, STPRODUTO, STESTOQUE, NUPRECO) " +
        "VALUES (@id, @companyId, @code, @name, '1', 2, @purchaseUnit, @relation, @ncm, @cest, " +
        "@status, 1, @price)";

    internal const string LinkItemProductSql =
        "UPDATE compra_item SET IDPRODUTO = @productId " +
        "WHERE IDITEM = @itemId AND IDCOMPRA = @purchaseId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const string SelectCompanyDocumentSql =
        "SELECT COALESCE(NUCNPJ, '') FROM empresa " +
        "WHERE IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectSupplierByDocumentSql =
        "SELECT IDFORN, NMFANTASIA FROM fornecedor " +
        "WHERE NUCPFCNPJ IN (@formattedDocument, @rawDocument) " +
        "ORDER BY IDFORN LIMIT 1";

    internal const string SelectPurchaseByInvoiceKeySql =
        "SELECT IDCOMPRA, CDCOMPRA FROM compra " +
        "WHERE DSCHAVENFE = @invoiceKey AND IDEMPRESA = @companyId " +
        "AND STCOMPRA <> @cancelledStatus ORDER BY IDCOMPRA LIMIT 1";

    internal const string SelectProductByBarcodeSql =
        "SELECT B.IDPRODUTO FROM prod_barra AS B " +
        "INNER JOIN produto AS P ON P.IDPRODUTO = B.IDPRODUTO " +
        "WHERE B.CDBARRA = @barcode AND P.IDEMPRESA = @companyId " +
        "ORDER BY P.IDPRODUTO LIMIT 1";

    internal const string SelectProductBySupplierCodeSql =
        "SELECT CI.IDPRODUTO FROM compra_item AS CI " +
        "INNER JOIN compra AS C ON C.IDCOMPRA = CI.IDCOMPRA " +
        "WHERE CI.IDPRODUTO IS NOT NULL AND CI.CDPRODFORN = @supplierCode " +
        "AND C.IDFORN = @supplierId AND C.IDEMPRESA = @companyId " +
        "ORDER BY C.DTCOMPRA DESC, CI.IDITEM DESC LIMIT 1";

    internal const string SelectProductCardSql =
        "SELECT P.IDPRODUTO, P.CDPRODUTO, P.NMPRODUTO, COALESCE(P.NURELACAO, 1), " +
        "COALESCE(P.NUPRECO, 0) FROM produto AS P " +
        "WHERE P.IDPRODUTO = @productId AND P.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectNextSupplierCodeSql =
        "SELECT COALESCE(MAX(CAST(CDFORN AS UNSIGNED)), 0) FROM fornecedor";

    internal const string InsertSupplierAddressSql =
        "INSERT INTO endereco (IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, " +
        "IBGE, DSPTREF, DTHRATU) VALUES (@addressId, @street, @number, @complement, @district, " +
        "@zipCode, @city, @state, @country, NULL, NULL, NOW())";

    internal const string InsertImportSupplierSql =
        "INSERT INTO fornecedor (IDFORN, IDENDERECO, CDFORN, NMRZSOCIAL, NMFANTASIA, TPPESSOA, " +
        "NUCPFCNPJ, DSINSCR, TPFISCAL, STFORNEC) VALUES (@supplierId, @addressId, @code, " +
        "@corporateName, @tradeName, @type, @document, @stateRegistration, @taxType, @status)";

    internal const string InsertSupplierContactSql =
        "INSERT INTO contato (IDCONTATO, TPCONTATO, DESCR1, DESCR2, DTHRATU) " +
        "VALUES (@contactId, @type, @description1, NULL, NOW())";

    internal const string InsertSupplierContactLinkSql =
        "INSERT INTO forn_contato (IDCONTATO, IDFORN) VALUES (@contactId, @supplierId)";

    internal const string InsertImportedSql =
        "INSERT INTO compra (IDCOMPRA, IDEMPRESA, IDFORN, IDTURNO, DTCOMPRA, DTCAD, CDCOMPRA, " +
        "STCOMPRA, DTNF, NUNF, DSSERIENF, DSCHAVENFE, TPCOMPROVANTE, NUCFOP, VLICMSRETIDO, " +
        "VLICMS, VLISENCAO, VLTOTPROD, VLFRETE, VLSEGURO, VLDESCONTO, VLOUTROS, VLIPI, VLTOTAL, " +
        "DSOBS, STIMPORTADA, VLBSCALCICMS, VLBSCALCSUB, VLICMSSUB) " +
        "VALUES (@id, @companyId, @supplierId, NULL, @purchasedAt, NOW(), @code, @status, " +
        "@invoiceDate, @invoiceNumber, @invoiceSerie, @invoiceKey, @documentType, @cfop, " +
        "@icmsWithheld, @icms, @exemption, @totalProducts, @freight, @insurance, @discount, " +
        "@others, @ipi, @total, @observation, 1, @baseIcms, @baseIcmsSt, @icmsSt)";

    internal const string InsertImportedItemSql =
        "INSERT INTO compra_item (IDITEM, IDCOMPRA, IDPRODUTO, IDESTOQUE, DSPRODUTO, SGUN, NUQTD, " +
        "NURELACAO, VLUNIT, VLTOTAL, NUCFOP, CDEAN, CDNCM, CDCEST, VLNOVOPRECOVENDA, CDPRODFORN, " +
        "VLOUTROS, VLBSRET, PCICMSRET, PCREDUCAO, CDCSTPIS, CDCSTCOFINS, CDCSTICMS, CDCSTIPI, " +
        "VLALIQPIS, VLALIQCOFINS, VLALIQICMS, VLALIQIPI, VLBSCALCPIS, VLBSCALCCOFINS, " +
        "VLBSCALCICMS, VLBSCALCIPI, VLICMS, VLPIS, VLCOFINS, VLIPI) " +
        "VALUES (@id, @purchaseId, @productId, @stockId, @description, @unit, @quantity, " +
        "@relation, @unitPrice, @total, @cfop, @ean, @ncm, @cest, @newSalePrice, @supplierCode, " +
        "0, 0, 0, 0, @pisCst, @cofinsCst, @icmsCst, @ipiCst, @pisRate, @cofinsRate, @icmsRate, " +
        "@ipiRate, @pisBase, @cofinsBase, @icmsBase, @ipiBase, @icmsValue, @pisValue, " +
        "@cofinsValue, @ipiValue)";

    internal const string InsertFiscalSql =
        "INSERT INTO compra_fiscal (IDCOMPRAFISCAL, IDCOMPRA, STMANIFESTO, DSXML) " +
        "VALUES (@id, @purchaseId, @manifestStatus, @xml)";

    internal const string UpdateManifestSql =
        "UPDATE compra_fiscal SET STMANIFESTO = @status WHERE IDCOMPRA = @purchaseId";

    internal const int OpenStatus = 1;
    internal const int RealizedStatus = 2;
    internal const int CancelledStatus = 3;
    internal const int ActiveProductStatus = 1;
    internal const int PendingProductStatus = 2;
    internal const int StockEntryType = 1;
    internal const int StockExitType = 2;
    internal const int ManifestNone = 0;
    internal const int ManifestAccepted = 1;
    internal const int ManifestRejected = 2;
    internal const int DefaultCfop = 1102;
    internal const int ImportedDocumentType = 1;
    internal const int ImportedSupplierType = 1;
    internal const string ImportedSupplierPersonType = "J";
    internal const string ImportedSupplierPersonTypeIndividual = "F";
    internal const int ImportedSupplierStatus = 1;
    internal const int CommercialPhoneContactType = 2;
    internal const int EmailContactType = 6;
    internal const int MaximumShiftOptions = 100;
    internal const int MaximumProductOptions = 50;
    internal const int MaximumProductNameLength = 50;

    private readonly string _connectionString;

    public MySqlPurchaseRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<PurchasePage> GetPageAsync(
        long companyId,
        PurchaseQuery query,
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

        var items = new List<PurchaseListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new PurchaseListItem(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
                ReadDateTime(reader, 3),
                ReadDateTime(reader, 4),
                ReadNullableIdAsString(reader, 5),
                ReadString(reader, 6),
                ReadDateTime(reader, 7),
                ReadNullableNumberAsString(reader, 8),
                ReadString(reader, 9),
                ReadString(reader, 10),
                reader.IsDBNull(11) ? 0 : ReadInt32(reader, 11),
                ReadDouble(reader, 12),
                ReadDouble(reader, 13),
                !reader.IsDBNull(14) && ReadInt32(reader, 14) == 1,
                NullableToInt32(reader, 15),
                NullableToInt32(reader, 16)));
        }

        return new PurchasePage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<PurchaseDetail?> GetByIdAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        PurchaseDetail? detail;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectByIdSql;
            command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            detail = new PurchaseDetail(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
                ReadDateTime(reader, 3),
                ReadDateTime(reader, 4),
                ReadNullableIdAsString(reader, 5),
                ReadString(reader, 6),
                ReadNullableIdAsString(reader, 7),
                ReadDateTime(reader, 8),
                ReadNullableNumberAsString(reader, 9),
                reader.IsDBNull(10) ? 0 : ReadInt32(reader, 10),
                ReadDateTime(reader, 11),
                ReadString(reader, 12),
                ReadString(reader, 13),
                ReadString(reader, 14),
                reader.IsDBNull(15) ? 0 : ReadInt32(reader, 15),
                ReadDouble(reader, 16),
                ReadDouble(reader, 17),
                ReadDouble(reader, 18),
                ReadDouble(reader, 19),
                ReadDouble(reader, 20),
                ReadDouble(reader, 21),
                ReadDouble(reader, 22),
                ReadDouble(reader, 23),
                ReadDouble(reader, 24),
                ReadDouble(reader, 25),
                ReadString(reader, 26),
                !reader.IsDBNull(27) && ReadInt32(reader, 27) == 1,
                reader.IsDBNull(28) ? 0 : ReadInt32(reader, 28),
                NullableToInt32(reader, 29) > 0,
                []);
        }

        var items = await ReadItemsAsync(connection, null, companyId, purchaseId, cancellationToken);
        return detail with { Items = items };
    }

    public async Task<PurchaseItemDetail[]?> GetItemsAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await PurchaseExistsAsync(connection, companyId, purchaseId, cancellationToken))
        {
            return null;
        }

        return await ReadItemsAsync(connection, null, companyId, purchaseId, cancellationToken);
    }

    public async Task<PurchaseFiscalInfo?> GetFiscalAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectFiscalSql;
        command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PurchaseFiscalInfo(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
            NullableToInt32(reader, 2) > 0,
            ReadString(reader, 3),
            ReadString(reader, 4),
            ReadString(reader, 5),
            ReadDateTime(reader, 6));
    }

    public async Task<PurchaseLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var suppliers = new List<PurchaseSupplierOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectLookupSuppliersSql;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                suppliers.Add(new PurchaseSupplierOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty));
            }
        }

        var shifts = new List<PurchaseShiftOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectLookupShiftsSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@limit", MySqlDbType.Int32).Value = MaximumShiftOptions;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var date = ReadDateTime(reader, 1);
                var number = ReadNullableNumberAsString(reader, 2);
                shifts.Add(new PurchaseShiftOption(
                    ReadInt64AsString(reader, 0),
                    date,
                    number,
                    BuildShiftLabel(date, number)));
            }
        }

        var stocks = new List<PurchaseStockOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectLookupStocksSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                stocks.Add(new PurchaseStockOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty));
            }
        }

        var units = new List<PurchaseUnitOption>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectLookupUnitsSql;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                units.Add(new PurchaseUnitOption(
                    ReadString(reader, 0) ?? string.Empty,
                    ReadString(reader, 1)));
            }
        }

        return new PurchaseLookups([.. suppliers], [.. shifts], [.. stocks], [.. units]);
    }

    public async Task<PurchaseProductOption[]> SearchProductsAsync(
        long companyId,
        string? search,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(search);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectProductsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value = MaximumProductOptions;
        var products = new List<PurchaseProductOption>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            products.Add(new PurchaseProductOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadDouble(reader, 3),
                ReadDouble(reader, 4)));
        }

        return [.. products];
    }

    public async Task<PurchaseWriteResult> CreateAsync(
        long companyId,
        PurchaseWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var (error, items) = await ValidateAndNormalizeAsync(
            connection,
            transaction,
            companyId,
            input,
            null,
            cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var purchaseId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = await NextCodeAsync(
            connection,
            transaction,
            SelectNextCodeSql,
            cancellationToken);
        var totalProducts = items.Sum(item => item.Total);
        var total = ComputeTotal(input, totalProducts);

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            AddHeaderParameters(insertCommand, companyId, input, totalProducts, total);
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = purchaseId;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = OpenStatus;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertItemsAsync(connection, transaction, purchaseId, items, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PurchaseWriteResult> UpdateAsync(
        long companyId,
        long purchaseId,
        PurchaseWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadPurchaseForUpdateAsync(
            connection,
            transaction,
            companyId,
            purchaseId,
            cancellationToken);
        if (current is null)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotFound);
        }

        if (current.Status != OpenStatus)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotOpen);
        }

        if (current.Imported)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.Imported);
        }

        var (error, items) = await ValidateAndNormalizeAsync(
            connection,
            transaction,
            companyId,
            input,
            purchaseId,
            cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var totalProducts = items.Sum(item => item.Total);
        var total = ComputeTotal(input, totalProducts);

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            AddHeaderParameters(updateCommand, companyId, input, totalProducts, total);
            updateCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteItemsSql;
            deleteCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await InsertItemsAsync(connection, transaction, purchaseId, items, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PurchaseWriteResult> CancelAsync(
        long companyId,
        string userName,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadPurchaseForUpdateAsync(
            connection,
            transaction,
            companyId,
            purchaseId,
            cancellationToken);
        if (current is null)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotFound);
        }

        if (current.Status == CancelledStatus)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotCancellable);
        }

        if (current.Status == RealizedStatus)
        {
            var movements = new List<CancelMovement>();
            await using (var movementCommand = connection.CreateCommand())
            {
                movementCommand.Transaction = transaction;
                movementCommand.CommandText = SelectCancellationMovementsSql;
                movementCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
                movementCommand.Parameters.Add("@entryType", MySqlDbType.Int32).Value =
                    StockEntryType;
                await using var reader = await movementCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    movements.Add(new CancelMovement(
                        Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                        reader.IsDBNull(2)
                            ? null
                            : Convert.ToInt64(reader.GetValue(2), CultureInfo.InvariantCulture),
                        reader.IsDBNull(1)
                            ? null
                            : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                        ReadDouble(reader, 5),
                        !reader.IsDBNull(6)));
                }
            }

            if (movements.Any(movement => movement.Accounting))
            {
                return new PurchaseWriteResult(PurchaseWriteOutcome.AccountingLinked);
            }

            foreach (var movement in movements)
            {
                if (movement.StockId is null
                    || movement.StockId <= 0
                    || movement.ProductId is null
                    || movement.ProductId <= 0)
                {
                    continue;
                }

                var stockProductId = await ReadStockProductIdAsync(
                    connection,
                    transaction,
                    movement.StockId.Value,
                    movement.ProductId.Value,
                    cancellationToken);
                if (stockProductId is null)
                {
                    var stockProductEntryId = await NextUuidAsync(
                        connection,
                        transaction,
                        cancellationToken);
                    await using var insertStockCommand = connection.CreateCommand();
                    insertStockCommand.Transaction = transaction;
                    insertStockCommand.CommandText = InsertStockProductSql;
                    insertStockCommand.Parameters.Add("@id", MySqlDbType.Int64).Value =
                        stockProductEntryId;
                    insertStockCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value =
                        movement.StockId.Value;
                    insertStockCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                        movement.ProductId.Value;
                    insertStockCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                        -movement.Quantity;
                    await insertStockCommand.ExecuteNonQueryAsync(cancellationToken);
                }
                else
                {
                    await using var decreaseStockCommand = connection.CreateCommand();
                    decreaseStockCommand.Transaction = transaction;
                    decreaseStockCommand.CommandText = DecreaseStockProductSql;
                    decreaseStockCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value =
                        stockProductId.Value;
                    decreaseStockCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                        movement.Quantity;
                    await decreaseStockCommand.ExecuteNonQueryAsync(cancellationToken);
                }

                var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
                await using var historyCommand = connection.CreateCommand();
                historyCommand.Transaction = transaction;
                historyCommand.CommandText = InsertStockHistorySql;
                historyCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = historyId;
                historyCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value =
                    movement.StockId.Value;
                historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                    movement.ProductId.Value;
                historyCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value =
                    movement.ItemId;
                historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = userName;
                historyCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = StockExitType;
                historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                    "Retirada do estoque devido ao cancelamento da compra Nº " + current.Code;
                historyCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                    movement.Quantity;
                await historyCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await using (var cancelCommand = connection.CreateCommand())
        {
            cancelCommand.Transaction = transaction;
            cancelCommand.CommandText = CancelSql;
            cancelCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            cancelCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            cancelCommand.Parameters.Add("@cancelledStatus", MySqlDbType.Int32).Value =
                CancelledStatus;
            await cancelCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PurchaseWriteResult> RealizeAsync(
        long companyId,
        string userName,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadPurchaseForUpdateAsync(
            connection,
            transaction,
            companyId,
            purchaseId,
            cancellationToken);
        if (current is null)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotFound);
        }

        if (current.Status != OpenStatus)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotOpen);
        }

        var items = new List<RealizeItem>();
        await using (var itemCommand = connection.CreateCommand())
        {
            itemCommand.Transaction = transaction;
            itemCommand.CommandText = SelectItemsForRealizeSql;
            itemCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            await using var reader = await itemCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new RealizeItem(
                    Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                    reader.IsDBNull(1)
                        ? null
                        : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                    reader.IsDBNull(2)
                        ? null
                        : Convert.ToInt64(reader.GetValue(2), CultureInfo.InvariantCulture),
                    ReadDouble(reader, 4),
                    ReadDouble(reader, 5),
                    ReadDouble(reader, 6),
                    ReadString(reader, 7),
                    ReadDouble(reader, 8),
                    ReadDouble(reader, 9),
                    reader.IsDBNull(10) ? 0 : ReadInt32(reader, 10),
                    ReadString(reader, 11)));
            }
        }

        if (items.Count == 0)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.WithoutItems);
        }

        if (items.Any(item => item.StockId is null || item.StockId <= 0))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidStock, Field: "items");
        }

        if (items.Any(item => item.ProductId is null || item.ProductId <= 0))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.ItemWithoutProduct, Field: "items");
        }

        if (items.Any(item => item.ProductStatus != ActiveProductStatus))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.ProductNotActive, Field: "items");
        }

        if (items.Any(item => item.ProductClassification is "2" or "3"))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidProduct, Field: "items");
        }

        var entryDescription = "Entrada por efetivação da compra Nº " + current.Code;
        foreach (var item in items)
        {
            var productId = item.ProductId!.Value;
            var stockId = item.StockId!.Value;
            var relation = item.ItemRelation > 0
                ? item.ItemRelation
                : item.ProductRelation > 0 ? item.ProductRelation : 1;
            var quantity = Math.Round(item.Quantity * relation, 3);
            var unitValue = item.UnitPrice / relation;

            await UpdateAverageCostAsync(
                connection,
                transaction,
                productId,
                quantity,
                unitValue,
                cancellationToken);

            if (item.NewSalePrice > 0)
            {
                await UpdateSalePriceAsync(
                    connection,
                    transaction,
                    productId,
                    item.NewSalePrice,
                    userName,
                    cancellationToken);
            }

            var stockProductId = await ReadStockProductIdAsync(
                connection,
                transaction,
                stockId,
                productId,
                cancellationToken);
            if (stockProductId is null)
            {
                var stockProductEntryId = await NextUuidAsync(
                    connection,
                    transaction,
                    cancellationToken);
                await using var insertStockCommand = connection.CreateCommand();
                insertStockCommand.Transaction = transaction;
                insertStockCommand.CommandText = InsertStockProductSql;
                insertStockCommand.Parameters.Add("@id", MySqlDbType.Int64).Value =
                    stockProductEntryId;
                insertStockCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
                insertStockCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
                insertStockCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
                await insertStockCommand.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                await using var increaseStockCommand = connection.CreateCommand();
                increaseStockCommand.Transaction = transaction;
                increaseStockCommand.CommandText = IncreaseStockProductSql;
                increaseStockCommand.Parameters.Add("@stockProductId", MySqlDbType.Int64).Value =
                    stockProductId.Value;
                increaseStockCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                    quantity;
                await increaseStockCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using (var historyCommand = connection.CreateCommand())
            {
                historyCommand.Transaction = transaction;
                historyCommand.CommandText = InsertStockHistorySql;
                historyCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = historyId;
                historyCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
                historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
                historyCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value = item.ItemId;
                historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = userName;
                historyCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = StockEntryType;
                historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                    entryDescription;
                historyCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
                await historyCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            var barcode = item.Ean?.Trim();
            if (!string.IsNullOrEmpty(barcode) && barcode.Any(char.IsDigit))
            {
                await using var existsCommand = connection.CreateCommand();
                existsCommand.Transaction = transaction;
                existsCommand.CommandText = BarcodeExistsSql;
                existsCommand.Parameters.Add("@barcode", MySqlDbType.VarChar).Value = barcode;
                var count = Convert.ToInt64(
                    await existsCommand.ExecuteScalarAsync(cancellationToken),
                    CultureInfo.InvariantCulture);
                if (count == 0)
                {
                    var barcodeId = await NextUuidAsync(connection, transaction, cancellationToken);
                    await using var insertBarcodeCommand = connection.CreateCommand();
                    insertBarcodeCommand.Transaction = transaction;
                    insertBarcodeCommand.CommandText = InsertBarcodeSql;
                    insertBarcodeCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = barcodeId;
                    insertBarcodeCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                        productId;
                    insertBarcodeCommand.Parameters.Add("@barcode", MySqlDbType.VarChar).Value =
                        barcode;
                    await insertBarcodeCommand.ExecuteNonQueryAsync(cancellationToken);
                }
            }
        }

        await using (var realizeCommand = connection.CreateCommand())
        {
            realizeCommand.Transaction = transaction;
            realizeCommand.CommandText = RealizeSql;
            realizeCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            realizeCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            realizeCommand.Parameters.Add("@realizedStatus", MySqlDbType.Int32).Value =
                RealizedStatus;
            await realizeCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PurchaseWriteResult> RegisterPendingProductsAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadPurchaseForUpdateAsync(
            connection,
            transaction,
            companyId,
            purchaseId,
            cancellationToken);
        if (current is null)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotFound);
        }

        if (current.Status != OpenStatus)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotOpen);
        }

        var pending = new List<(long ItemId, string? Description, string? Unit, string? Ncm,
            string? Cest, double Relation, double Price)>();
        await using (var itemCommand = connection.CreateCommand())
        {
            itemCommand.Transaction = transaction;
            itemCommand.CommandText = SelectPendingItemsSql;
            itemCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            itemCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await itemCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                pending.Add((
                    Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                    ReadString(reader, 1),
                    ReadString(reader, 2),
                    ReadString(reader, 3),
                    ReadString(reader, 4),
                    ReadDouble(reader, 5),
                    ReadDouble(reader, 6)));
            }
        }

        if (pending.Count == 0)
        {
            return new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                purchaseId.ToString(CultureInfo.InvariantCulture),
                LinkedItems: 0);
        }

        var nextCode = await NextCodeValueAsync(
            connection,
            transaction,
            SelectNextProductCodeSql,
            cancellationToken);
        var linked = 0;
        foreach (var item in pending)
        {
            var name = NormalizePendingProductName(item.Description);
            var productId = await NextUuidAsync(connection, transaction, cancellationToken);
            nextCode++;
            await using (var insertCommand = connection.CreateCommand())
            {
                insertCommand.Transaction = transaction;
                insertCommand.CommandText = InsertPendingProductSql;
                insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = productId;
                insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
                insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value =
                    FormatCode(nextCode);
                insertCommand.Parameters.Add("@name", MySqlDbType.VarChar).Value = name;
                insertCommand.Parameters.Add("@purchaseUnit", MySqlDbType.VarChar).Value =
                    string.IsNullOrWhiteSpace(item.Unit) ? DBNull.Value : item.Unit.Trim();
                insertCommand.Parameters.Add("@relation", MySqlDbType.Double).Value =
                    item.Relation > 0 ? Math.Round(item.Relation, 3) : DBNull.Value;
                insertCommand.Parameters.Add("@ncm", MySqlDbType.VarChar).Value =
                    string.IsNullOrWhiteSpace(item.Ncm) ? DBNull.Value : item.Ncm.Trim();
                insertCommand.Parameters.Add("@cest", MySqlDbType.VarChar).Value =
                    string.IsNullOrWhiteSpace(item.Cest) ? DBNull.Value : item.Cest.Trim();
                insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                    PendingProductStatus;
                insertCommand.Parameters.Add("@price", MySqlDbType.Double).Value =
                    item.Price > 0 ? Math.Round(item.Price, 3) : DBNull.Value;
                await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var linkCommand = connection.CreateCommand())
            {
                linkCommand.Transaction = transaction;
                linkCommand.CommandText = LinkItemProductSql;
                linkCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
                linkCommand.Parameters.Add("@itemId", MySqlDbType.Int64).Value = item.ItemId;
                linkCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
                await linkCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            linked++;
        }

        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture),
            LinkedItems: linked);
    }

    public async Task<NFeImportPreview> PreviewNFeAsync(
        long companyId,
        NFeXmlDocument document,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var companyDocument = await ReadCompanyDocumentAsync(connection, null, companyId, cancellationToken);
        var supplier = await FindImportedSupplierAsync(
            connection,
            null,
            document.Supplier.Document,
            cancellationToken);
        var duplicate = await FindPurchaseByInvoiceKeyAsync(
            connection,
            null,
            companyId,
            document.AccessKey,
            cancellationToken);

        var items = new List<NFeImportPreviewItem>(document.Items.Count);
        var matched = 0;
        foreach (var item in document.Items)
        {
            var product = await MatchImportedProductAsync(
                connection,
                null,
                companyId,
                supplier?.Id,
                item,
                cancellationToken);
            if (product is not null)
            {
                matched++;
            }

            var relation = product is not null && product.Relation > 0 ? product.Relation : 1;
            items.Add(new NFeImportPreviewItem(
                item.Number,
                item.SupplierCode,
                item.Description,
                item.Unit,
                item.Ean,
                item.Quantity,
                item.UnitPrice,
                item.Total,
                product?.Id.ToString(CultureInfo.InvariantCulture),
                product?.Code,
                product?.Name,
                product?.MatchedBy,
                relation,
                Math.Round(item.UnitPrice / relation, 3)));
        }

        return new NFeImportPreview(
            document.AccessKey,
            document.Number,
            document.Series,
            document.Model,
            document.IssuedAt,
            document.Supplier.Document,
            document.Supplier.Name,
            document.Supplier.TradeName,
            supplier is null
                ? null
                : new NFeImportPreviewSupplier(
                    supplier.Id.ToString(CultureInfo.InvariantCulture),
                    supplier.Name,
                    document.Supplier.Document),
            document.RecipientDocument,
            document.RecipientName,
            CompanyDocumentMatches(companyDocument, document.RecipientDocument),
            duplicate?.Id.ToString(CultureInfo.InvariantCulture),
            duplicate?.Code,
            document.Products,
            document.Total,
            items.Count,
            matched,
            items.Count - matched,
            [.. items]);
    }

    public async Task<PurchaseWriteResult> ImportNFeAsync(
        long companyId,
        string userName,
        NFeXmlDocument document,
        string xml,
        NFeImportOptions options,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (await FindPurchaseByInvoiceKeyAsync(
                connection,
                transaction,
                companyId,
                document.AccessKey,
                cancellationToken) is not null)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvoiceKeyInUse);
        }

        var companyDocument = await ReadCompanyDocumentAsync(connection, transaction, companyId, cancellationToken);
        if (!CompanyDocumentMatches(companyDocument, document.RecipientDocument)
            && !options.AcceptForeignCompany)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.ForeignCompanyNotAccepted);
        }

        if (document.Items.Any(item => item.Quantity <= 0 || item.UnitPrice <= 0 || item.Cfop <= 0))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidItem, Field: "items");
        }

        var supplier = await FindImportedSupplierAsync(
            connection,
            transaction,
            document.Supplier.Document,
            cancellationToken);
        long supplierId;
        if (supplier is null)
        {
            if (!options.CreateSupplier)
            {
                return new PurchaseWriteResult(PurchaseWriteOutcome.SupplierNotFound);
            }

            supplierId = await CreateImportedSupplierAsync(
                connection,
                transaction,
                document.Supplier,
                cancellationToken);
        }
        else
        {
            supplierId = supplier.Id;
        }

        var defaultStockId = await ReadDefaultStockIdAsync(
            connection,
            transaction,
            companyId,
            cancellationToken);

        var purchaseId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = await NextCodeAsync(connection, transaction, SelectNextCodeSql, cancellationToken);
        var purchasedAt = DateTime.Today;
        var invoiceDate = document.IssuedAt ?? purchasedAt;

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertImportedSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = purchaseId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            insertCommand.Parameters.Add("@purchasedAt", MySqlDbType.Date).Value = purchasedAt;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = OpenStatus;
            insertCommand.Parameters.Add("@invoiceDate", MySqlDbType.Date).Value = invoiceDate;
            insertCommand.Parameters.Add("@invoiceNumber", MySqlDbType.VarChar).Value =
                NullableText(document.Number);
            insertCommand.Parameters.Add("@invoiceSerie", MySqlDbType.VarChar).Value =
                NullableText(document.Series);
            insertCommand.Parameters.Add("@invoiceKey", MySqlDbType.VarChar).Value = document.AccessKey;
            insertCommand.Parameters.Add("@documentType", MySqlDbType.Int32).Value = ImportedDocumentType;
            insertCommand.Parameters.Add("@cfop", MySqlDbType.Int32).Value = DefaultCfop;
            insertCommand.Parameters.Add("@icmsWithheld", MySqlDbType.Double).Value = document.IcmsExemption;
            insertCommand.Parameters.Add("@icms", MySqlDbType.Double).Value = document.Icms;
            insertCommand.Parameters.Add("@exemption", MySqlDbType.Double).Value = 0d;
            insertCommand.Parameters.Add("@totalProducts", MySqlDbType.Double).Value = document.Products;
            insertCommand.Parameters.Add("@freight", MySqlDbType.Double).Value = document.Freight;
            insertCommand.Parameters.Add("@insurance", MySqlDbType.Double).Value = document.Insurance;
            insertCommand.Parameters.Add("@discount", MySqlDbType.Double).Value = document.Discount;
            insertCommand.Parameters.Add("@others", MySqlDbType.Double).Value = document.Others;
            insertCommand.Parameters.Add("@ipi", MySqlDbType.Double).Value = document.Ipi;
            insertCommand.Parameters.Add("@total", MySqlDbType.Double).Value = document.Total;
            insertCommand.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                NullableText(document.Observation);
            insertCommand.Parameters.Add("@baseIcms", MySqlDbType.Double).Value = document.BaseIcms;
            insertCommand.Parameters.Add("@baseIcmsSt", MySqlDbType.Double).Value = document.BaseIcmsSt;
            insertCommand.Parameters.Add("@icmsSt", MySqlDbType.Double).Value = document.IcmsSt;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var item in document.Items)
        {
            var product = await MatchImportedProductAsync(
                connection,
                transaction,
                companyId,
                supplierId,
                item,
                cancellationToken);
            var relation = product is not null && product.Relation > 0 ? product.Relation : 1;
            var newSalePrice = product is not null && product.SalePrice > 0
                ? Math.Round(product.SalePrice, 3)
                : 0;

            var itemId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var itemCommand = connection.CreateCommand();
            itemCommand.Transaction = transaction;
            itemCommand.CommandText = InsertImportedItemSql;
            itemCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = itemId;
            itemCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            itemCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                product is null ? DBNull.Value : product.Id;
            itemCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value =
                defaultStockId is null ? DBNull.Value : defaultStockId.Value;
            itemCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = item.Description;
            itemCommand.Parameters.Add("@unit", MySqlDbType.VarChar).Value = item.Unit;
            itemCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = item.Quantity;
            itemCommand.Parameters.Add("@relation", MySqlDbType.Double).Value = relation;
            itemCommand.Parameters.Add("@unitPrice", MySqlDbType.Double).Value = item.UnitPrice;
            itemCommand.Parameters.Add("@total", MySqlDbType.Double).Value = item.Total;
            itemCommand.Parameters.Add("@cfop", MySqlDbType.Int32).Value = item.Cfop;
            itemCommand.Parameters.Add("@ean", MySqlDbType.VarChar).Value = NullableText(item.Ean);
            itemCommand.Parameters.Add("@ncm", MySqlDbType.VarChar).Value = NullableText(item.Ncm);
            itemCommand.Parameters.Add("@cest", MySqlDbType.VarChar).Value = NullableText(item.Cest);
            itemCommand.Parameters.Add("@newSalePrice", MySqlDbType.Double).Value = newSalePrice;
            itemCommand.Parameters.Add("@supplierCode", MySqlDbType.VarChar).Value =
                NullableText(item.SupplierCode);
            itemCommand.Parameters.Add("@pisCst", MySqlDbType.VarChar).Value =
                NullableText(item.PisCst);
            itemCommand.Parameters.Add("@cofinsCst", MySqlDbType.VarChar).Value =
                NullableText(item.CofinsCst);
            itemCommand.Parameters.Add("@icmsCst", MySqlDbType.VarChar).Value =
                NullableText(item.IcmsCst);
            itemCommand.Parameters.Add("@ipiCst", MySqlDbType.VarChar).Value =
                NullableText(item.IpiCst);
            itemCommand.Parameters.Add("@pisRate", MySqlDbType.Double).Value = item.PisRate;
            itemCommand.Parameters.Add("@cofinsRate", MySqlDbType.Double).Value = item.CofinsRate;
            itemCommand.Parameters.Add("@icmsRate", MySqlDbType.Double).Value = item.IcmsRate;
            itemCommand.Parameters.Add("@ipiRate", MySqlDbType.Double).Value = item.IpiRate;
            itemCommand.Parameters.Add("@pisBase", MySqlDbType.Double).Value = item.PisBase;
            itemCommand.Parameters.Add("@cofinsBase", MySqlDbType.Double).Value = item.CofinsBase;
            itemCommand.Parameters.Add("@icmsBase", MySqlDbType.Double).Value = item.IcmsBase;
            itemCommand.Parameters.Add("@ipiBase", MySqlDbType.Double).Value = item.IpiBase;
            itemCommand.Parameters.Add("@icmsValue", MySqlDbType.Double).Value = item.IcmsValue;
            itemCommand.Parameters.Add("@pisValue", MySqlDbType.Double).Value = item.PisValue;
            itemCommand.Parameters.Add("@cofinsValue", MySqlDbType.Double).Value = item.CofinsValue;
            itemCommand.Parameters.Add("@ipiValue", MySqlDbType.Double).Value = item.IpiValue;
            await itemCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var fiscalId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var fiscalCommand = connection.CreateCommand())
        {
            fiscalCommand.Transaction = transaction;
            fiscalCommand.CommandText = InsertFiscalSql;
            fiscalCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = fiscalId;
            fiscalCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            fiscalCommand.Parameters.Add("@manifestStatus", MySqlDbType.Int32).Value = ManifestNone;
            fiscalCommand.Parameters.Add("@xml", MySqlDbType.LongText).Value = xml;
            await fiscalCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PurchaseWriteResult> ManifestAsync(
        long companyId,
        long purchaseId,
        int manifestStatus,
        CancellationToken cancellationToken)
    {
        if (manifestStatus is not (ManifestAccepted or ManifestRejected))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidManifest, Field: "status");
        }

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadPurchaseForUpdateAsync(
            connection,
            transaction,
            companyId,
            purchaseId,
            cancellationToken);
        if (current is null)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotFound);
        }

        if (current.Status == CancelledStatus)
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.NotManifestable);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateManifestSql;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value = manifestStatus;
            command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            var affected = await command.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return new PurchaseWriteResult(PurchaseWriteOutcome.WithoutFiscal);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new PurchaseWriteResult(
            PurchaseWriteOutcome.Success,
            purchaseId.ToString(CultureInfo.InvariantCulture));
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

    internal static string NormalizePendingProductName(string? description)
    {
        var name = (description ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            name = "Produto sem descrição";
        }

        return name.Length > MaximumProductNameLength
            ? name[..MaximumProductNameLength]
            : name;
    }

    internal static string BuildShiftLabel(DateTime? date, string? number)
    {
        var datePart = date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "-";
        return $"{datePart} - Nº {number ?? "-"}";
    }

    internal static double ComputeTotal(PurchaseWriteInput input, double totalProducts) =>
        totalProducts + input.Icms + input.Ipi + input.Freight + input.Insurance + input.Others
        - (input.Exemption + input.Discount + input.IcmsWithheld);

    internal static double ComputeAverageCost(
        double stockQuantity,
        double currentCost,
        double entryQuantity,
        double unitValue)
    {
        var quantity = stockQuantity < 0 ? 0 : stockQuantity;
        var denominator = entryQuantity + quantity;
        if (denominator <= 0)
        {
            return Math.Round(unitValue, 3);
        }

        return Math.Round(((quantity * currentCost) + (entryQuantity * unitValue)) / denominator, 3);
    }

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        PurchaseQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static void AddHeaderParameters(
        MySqlCommand command,
        long companyId,
        PurchaseWriteInput input,
        double totalProducts,
        double total)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = input.SupplierId;
        command.Parameters.Add("@shiftId", MySqlDbType.Int64).Value =
            input.ShiftId is null ? DBNull.Value : input.ShiftId.Value;
        command.Parameters.Add("@purchasedAt", MySqlDbType.Date).Value =
            input.PurchasedAt.Date;
        command.Parameters.Add("@invoiceDate", MySqlDbType.Date).Value =
            input.InvoiceDate is null ? DBNull.Value : input.InvoiceDate.Value.Date;
        command.Parameters.Add("@invoiceNumber", MySqlDbType.VarChar).Value =
            input.InvoiceNumber is null ? DBNull.Value : input.InvoiceNumber;
        command.Parameters.Add("@invoiceSerie", MySqlDbType.VarChar).Value =
            input.InvoiceSerie is null ? DBNull.Value : input.InvoiceSerie;
        command.Parameters.Add("@invoiceKey", MySqlDbType.VarChar).Value =
            input.InvoiceKey is null ? DBNull.Value : input.InvoiceKey;
        command.Parameters.Add("@documentType", MySqlDbType.Int32).Value = input.DocumentType;
        command.Parameters.Add("@cfop", MySqlDbType.Int32).Value = input.Cfop;
        command.Parameters.Add("@icmsWithheld", MySqlDbType.Double).Value = input.IcmsWithheld;
        command.Parameters.Add("@icms", MySqlDbType.Double).Value = input.Icms;
        command.Parameters.Add("@exemption", MySqlDbType.Double).Value = input.Exemption;
        command.Parameters.Add("@totalProducts", MySqlDbType.Double).Value = totalProducts;
        command.Parameters.Add("@freight", MySqlDbType.Double).Value = input.Freight;
        command.Parameters.Add("@insurance", MySqlDbType.Double).Value = input.Insurance;
        command.Parameters.Add("@discount", MySqlDbType.Double).Value = input.Discount;
        command.Parameters.Add("@others", MySqlDbType.Double).Value = input.Others;
        command.Parameters.Add("@ipi", MySqlDbType.Double).Value = input.Ipi;
        command.Parameters.Add("@total", MySqlDbType.Double).Value = total;
        command.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
            input.Observation is null ? DBNull.Value : input.Observation;
    }

    private async Task<PurchaseItemDetail[]> ReadItemsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectItemsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
        var items = new List<PurchaseItemDetail>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var itemRelation = ReadDouble(reader, 7);
            var productRelation = ReadDouble(reader, 19);
            var relation = itemRelation > 0
                ? itemRelation
                : productRelation > 0 ? productRelation : 0;
            var unitPrice = ReadDouble(reader, 8);
            items.Add(new PurchaseItemDetail(
                ReadInt64AsString(reader, 0),
                ReadNullableIdAsString(reader, 1),
                ReadString(reader, 2),
                ReadString(reader, 3),
                ReadString(reader, 4) ?? string.Empty,
                ReadString(reader, 5) ?? string.Empty,
                ReadDouble(reader, 6),
                relation,
                unitPrice,
                ReadDouble(reader, 9),
                relation > 0 ? unitPrice / relation : unitPrice,
                ReadNullableIdAsString(reader, 10),
                ReadString(reader, 11),
                reader.IsDBNull(12) ? 0 : ReadInt32(reader, 12),
                ReadString(reader, 13),
                ReadString(reader, 14),
                ReadString(reader, 15),
                ReadDateTime(reader, 16),
                ReadDouble(reader, 17),
                NullableToInt32(reader, 18)));
        }

        return [.. items];
    }

    private static async Task<bool> PurchaseExistsAsync(
        MySqlConnection connection,
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPurchaseExistsSql;
        command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private sealed record PurchaseHead(string Code, int Status, bool Imported);

    private sealed record CancelMovement(
        long ItemId,
        long? StockId,
        long? ProductId,
        double Quantity,
        bool Accounting);

    private async Task<PurchaseHead?> ReadPurchaseForUpdateAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectPurchaseForUpdateSql;
        command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PurchaseHead(
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? 0 : ReadInt32(reader, 2),
            !reader.IsDBNull(3) && ReadInt32(reader, 3) == 1);
    }

    private sealed record NormalizedItem(
        long? ProductId,
        long? StockId,
        string Description,
        string Unit,
        double Quantity,
        double Relation,
        double UnitPrice,
        double Total,
        int Cfop,
        string? Ean,
        string? Ncm,
        string? Cest,
        double NewSalePrice);

    private sealed record RealizeItem(
        long ItemId,
        long? ProductId,
        long? StockId,
        double Quantity,
        double ItemRelation,
        double UnitPrice,
        string? Ean,
        double NewSalePrice,
        double ProductRelation,
        int ProductStatus,
        string? ProductClassification);

    private async Task<(PurchaseWriteResult? Error, List<NormalizedItem> Items)>
        ValidateAndNormalizeAsync(
            MySqlConnection connection,
            MySqlTransaction transaction,
            long companyId,
            PurchaseWriteInput input,
            long? currentPurchaseId,
            CancellationToken cancellationToken)
    {
        await using (var supplierCommand = connection.CreateCommand())
        {
            supplierCommand.Transaction = transaction;
            supplierCommand.CommandText = SupplierExistsSql;
            supplierCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value =
                input.SupplierId;
            var count = Convert.ToInt64(
                await supplierCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (count == 0)
            {
                return (new PurchaseWriteResult(
                    PurchaseWriteOutcome.InvalidSupplier,
                    Field: "supplierId"), []);
            }
        }

        if (input.ShiftId is not null)
        {
            await using var shiftCommand = connection.CreateCommand();
            shiftCommand.Transaction = transaction;
            shiftCommand.CommandText = ShiftExistsSql;
            shiftCommand.Parameters.Add("@shiftId", MySqlDbType.Int64).Value =
                input.ShiftId.Value;
            shiftCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var count = Convert.ToInt64(
                await shiftCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (count == 0)
            {
                return (new PurchaseWriteResult(
                    PurchaseWriteOutcome.InvalidShift,
                    Field: "shiftId"), []);
            }
        }

        if (input.InvoiceKey is not null)
        {
            await using var keyCommand = connection.CreateCommand();
            keyCommand.Transaction = transaction;
            keyCommand.CommandText = DuplicateKeySql;
            keyCommand.Parameters.Add("@invoiceKey", MySqlDbType.VarChar).Value =
                input.InvoiceKey;
            keyCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            keyCommand.Parameters.Add("@cancelledStatus", MySqlDbType.Int32).Value =
                CancelledStatus;
            keyCommand.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value =
                currentPurchaseId is null ? DBNull.Value : currentPurchaseId.Value;
            var count = Convert.ToInt64(
                await keyCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (count > 0)
            {
                return (new PurchaseWriteResult(
                    PurchaseWriteOutcome.DuplicateKey,
                    Field: "invoiceKey"), []);
            }
        }

        long? defaultStockId = null;
        var defaultStockLoaded = false;
        var normalized = new List<NormalizedItem>(input.Items.Count);
        foreach (var item in input.Items)
        {
            double? productRelation = null;
            if (item.ProductId is not null)
            {
                await using var productCommand = connection.CreateCommand();
                productCommand.Transaction = transaction;
                productCommand.CommandText = ProductInfoSql;
                productCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                    item.ProductId.Value;
                productCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
                await using var reader = await productCommand.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    return (new PurchaseWriteResult(
                        PurchaseWriteOutcome.InvalidProduct,
                        Field: "items"), []);
                }

                productRelation = ReadDouble(reader, 0);
            }

            long? stockId = item.StockId;
            if (stockId is null)
            {
                if (!defaultStockLoaded)
                {
                    defaultStockId = await ReadDefaultStockIdAsync(
                        connection,
                        transaction,
                        companyId,
                        cancellationToken);
                    defaultStockLoaded = true;
                }

                stockId = defaultStockId;
            }
            else
            {
                await using var stockCommand = connection.CreateCommand();
                stockCommand.Transaction = transaction;
                stockCommand.CommandText = StockExistsSql;
                stockCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId.Value;
                stockCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
                var count = Convert.ToInt64(
                    await stockCommand.ExecuteScalarAsync(cancellationToken),
                    CultureInfo.InvariantCulture);
                if (count == 0)
                {
                    return (new PurchaseWriteResult(
                        PurchaseWriteOutcome.InvalidStock,
                        Field: "items"), []);
                }
            }

            var relation = item.Relation.GetValueOrDefault();
            if (relation <= 0 && productRelation.GetValueOrDefault() > 0)
            {
                relation = productRelation.GetValueOrDefault();
            }

            normalized.Add(new NormalizedItem(
                item.ProductId,
                stockId,
                item.Description.Trim(),
                item.Unit.Trim().ToUpperInvariant(),
                item.Quantity,
                relation,
                item.UnitPrice,
                item.Quantity * item.UnitPrice,
                item.Cfop ?? input.Cfop,
                string.IsNullOrWhiteSpace(item.Ean) ? null : item.Ean.Trim(),
                string.IsNullOrWhiteSpace(item.Ncm) ? null : item.Ncm.Trim(),
                string.IsNullOrWhiteSpace(item.Cest) ? null : item.Cest.Trim(),
                item.NewSalePrice ?? 0));
        }

        return (null, normalized);
    }

    private static async Task InsertItemsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long purchaseId,
        IReadOnlyList<NormalizedItem> items,
        CancellationToken cancellationToken)
    {
        foreach (var item in items)
        {
            var itemId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = InsertItemSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = itemId;
            command.Parameters.Add("@purchaseId", MySqlDbType.Int64).Value = purchaseId;
            command.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                item.ProductId is null ? DBNull.Value : item.ProductId.Value;
            command.Parameters.Add("@stockId", MySqlDbType.Int64).Value =
                item.StockId is null ? DBNull.Value : item.StockId.Value;
            command.Parameters.Add("@description", MySqlDbType.VarChar).Value = item.Description;
            command.Parameters.Add("@unit", MySqlDbType.VarChar).Value = item.Unit;
            command.Parameters.Add("@quantity", MySqlDbType.Double).Value = item.Quantity;
            command.Parameters.Add("@relation", MySqlDbType.Double).Value = item.Relation;
            command.Parameters.Add("@unitPrice", MySqlDbType.Double).Value = item.UnitPrice;
            command.Parameters.Add("@total", MySqlDbType.Double).Value = item.Total;
            command.Parameters.Add("@cfop", MySqlDbType.Int32).Value = item.Cfop;
            command.Parameters.Add("@ean", MySqlDbType.VarChar).Value =
                item.Ean is null ? DBNull.Value : item.Ean;
            command.Parameters.Add("@ncm", MySqlDbType.VarChar).Value =
                item.Ncm is null ? DBNull.Value : item.Ncm;
            command.Parameters.Add("@cest", MySqlDbType.VarChar).Value =
                item.Cest is null ? DBNull.Value : item.Cest;
            command.Parameters.Add("@newSalePrice", MySqlDbType.Double).Value = item.NewSalePrice;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<long?> ReadDefaultStockIdAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = DefaultStockSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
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

    private static async Task UpdateAverageCostAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long productId,
        double entryQuantity,
        double unitValue,
        CancellationToken cancellationToken)
    {
        double stockQuantity;
        double currentCost;
        await using (var readCommand = connection.CreateCommand())
        {
            readCommand.Transaction = transaction;
            readCommand.CommandText = SelectProductCostSql;
            readCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            await using var reader = await readCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                stockQuantity = ReadDouble(reader, 0);
                currentCost = ReadDouble(reader, 1);
            }
            else
            {
                stockQuantity = 0;
                currentCost = 0;
            }
        }

        var averageCost = ComputeAverageCost(
            stockQuantity,
            currentCost,
            entryQuantity,
            unitValue);
        await using var updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText = UpdateProductCostSql;
        updateCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        updateCommand.Parameters.Add("@averageCost", MySqlDbType.Double).Value = averageCost;
        updateCommand.Parameters.Add("@lastPurchaseValue", MySqlDbType.Double).Value =
            Math.Round(unitValue, 3);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task UpdateSalePriceAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long productId,
        double newPrice,
        string userName,
        CancellationToken cancellationToken)
    {
        double currentPrice;
        await using (var readCommand = connection.CreateCommand())
        {
            readCommand.Transaction = transaction;
            readCommand.CommandText = SelectSalePriceSql;
            readCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            var result = await readCommand.ExecuteScalarAsync(cancellationToken);
            currentPrice = result is null || result is DBNull
                ? 0
                : Convert.ToDouble(result, CultureInfo.InvariantCulture);
        }

        if (Math.Round(currentPrice, 3) == Math.Round(newPrice, 3))
        {
            return;
        }

        var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var historyCommand = connection.CreateCommand())
        {
            historyCommand.Transaction = transaction;
            historyCommand.CommandText = InsertPriceHistorySql;
            historyCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = historyId;
            historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = userName;
            historyCommand.Parameters.Add("@newPrice", MySqlDbType.Double).Value =
                Math.Round(newPrice, 3);
            historyCommand.Parameters.Add("@oldPrice", MySqlDbType.Double).Value =
                Math.Round(currentPrice, 3);
            await historyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText = UpdateSalePriceSql;
        updateCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        updateCommand.Parameters.Add("@newPrice", MySqlDbType.Double).Value =
            Math.Round(newPrice, 3);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<string> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        CancellationToken cancellationToken) =>
        FormatCode(await NextCodeValueAsync(connection, transaction, sql, cancellationToken) + 1);

    private static async Task<long> NextCodeValueAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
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

    private sealed record ImportedSupplier(long Id, string? Name);

    private sealed record ImportedDuplicate(long Id, string Code);

    private sealed record ImportedProduct(
        long Id,
        string Code,
        string? Name,
        double Relation,
        double SalePrice,
        string MatchedBy);

    internal static object NullableText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value;

    internal static string OnlyDigits(string? value) =>
        new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

    internal static string FormatSupplierDocument(string? document)
    {
        var digits = OnlyDigits(document);
        if (digits.Length == 14)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{digits[..2]}.{digits[2..5]}.{digits[5..8]}/{digits[8..12]}-{digits[12..]}");
        }

        if (digits.Length == 11)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}");
        }

        return digits;
    }

    internal static bool CompanyDocumentMatches(string? companyDocument, string? recipientDocument)
    {
        var company = OnlyDigits(companyDocument);
        return company.Length > 0 && string.Equals(company, OnlyDigits(recipientDocument), StringComparison.Ordinal);
    }

    internal static bool IsIndividualDocument(string? document) => OnlyDigits(document).Length == 11;

    private static async Task<string?> ReadCompanyDocumentAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCompanyDocumentSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    private static async Task<ImportedSupplier?> FindImportedSupplierAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string supplierDocument,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectSupplierByDocumentSql;
        command.Parameters.Add("@formattedDocument", MySqlDbType.VarChar).Value =
            FormatSupplierDocument(supplierDocument);
        command.Parameters.Add("@rawDocument", MySqlDbType.VarChar).Value = OnlyDigits(supplierDocument);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ImportedSupplier(
            Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
            ReadString(reader, 1));
    }

    private static async Task<ImportedDuplicate?> FindPurchaseByInvoiceKeyAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        string invoiceKey,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectPurchaseByInvoiceKeySql;
        command.Parameters.Add("@invoiceKey", MySqlDbType.VarChar).Value = invoiceKey;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@cancelledStatus", MySqlDbType.Int32).Value = CancelledStatus;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ImportedDuplicate(
            Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
            ReadString(reader, 1) ?? string.Empty);
    }

    private static async Task<ImportedProduct?> MatchImportedProductAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long? supplierId,
        NFeXmlItem item,
        CancellationToken cancellationToken)
    {
        long? productId = null;
        var matchedBy = "ean";
        if (!string.IsNullOrWhiteSpace(item.Ean) && OnlyDigits(item.Ean).Length > 0)
        {
            productId = await FindProductByBarcodeAsync(
                connection,
                transaction,
                companyId,
                item.Ean,
                cancellationToken);
        }

        if (productId is null && supplierId is not null && !string.IsNullOrWhiteSpace(item.SupplierCode))
        {
            productId = await FindProductBySupplierCodeAsync(
                connection,
                transaction,
                companyId,
                supplierId.Value,
                item.SupplierCode,
                cancellationToken);
            if (productId is not null)
            {
                matchedBy = "supplierCode";
            }
        }

        if (productId is null)
        {
            return null;
        }

        return await ReadImportedProductAsync(
            connection,
            transaction,
            companyId,
            productId.Value,
            matchedBy,
            cancellationToken);
    }

    private static async Task<long?> FindProductByBarcodeAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        string barcode,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectProductByBarcodeSql;
        command.Parameters.Add("@barcode", MySqlDbType.VarChar).Value = barcode;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<long?> FindProductBySupplierCodeAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long supplierId,
        string supplierCode,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectProductBySupplierCodeSql;
        command.Parameters.Add("@supplierCode", MySqlDbType.VarChar).Value = supplierCode;
        command.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<ImportedProduct?> ReadImportedProductAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long productId,
        string matchedBy,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectProductCardSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ImportedProduct(
            Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2),
            ReadDouble(reader, 3),
            ReadDouble(reader, 4),
            matchedBy);
    }

    private static async Task<long> CreateImportedSupplierAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        NFeXmlParty party,
        CancellationToken cancellationToken)
    {
        var supplierId = await NextUuidAsync(connection, transaction, cancellationToken);
        var addressId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = FormatCode(
            await NextCodeValueAsync(
                connection,
                transaction,
                SelectNextSupplierCodeSql,
                cancellationToken) + 1);

        await using (var addressCommand = connection.CreateCommand())
        {
            addressCommand.Transaction = transaction;
            addressCommand.CommandText = InsertSupplierAddressSql;
            addressCommand.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
            addressCommand.Parameters.Add("@street", MySqlDbType.VarChar).Value =
                NullableText(party.Street);
            addressCommand.Parameters.Add("@number", MySqlDbType.VarChar).Value =
                NullableText(party.Number);
            addressCommand.Parameters.Add("@complement", MySqlDbType.VarChar).Value =
                NullableText(party.Complement);
            addressCommand.Parameters.Add("@district", MySqlDbType.VarChar).Value =
                NullableText(party.District);
            addressCommand.Parameters.Add("@zipCode", MySqlDbType.VarChar).Value =
                NullableText(party.ZipCode);
            addressCommand.Parameters.Add("@city", MySqlDbType.VarChar).Value =
                NullableText(party.City);
            addressCommand.Parameters.Add("@state", MySqlDbType.VarChar).Value =
                NullableText(party.State);
            addressCommand.Parameters.Add("@country", MySqlDbType.VarChar).Value =
                NullableText(party.Country);
            await addressCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var personType = IsIndividualDocument(party.Document)
            ? ImportedSupplierPersonTypeIndividual
            : ImportedSupplierPersonType;
        await using (var supplierCommand = connection.CreateCommand())
        {
            supplierCommand.Transaction = transaction;
            supplierCommand.CommandText = InsertImportSupplierSql;
            supplierCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            supplierCommand.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
            supplierCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            supplierCommand.Parameters.Add("@corporateName", MySqlDbType.VarChar).Value = party.Name;
            supplierCommand.Parameters.Add("@tradeName", MySqlDbType.VarChar).Value =
                NullableText(party.TradeName ?? party.Name);
            supplierCommand.Parameters.Add("@type", MySqlDbType.VarChar).Value = personType;
            supplierCommand.Parameters.Add("@document", MySqlDbType.VarChar).Value =
                FormatSupplierDocument(party.Document);
            supplierCommand.Parameters.Add("@stateRegistration", MySqlDbType.VarChar).Value =
                NullableText(party.StateRegistration);
            supplierCommand.Parameters.Add("@taxType", MySqlDbType.Int32).Value = ImportedSupplierType;
            supplierCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = ImportedSupplierStatus;
            await supplierCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(party.Phone))
        {
            await InsertImportedSupplierContactAsync(
                connection,
                transaction,
                supplierId,
                CommercialPhoneContactType,
                party.Phone,
                cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(party.Email))
        {
            await InsertImportedSupplierContactAsync(
                connection,
                transaction,
                supplierId,
                EmailContactType,
                party.Email,
                cancellationToken);
        }

        return supplierId;
    }

    private static async Task InsertImportedSupplierContactAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long supplierId,
        int contactType,
        string description,
        CancellationToken cancellationToken)
    {
        var contactId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var contactCommand = connection.CreateCommand())
        {
            contactCommand.Transaction = transaction;
            contactCommand.CommandText = InsertSupplierContactSql;
            contactCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
            contactCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = contactType;
            contactCommand.Parameters.Add("@description1", MySqlDbType.VarChar).Value = description;
            await contactCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var linkCommand = connection.CreateCommand();
        linkCommand.Transaction = transaction;
        linkCommand.CommandText = InsertSupplierContactLinkSql;
        linkCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
        linkCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
        await linkCommand.ExecuteNonQueryAsync(cancellationToken);
    }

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

    private static int NullableToInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
}
