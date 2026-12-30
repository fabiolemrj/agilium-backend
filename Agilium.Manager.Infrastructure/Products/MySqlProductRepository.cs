using System.Globalization;
using Agilium.Manager.Application.Products;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Products;

public sealed class MySqlProductRepository : IProductRepository
{
    internal const string SelectPageSql =
        "SELECT p.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, p.CTPRODUTO, p.TPPRODUTO, " +
        "p.UNCOMPRA, p.UNVENDA, p.NUPRECO, p.NUQTDMIN, p.STPRODUTO, p.CDNCM, p.CDCEST, " +
        "g.NMGRUPO, sg.NMSUBGRUPO, d.NMDEP, m.NMMARCA, p.DSVOLUME " +
        "FROM produto AS p " +
        "LEFT JOIN prod_grupo AS g ON g.IDGRUPO = p.IDGRUPO " +
        "LEFT JOIN prod_subgrupo AS sg ON sg.IDSUBGRUPO = p.IDSUBGRUPO " +
        "LEFT JOIN prod_departamento AS d ON d.IDDEP = p.IDDEP " +
        "LEFT JOIN prod_marca AS m ON m.IDMARCA = p.IDMARCA " +
        "WHERE p.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern " +
        "OR EXISTS (SELECT 1 FROM prod_barra AS b " +
        "WHERE b.IDPRODUTO = p.IDPRODUTO AND b.CDBARRA LIKE @pattern)) " +
        "AND (@status IS NULL OR p.STPRODUTO = @status) " +
        "AND (@groupId IS NULL OR p.IDGRUPO = @groupId) " +
        "ORDER BY p.IDPRODUTO DESC, p.CDPRODUTO DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM produto AS p " +
        "WHERE p.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern " +
        "OR EXISTS (SELECT 1 FROM prod_barra AS b " +
        "WHERE b.IDPRODUTO = p.IDPRODUTO AND b.CDBARRA LIKE @pattern)) " +
        "AND (@status IS NULL OR p.STPRODUTO = @status) " +
        "AND (@groupId IS NULL OR p.IDGRUPO = @groupId)";

    internal const string SelectByIdSql =
        "SELECT p.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, p.CTPRODUTO, p.TPPRODUTO, " +
        "p.UNCOMPRA, p.UNVENDA, p.NURELACAO, p.NUPRECO, p.NUQTDMIN, p.CDNCM, p.CDCEST, " +
        "p.CDSEFAZ, p.CDANP, p.CDSERV, p.STPRODUTO, p.STESTOQUE, p.STBALANCA, p.DSVOLUME, " +
        "p.IDGRUPO, p.IDSUBGRUPO, p.IDDEP, p.IDMARCA, " +
        "g.NMGRUPO, sg.NMSUBGRUPO, d.NMDEP, m.NMMARCA, " +
        "p.PCIBPTFED, p.PCIBPTEST, p.PCIBPTMUN, p.PCIBPTIMP, p.VLULTIMACOMPRA, p.VLCUSTOMEDIO, " +
        "p.DSICMS_CST, p.PCICMS_ALIQ, p.PCICMS_REDUCBC, p.PCICMSST_ALIQ, p.PCICMSST_MVA, " +
        "p.PCICMSST_REDUCBC, p.DSIPI_CST, p.PCIPI_ALIQ, p.DSPIS_CST, p.PCPIS_ALIQ, " +
        "p.DSCOFINS_CST, p.PCCOFINS_ALIQ, p.NUCFOP, p.STORIGEMPROD " +
        "FROM produto AS p " +
        "LEFT JOIN prod_grupo AS g ON g.IDGRUPO = p.IDGRUPO " +
        "LEFT JOIN prod_subgrupo AS sg ON sg.IDSUBGRUPO = p.IDSUBGRUPO " +
        "LEFT JOIN prod_departamento AS d ON d.IDDEP = p.IDDEP " +
        "LEFT JOIN prod_marca AS m ON m.IDMARCA = p.IDMARCA " +
        "WHERE p.IDPRODUTO = @productId AND p.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectBarcodesSql =
        "SELECT CDBARRA FROM prod_barra WHERE IDPRODUTO = @productId ORDER BY CDBARRA";

    internal const string SelectUnitsSql =
        "SELECT NMSIGLA, DSSIGLA FROM unidade WHERE STATIVO = 1 ORDER BY DSSIGLA";

    internal const string SelectCompanyTaxRegimeSql =
        "SELECT CRT FROM empresa WHERE IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectCstSql =
        "SELECT CST, DESCR FROM cst ORDER BY CST";

    internal const string SelectCsosnSql =
        "SELECT CST, DESCR FROM csosn ORDER BY CST";

    internal const string SelectDepartmentsSql =
        "SELECT IDDEP, NMDEP FROM prod_departamento " +
        "WHERE IDEMPRESA = @companyId AND STDEP = 1 ORDER BY NMDEP";

    internal const string SelectBrandsSql =
        "SELECT IDMARCA, NMMARCA FROM prod_marca " +
        "WHERE IDEMPRESA = @companyId AND STMARCA = 1 ORDER BY NMMARCA";

    internal const string SelectGroupsSql =
        "SELECT IDGRUPO, NMGRUPO FROM prod_grupo " +
        "WHERE IDEMPRESA = @companyId AND STATIVO = 1 ORDER BY NMGRUPO";

    internal const string SelectSubGroupsSql =
        "SELECT SG.IDSUBGRUPO, SG.IDGRUPO, SG.NMSUBGRUPO FROM prod_subgrupo AS SG " +
        "INNER JOIN prod_grupo AS G ON G.IDGRUPO = SG.IDGRUPO AND G.IDEMPRESA = @companyId " +
        "WHERE SG.STATIVO = 1 ORDER BY SG.NMSUBGRUPO";

    internal const string SelectCfopSalesSql =
        "SELECT CDCFOP, DSCFOP FROM cfop WHERE TPCFOP = 'S' ORDER BY CDCFOP";

    internal const string SelectProductForUpdateSql =
        "SELECT STPRODUTO, STESTOQUE, STBALANCA, NUPRECO FROM produto " +
        "WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDPRODUTO AS UNSIGNED)), 0) FROM produto";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const string GroupExistsSql =
        "SELECT COUNT(*) FROM prod_grupo WHERE IDGRUPO = @id AND IDEMPRESA = @companyId";

    internal const string SubGroupExistsSql =
        "SELECT COUNT(*) FROM prod_subgrupo AS sg " +
        "INNER JOIN prod_grupo AS g ON sg.IDGRUPO = g.IDGRUPO " +
        "WHERE sg.IDSUBGRUPO = @id AND g.IDEMPRESA = @companyId";

    internal const string DepartmentExistsSql =
        "SELECT COUNT(*) FROM prod_departamento WHERE IDDEP = @id AND IDEMPRESA = @companyId";

    internal const string BrandExistsSql =
        "SELECT COUNT(*) FROM prod_marca WHERE IDMARCA = @id AND IDEMPRESA = @companyId";

    internal const string InsertSql =
        "INSERT INTO produto (IDPRODUTO, IDEMPRESA, IDGRUPO, IDSUBGRUPO, IDDEP, IDMARCA, " +
        "CDPRODUTO, NMPRODUTO, CTPRODUTO, TPPRODUTO, UNCOMPRA, UNVENDA, NURELACAO, NUPRECO, " +
        "NUQTDMIN, CDSEFAZ, CDANP, CDNCM, CDCEST, CDSERV, STPRODUTO, STESTOQUE, STBALANCA, " +
        "DSVOLUME, PCIBPTFED, PCIBPTEST, PCIBPTMUN, PCIBPTIMP, DSICMS_CST, PCICMS_ALIQ, " +
        "PCICMS_REDUCBC, PCICMSST_ALIQ, PCICMSST_MVA, PCICMSST_REDUCBC, DSIPI_CST, " +
        "PCIPI_ALIQ, DSPIS_CST, PCPIS_ALIQ, DSCOFINS_CST, PCCOFINS_ALIQ, VLCUSTOMEDIO, " +
        "NUCFOP, STORIGEMPROD) " +
        "VALUES (@productId, @companyId, @groupId, @subGroupId, @departmentId, @brandId, " +
        "@code, @name, @classification, @type, @purchaseUnit, @saleUnit, @relation, @price, " +
        "@minQuantity, @sefaz, @anp, @ncm, @cest, @serviceCode, @status, @stockReturns, @scale, " +
        "@volume, @ibptFederal, @ibptState, @ibptMunicipal, @ibptImported, @icmsCst, @icmsRate, " +
        "@icmsReduction, @icmsStRate, @icmsStMva, @icmsStReduction, @ipiCst, @ipiRate, " +
        "@pisCst, @pisRate, @cofinsCst, @cofinsRate, @averageCost, @nuCfop, @storageOrigin)";

    internal const string UpdateSql =
        "UPDATE produto SET NMPRODUTO = @name, CTPRODUTO = @classification, TPPRODUTO = @type, " +
        "UNCOMPRA = @purchaseUnit, UNVENDA = @saleUnit, NURELACAO = @relation, NUPRECO = @price, " +
        "NUQTDMIN = @minQuantity, CDSEFAZ = @sefaz, CDANP = @anp, CDNCM = @ncm, CDCEST = @cest, " +
        "CDSERV = @serviceCode, STPRODUTO = @status, STESTOQUE = @stockReturns, " +
        "STBALANCA = @scale, DSVOLUME = @volume, IDGRUPO = @groupId, IDSUBGRUPO = @subGroupId, " +
        "IDDEP = @departmentId, IDMARCA = @brandId, PCIBPTFED = @ibptFederal, " +
        "PCIBPTEST = @ibptState, PCIBPTMUN = @ibptMunicipal, PCIBPTIMP = @ibptImported, " +
        "DSICMS_CST = @icmsCst, PCICMS_ALIQ = @icmsRate, PCICMS_REDUCBC = @icmsReduction, " +
        "PCICMSST_ALIQ = @icmsStRate, PCICMSST_MVA = @icmsStMva, " +
        "PCICMSST_REDUCBC = @icmsStReduction, DSIPI_CST = @ipiCst, PCIPI_ALIQ = @ipiRate, " +
        "DSPIS_CST = @pisCst, PCPIS_ALIQ = @pisRate, DSCOFINS_CST = @cofinsCst, " +
        "PCCOFINS_ALIQ = @cofinsRate, VLCUSTOMEDIO = @averageCost, NUCFOP = @nuCfop, " +
        "STORIGEMPROD = @storageOrigin " +
        "WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM produto WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId";

    internal const string InsertPriceHistorySql =
        "INSERT INTO prod_preco (IDPROD_PRECO, IDPRODUTO, USUARIO, NUPRECO_NEW, NUPRECO_OLD, " +
        "DTPROD_PRECO) VALUES (@id, @productId, @userName, @newPrice, @oldPrice, NOW())";

    internal const string ProductExistsSql =
        "SELECT COUNT(*) FROM produto WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId";

    internal const string SelectBarcodeListSql =
        "SELECT IDPROD_BARRA, CDBARRA FROM prod_barra " +
        "WHERE IDPRODUTO = @productId ORDER BY CDBARRA";

    internal const string BarcodeInUseSql =
        "SELECT COUNT(*) FROM prod_barra AS b " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = b.IDPRODUTO " +
        "WHERE b.CDBARRA = @code AND p.STPRODUTO = 1";

    internal const string InsertBarcodeSql =
        "INSERT INTO prod_barra (IDPROD_BARRA, IDPRODUTO, CDBARRA) " +
        "VALUES (@id, @productId, @code)";

    internal const string DeleteBarcodeSql =
        "DELETE FROM prod_barra WHERE IDPROD_BARRA = @barcodeId AND IDPRODUTO = @productId";

    internal const string SelectPhotoListSql =
        "SELECT IDPROD_FOTO, DSFOTO, DTHRCADFOTO FROM prod_foto " +
        "WHERE IDPRODUTO = @productId ORDER BY DSFOTO";

    internal const string SelectPhotoContentSql =
        "SELECT FOTO FROM prod_foto WHERE IDPROD_FOTO = @photoId AND IDPRODUTO = @productId LIMIT 1";

    internal const string SelectPhotoForUpdateSql =
        "SELECT DSFOTO FROM prod_foto " +
        "WHERE IDPROD_FOTO = @photoId AND IDPRODUTO = @productId LIMIT 1 FOR UPDATE";

    internal const string InsertPhotoSql =
        "INSERT INTO prod_foto (IDPROD_FOTO, IDPRODUTO, DSFOTO, DTHRCADFOTO, FOTO) " +
        "VALUES (@id, @productId, @description, NOW(), @content)";

    internal const string UpdatePhotoDescriptionSql =
        "UPDATE prod_foto SET DSFOTO = @description " +
        "WHERE IDPROD_FOTO = @photoId AND IDPRODUTO = @productId";

    internal const string UpdatePhotoContentSql =
        "UPDATE prod_foto SET DSFOTO = @description, FOTO = @content " +
        "WHERE IDPROD_FOTO = @photoId AND IDPRODUTO = @productId";

    internal const string DeletePhotoSql =
        "DELETE FROM prod_foto WHERE IDPROD_FOTO = @photoId AND IDPRODUTO = @productId";

    internal const string SelectStockMovementsSql =
        "SELECT h.IDESTOQUEHST, h.DTHRHST, h.NMUSUARIO, h.TPHST, h.DSHST, h.QTDHST, " +
        "e.DSESTOQUE " +
        "FROM estoquehst AS h " +
        "INNER JOIN estoque AS e ON e.IDESTOQUE = h.IDESTOQUE " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = h.IDPRODUTO " +
        "WHERE h.IDPRODUTO = @productId AND p.IDEMPRESA = @companyId " +
        "ORDER BY h.DTHRHST DESC";

    internal const string SelectPriceHistorySql =
        "SELECT pp.IDPROD_PRECO, pp.USUARIO, pp.NUPRECO_NEW, pp.NUPRECO_OLD, pp.DTPROD_PRECO " +
        "FROM prod_preco AS pp " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = pp.IDPRODUTO " +
        "WHERE pp.IDPRODUTO = @productId AND p.IDEMPRESA = @companyId " +
        "ORDER BY pp.DTPROD_PRECO DESC";

    internal const string SelectClientPricesSql =
        "SELECT cp.IDCLI_PRECO, cp.IDCLIENTE, c.NMCLIENTE, cp.TPDIFERENCA, cp.TPVALOR, " +
        "cp.NUVALOR, cp.NMUSUARIO, cp.DTHRCAD " +
        "FROM cli_preco AS cp " +
        "INNER JOIN cliente AS c ON c.IDCLIENTE = cp.IDCLIENTE " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = cp.IDPRODUTO " +
        "WHERE cp.IDPRODUTO = @productId AND p.IDEMPRESA = @companyId " +
        "ORDER BY c.NMCLIENTE";

    internal const string SelectProductPriceSql =
        "SELECT NUPRECO FROM produto " +
        "WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string ActiveClientExistsSql =
        "SELECT COUNT(*) FROM cliente WHERE IDCLIENTE = @clientId AND STCLIENTE = 1";

    internal const string SelectActiveClientsSql =
        "SELECT IDCLIENTE, NMCLIENTE FROM cliente WHERE STCLIENTE = 1 ORDER BY NMCLIENTE";

    internal const string InsertClientPriceSql =
        "INSERT INTO cli_preco (IDCLI_PRECO, IDCLIENTE, IDPRODUTO, TPDIFERENCA, TPVALOR, NUVALOR, " +
        "NMUSUARIO, DTHRCAD) VALUES (@id, @clientId, @productId, @differenceType, @valueType, " +
        "@value, @userName, NOW())";

    internal const string DeleteClientPriceSql =
        "DELETE FROM cli_preco WHERE IDCLI_PRECO = @clientPriceId AND IDPRODUTO = @productId";

    internal const int DefaultActiveStatus = 1;
    internal const int DefaultProductType = 2;
    internal const string DefaultClassification = "1";
    internal const int DefaultStockReturns = 1;
    internal const int DefaultScale = 0;

    private readonly string _connectionString;

    public MySqlProductRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<ProductPage> GetPageAsync(
        long companyId,
        ProductQuery query,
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

        var items = new List<ProductListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new ProductPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<ProductDetail?> GetByIdAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        ProductDetail? detail;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectByIdSql;
            command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            detail = ReadDetail(reader);
        }

        var barcodes = new List<string>();
        await using (var barcodeCommand = connection.CreateCommand())
        {
            barcodeCommand.CommandText = SelectBarcodesSql;
            barcodeCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            await using var reader = await barcodeCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(0))
                {
                    barcodes.Add(reader.GetString(0));
                }
            }
        }

        return detail with { Barcodes = barcodes };
    }

    public async Task<ProductLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var units = await ReadUnitsAsync(connection, cancellationToken);
        var cst = await ReadTaxCodesAsync(connection, SelectCstSql, cancellationToken);
        var csosn = await ReadTaxCodesAsync(connection, SelectCsosnSql, cancellationToken);

        int? taxRegime = null;
        await using (var regimeCommand = connection.CreateCommand())
        {
            regimeCommand.CommandText = SelectCompanyTaxRegimeSql;
            regimeCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var result = await regimeCommand.ExecuteScalarAsync(cancellationToken);
            if (result is not null && result is not DBNull)
            {
                taxRegime = Convert.ToInt32(result, CultureInfo.InvariantCulture);
            }
        }

        var departments = await ReadReferencesAsync(
            connection, SelectDepartmentsSql, companyId, cancellationToken);
        var brands = await ReadReferencesAsync(
            connection, SelectBrandsSql, companyId, cancellationToken);
        var groups = await ReadReferencesAsync(
            connection, SelectGroupsSql, companyId, cancellationToken);
        var subGroups = await ReadSubGroupsAsync(connection, companyId, cancellationToken);
        var cfopSales = await ReadCfopSalesAsync(connection, cancellationToken);

        return new ProductLookups(
            units, taxRegime, cst, csosn, departments, brands, cfopSales, groups, subGroups);
    }

    private static async Task<ProductSubGroupReference[]> ReadSubGroupsAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectSubGroupsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var subGroups = new List<ProductSubGroupReference>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            subGroups.Add(new ProductSubGroupReference(
                Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
                Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2)));
        }

        return [.. subGroups];
    }

    private static async Task<ProductReference[]> ReadReferencesAsync(
        MySqlConnection connection,
        string sql,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var references = new List<ProductReference>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            references.Add(new ProductReference(
                Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
        }

        return [.. references];
    }

    private static async Task<ProductCfop[]> ReadCfopSalesAsync(
        MySqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectCfopSalesSql;

        var codes = new List<ProductCfop>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            codes.Add(new ProductCfop(
                Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
        }

        return [.. codes];
    }

    private static async Task<ProductUnit[]> ReadUnitsAsync(
        MySqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectUnitsSql;

        var units = new List<ProductUnit>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            units.Add(new ProductUnit(
                reader.GetString(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
        }

        return [.. units];
    }

    private static async Task<ProductTaxCode[]> ReadTaxCodesAsync(
        MySqlConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        var codes = new List<ProductTaxCode>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            codes.Add(new ProductTaxCode(
                reader.GetString(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
        }

        return [.. codes];
    }

    public async Task<ProductWriteResult> CreateAsync(
        long companyId,
        string userName,
        ProductWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var invalidField = await ValidateReferencesAsync(
            connection,
            transaction,
            companyId,
            input,
            cancellationToken);
        if (invalidField is not null)
        {
            return new ProductWriteResult(ProductWriteOutcome.InvalidReference, null, invalidField);
        }

        var productId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = await NextCodeAsync(connection, transaction, cancellationToken);

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            AddProductParameters(insertCommand, companyId, productId, code, input);
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductWriteResult(
            ProductWriteOutcome.Success,
            productId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductWriteResult> UpdateAsync(
        long companyId,
        string userName,
        long productId,
        ProductWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int existingStatus;
        int existingStockReturns;
        int existingScale;
        double oldPrice;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectProductForUpdateSql;
            existingCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ProductWriteResult(ProductWriteOutcome.NotFound);
            }

            existingStatus = reader.IsDBNull(0)
                ? DefaultActiveStatus
                : Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            existingStockReturns = reader.IsDBNull(1)
                ? DefaultStockReturns
                : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
            existingScale = reader.IsDBNull(2)
                ? DefaultScale
                : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            oldPrice = ReadDouble(reader, 3);
        }

        var invalidField = await ValidateReferencesAsync(
            connection,
            transaction,
            companyId,
            input,
            cancellationToken);
        if (invalidField is not null)
        {
            return new ProductWriteResult(ProductWriteOutcome.InvalidReference, null, invalidField);
        }

        var effective = input with
        {
            Status = input.Status ?? existingStatus,
            StockReturns = input.StockReturns ?? existingStockReturns,
            Scale = input.Scale ?? existingScale
        };
        var newPrice = RoundPrice(effective.Price);

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            AddProductParameters(updateCommand, companyId, productId, null, effective);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (RoundPrice(oldPrice) != newPrice)
        {
            var historyId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var historyCommand = connection.CreateCommand();
            historyCommand.Transaction = transaction;
            historyCommand.CommandText = InsertPriceHistorySql;
            historyCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = historyId;
            historyCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            historyCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value =
                string.IsNullOrWhiteSpace(userName) ? "api" : userName;
            historyCommand.Parameters.Add("@newPrice", MySqlDbType.Double).Value = newPrice;
            historyCommand.Parameters.Add("@oldPrice", MySqlDbType.Double).Value = RoundPrice(oldPrice);
            await historyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductWriteResult(
            ProductWriteOutcome.Success,
            productId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductWriteResult> DeleteAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteSql;
            deleteCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            deleteCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return new ProductWriteResult(ProductWriteOutcome.NotFound);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductWriteResult(
            ProductWriteOutcome.Success,
            productId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductBarcode[]?> GetBarcodesAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectBarcodeListSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;

        var barcodes = new List<ProductBarcode>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            barcodes.Add(new ProductBarcode(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return [.. barcodes];
    }

    public async Task<ProductAssetResult> AddBarcodeAsync(
        long companyId,
        long productId,
        string code,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await ProductExistsAsync(connection, transaction, companyId, productId, cancellationToken))
        {
            return new ProductAssetResult(ProductAssetOutcome.ProductNotFound);
        }

        await using (var inUseCommand = connection.CreateCommand())
        {
            inUseCommand.Transaction = transaction;
            inUseCommand.CommandText = BarcodeInUseSql;
            inUseCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            var inUse = Convert.ToInt64(
                await inUseCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new ProductAssetResult(ProductAssetOutcome.Conflict);
            }
        }

        var barcodeId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertBarcodeSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = barcodeId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductAssetResult(
            ProductAssetOutcome.Success,
            barcodeId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductAssetOutcome> DeleteBarcodeAsync(
        long companyId,
        long productId,
        long barcodeId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await ProductExistsAsync(connection, transaction, companyId, productId, cancellationToken))
        {
            return ProductAssetOutcome.ProductNotFound;
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteBarcodeSql;
            deleteCommand.Parameters.Add("@barcodeId", MySqlDbType.Int64).Value = barcodeId;
            deleteCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return ProductAssetOutcome.AssetNotFound;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return ProductAssetOutcome.Success;
    }

    public async Task<ProductPhoto[]?> GetPhotosAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectPhotoListSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;

        var photos = new List<ProductPhoto>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            photos.Add(new ProductPhoto(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1),
                reader.IsDBNull(2) ? null : reader.GetDateTime(2)));
        }

        return [.. photos];
    }

    public async Task<ProductPhotoContent> GetPhotoContentAsync(
        long companyId,
        long productId,
        long photoId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return new ProductPhotoContent(ProductAssetOutcome.ProductNotFound);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectPhotoContentSql;
        command.Parameters.Add("@photoId", MySqlDbType.Int64).Value = photoId;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) || reader.IsDBNull(0))
        {
            return new ProductPhotoContent(ProductAssetOutcome.AssetNotFound);
        }

        return new ProductPhotoContent(ProductAssetOutcome.Success, (byte[])reader.GetValue(0));
    }

    public async Task<ProductAssetResult> AddPhotoAsync(
        long companyId,
        long productId,
        string? description,
        byte[] content,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await ProductExistsAsync(connection, transaction, companyId, productId, cancellationToken))
        {
            return new ProductAssetResult(ProductAssetOutcome.ProductNotFound);
        }

        var photoId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertPhotoSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = photoId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            insertCommand.Parameters.Add("@description", MySqlDbType.MediumText).Value =
                description is null ? DBNull.Value : description;
            insertCommand.Parameters.Add("@content", MySqlDbType.MediumBlob).Value = content;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductAssetResult(
            ProductAssetOutcome.Success,
            photoId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductAssetOutcome> UpdatePhotoAsync(
        long companyId,
        long productId,
        long photoId,
        ProductPhotoUpdate update,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await ProductExistsAsync(connection, transaction, companyId, productId, cancellationToken))
        {
            return ProductAssetOutcome.ProductNotFound;
        }

        string? currentDescription;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectPhotoForUpdateSql;
            existingCommand.Parameters.Add("@photoId", MySqlDbType.Int64).Value = photoId;
            existingCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return ProductAssetOutcome.AssetNotFound;
            }

            currentDescription = ReadString(reader, 0);
        }

        var description = update.UpdateDescription ? update.Description : currentDescription;
        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = update.Content is null
                ? UpdatePhotoDescriptionSql
                : UpdatePhotoContentSql;
            updateCommand.Parameters.Add("@description", MySqlDbType.MediumText).Value =
                description is null ? DBNull.Value : description;
            updateCommand.Parameters.Add("@photoId", MySqlDbType.Int64).Value = photoId;
            updateCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            if (update.Content is not null)
            {
                updateCommand.Parameters.Add("@content", MySqlDbType.MediumBlob).Value =
                    update.Content;
            }

            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return ProductAssetOutcome.Success;
    }

    public async Task<ProductAssetOutcome> DeletePhotoAsync(
        long companyId,
        long productId,
        long photoId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await ProductExistsAsync(connection, transaction, companyId, productId, cancellationToken))
        {
            return ProductAssetOutcome.ProductNotFound;
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeletePhotoSql;
            deleteCommand.Parameters.Add("@photoId", MySqlDbType.Int64).Value = photoId;
            deleteCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return ProductAssetOutcome.AssetNotFound;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return ProductAssetOutcome.Success;
    }

    public async Task<ProductStockMovement[]?> GetStockMovementsAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectStockMovementsSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var movements = new List<ProductStockMovement>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            movements.Add(new ProductStockMovement(
                ReadInt64AsString(reader, 0),
                reader.IsDBNull(1) ? null : reader.GetDateTime(1),
                ReadString(reader, 2),
                ReadInt32(reader, 3),
                ReadString(reader, 4),
                ReadDouble(reader, 5),
                ReadString(reader, 6)));
        }

        return [.. movements];
    }

    public async Task<ProductPriceHistoryEntry[]?> GetPriceHistoryAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectPriceHistorySql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var entries = new List<ProductPriceHistoryEntry>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new ProductPriceHistoryEntry(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1),
                ReadDouble(reader, 2),
                ReadDouble(reader, 3),
                reader.IsDBNull(4) ? null : reader.GetDateTime(4)));
        }

        return [.. entries];
    }

    public async Task<ProductClientPrice[]?> GetClientPricesAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectClientPricesSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var prices = new List<ProductClientPrice>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            prices.Add(new ProductClientPrice(
                ReadInt64AsString(reader, 0),
                ReadInt64AsString(reader, 1),
                ReadString(reader, 2),
                ReadInt32(reader, 3),
                ReadInt32(reader, 4),
                ReadDouble(reader, 5),
                ReadString(reader, 6),
                reader.IsDBNull(7) ? null : reader.GetDateTime(7)));
        }

        return [.. prices];
    }

    public async Task<ProductClientPriceLookup[]?> GetClientPriceLookupsAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ProductExistsAsync(connection, null, companyId, productId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectActiveClientsSql;

        var clients = new List<ProductClientPriceLookup>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            clients.Add(new ProductClientPriceLookup(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return [.. clients];
    }

    public async Task<ProductClientPriceResult> AddClientPriceAsync(
        long companyId,
        long productId,
        string userName,
        ProductClientPriceInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        double productPrice;
        await using (var priceCommand = connection.CreateCommand())
        {
            priceCommand.Transaction = transaction;
            priceCommand.CommandText = SelectProductPriceSql;
            priceCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            priceCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await priceCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ProductClientPriceResult(ProductClientPriceOutcome.ProductNotFound);
            }

            productPrice = ReadDouble(reader, 0);
        }

        await using (var clientCommand = connection.CreateCommand())
        {
            clientCommand.Transaction = transaction;
            clientCommand.CommandText = ActiveClientExistsSql;
            clientCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = input.ClientId;
            var clients = Convert.ToInt64(
                await clientCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (clients == 0)
            {
                return new ProductClientPriceResult(ProductClientPriceOutcome.InvalidClient);
            }
        }

        // Regras de `untPrecoDiferenciado.btnAdcPrecoDifClienteClick`.
        if (input.DifferenceType == 1
            && ((input.ValueType == 1 && input.Value >= 100d)
                || (input.ValueType == 2 && input.Value >= productPrice)))
        {
            return new ProductClientPriceResult(ProductClientPriceOutcome.DiscountTooHigh);
        }

        var clientPriceId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertClientPriceSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = clientPriceId;
            insertCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = input.ClientId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            insertCommand.Parameters.Add("@differenceType", MySqlDbType.Int32).Value =
                input.DifferenceType;
            insertCommand.Parameters.Add("@valueType", MySqlDbType.Int32).Value = input.ValueType;
            insertCommand.Parameters.Add("@value", MySqlDbType.Double).Value = input.Value;
            var user = string.IsNullOrWhiteSpace(userName) ? "api" : userName;
            insertCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value =
                user.Length <= 50 ? user : user[..50];
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClientPriceResult(
            ProductClientPriceOutcome.Success,
            clientPriceId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductClientPriceOutcome> DeleteClientPriceAsync(
        long companyId,
        long productId,
        long clientPriceId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await ProductExistsAsync(connection, transaction, companyId, productId, cancellationToken))
        {
            return ProductClientPriceOutcome.ProductNotFound;
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteClientPriceSql;
            deleteCommand.Parameters.Add("@clientPriceId", MySqlDbType.Int64).Value = clientPriceId;
            deleteCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return ProductClientPriceOutcome.AssetNotFound;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return ProductClientPriceOutcome.Success;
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

    internal static double RoundPrice(double value) =>
        Math.Round(value, 3, MidpointRounding.AwayFromZero);

    internal static double RoundPercentage(double value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        ProductQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value =
            query.GroupId is null ? DBNull.Value : query.GroupId.Value;
    }

    private static async Task<string?> ValidateReferencesAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        ProductWriteInput input,
        CancellationToken cancellationToken)
    {
        if (input.GroupId is long groupId
            && await ExistsAsync(
                connection,
                transaction,
                GroupExistsSql,
                groupId,
                companyId,
                cancellationToken).ConfigureAwait(false) == 0)
        {
            return "groupId";
        }

        if (input.SubGroupId is long subGroupId
            && await ExistsAsync(
                connection,
                transaction,
                SubGroupExistsSql,
                subGroupId,
                companyId,
                cancellationToken).ConfigureAwait(false) == 0)
        {
            return "subGroupId";
        }

        if (input.DepartmentId is long departmentId
            && await ExistsAsync(
                connection,
                transaction,
                DepartmentExistsSql,
                departmentId,
                companyId,
                cancellationToken).ConfigureAwait(false) == 0)
        {
            return "departmentId";
        }

        if (input.BrandId is long brandId
            && await ExistsAsync(
                connection,
                transaction,
                BrandExistsSql,
                brandId,
                companyId,
                cancellationToken).ConfigureAwait(false) == 0)
        {
            return "brandId";
        }

        return null;
    }

    private static async Task<long> ExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        long id,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<bool> ProductExistsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ProductExistsSql;
        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null
            && result is not DBNull
            && Convert.ToInt64(result, CultureInfo.InvariantCulture) > 0;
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

    private static async Task<string> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectNextCodeSql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        var current = result is null || result is DBNull
            ? 0L
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
        return (current + 1).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static void AddProductParameters(
        MySqlCommand command,
        long companyId,
        long productId,
        string? code,
        ProductWriteInput input)
    {
        if (code is not null)
        {
            command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        }

        command.Parameters.Add("@productId", MySqlDbType.Int64).Value = productId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value =
            input.GroupId is null ? DBNull.Value : input.GroupId.Value;
        command.Parameters.Add("@subGroupId", MySqlDbType.Int64).Value =
            input.SubGroupId is null ? DBNull.Value : input.SubGroupId.Value;
        command.Parameters.Add("@departmentId", MySqlDbType.Int64).Value =
            input.DepartmentId is null ? DBNull.Value : input.DepartmentId.Value;
        command.Parameters.Add("@brandId", MySqlDbType.Int64).Value =
            input.BrandId is null ? DBNull.Value : input.BrandId.Value;
        command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
        command.Parameters.Add("@classification", MySqlDbType.VarChar).Value = input.Classification;
        command.Parameters.Add("@type", MySqlDbType.Int32).Value = input.Type;
        command.Parameters.Add("@purchaseUnit", MySqlDbType.VarChar).Value =
            input.PurchaseUnit is null ? DBNull.Value : input.PurchaseUnit;
        command.Parameters.Add("@saleUnit", MySqlDbType.VarChar).Value =
            input.SaleUnit is null ? DBNull.Value : input.SaleUnit;
        command.Parameters.Add("@relation", MySqlDbType.Double).Value = input.Relation;
        command.Parameters.Add("@price", MySqlDbType.Double).Value = RoundPrice(input.Price);
        command.Parameters.Add("@minQuantity", MySqlDbType.Double).Value = input.MinQuantity;
        command.Parameters.Add("@sefaz", MySqlDbType.VarChar).Value =
            input.Sefaz is null ? DBNull.Value : input.Sefaz;
        command.Parameters.Add("@anp", MySqlDbType.VarChar).Value =
            input.Anp is null ? DBNull.Value : input.Anp;
        command.Parameters.Add("@ncm", MySqlDbType.VarChar).Value =
            input.Ncm is null ? DBNull.Value : input.Ncm;
        command.Parameters.Add("@cest", MySqlDbType.VarChar).Value =
            input.Cest is null ? DBNull.Value : input.Cest;
        command.Parameters.Add("@serviceCode", MySqlDbType.VarChar).Value =
            input.ServiceCode is null ? DBNull.Value : input.ServiceCode;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            input.Status ?? DefaultActiveStatus;
        command.Parameters.Add("@stockReturns", MySqlDbType.Int32).Value =
            input.StockReturns ?? DefaultStockReturns;
        command.Parameters.Add("@scale", MySqlDbType.Int32).Value =
            input.Scale ?? DefaultScale;
        command.Parameters.Add("@volume", MySqlDbType.VarChar).Value =
            input.Volume is null ? DBNull.Value : input.Volume;
        command.Parameters.Add("@ibptFederal", MySqlDbType.Double).Value =
            RoundPercentage(input.IbptFederal);
        command.Parameters.Add("@ibptState", MySqlDbType.Double).Value =
            RoundPercentage(input.IbptState);
        command.Parameters.Add("@ibptMunicipal", MySqlDbType.Double).Value =
            RoundPercentage(input.IbptMunicipal);
        command.Parameters.Add("@ibptImported", MySqlDbType.Double).Value =
            RoundPercentage(input.IbptImported);
        command.Parameters.Add("@icmsCst", MySqlDbType.VarChar).Value =
            input.IcmsCst is null ? DBNull.Value : input.IcmsCst;
        command.Parameters.Add("@icmsRate", MySqlDbType.Double).Value =
            RoundPercentage(input.IcmsRate);
        command.Parameters.Add("@icmsReduction", MySqlDbType.Double).Value =
            RoundPercentage(input.IcmsReduction);
        command.Parameters.Add("@icmsStRate", MySqlDbType.Double).Value =
            RoundPercentage(input.IcmsStRate);
        command.Parameters.Add("@icmsStMva", MySqlDbType.Double).Value =
            RoundPercentage(input.IcmsStMva);
        command.Parameters.Add("@icmsStReduction", MySqlDbType.Double).Value =
            RoundPercentage(input.IcmsStReduction);
        command.Parameters.Add("@ipiCst", MySqlDbType.VarChar).Value =
            input.IpiCst is null ? DBNull.Value : input.IpiCst;
        command.Parameters.Add("@ipiRate", MySqlDbType.Double).Value =
            RoundPercentage(input.IpiRate);
        command.Parameters.Add("@pisCst", MySqlDbType.VarChar).Value =
            input.PisCst is null ? DBNull.Value : input.PisCst;
        command.Parameters.Add("@pisRate", MySqlDbType.Double).Value =
            RoundPercentage(input.PisRate);
        command.Parameters.Add("@cofinsCst", MySqlDbType.VarChar).Value =
            input.CofinsCst is null ? DBNull.Value : input.CofinsCst;
        command.Parameters.Add("@cofinsRate", MySqlDbType.Double).Value =
            RoundPercentage(input.CofinsRate);
        command.Parameters.Add("@averageCost", MySqlDbType.Double).Value = input.AverageCost;
        command.Parameters.Add("@nuCfop", MySqlDbType.Int32).Value =
            input.NuCfop is null ? DBNull.Value : input.NuCfop.Value;
        command.Parameters.Add("@storageOrigin", MySqlDbType.Int32).Value =
            input.StorageOrigin is null ? DBNull.Value : input.StorageOrigin.Value;
    }

    private static ProductListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadString(reader, 3) ?? string.Empty,
            ReadInt32(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            ReadDouble(reader, 7),
            ReadDouble(reader, 8),
            ReadInt32(reader, 9),
            ReadString(reader, 10),
            ReadString(reader, 11),
            ReadString(reader, 12),
            ReadString(reader, 13),
            ReadString(reader, 14),
            ReadString(reader, 15),
            ReadString(reader, 16));

    private static ProductDetail ReadDetail(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadString(reader, 3) ?? string.Empty,
            ReadInt32(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            ReadDouble(reader, 7),
            ReadDouble(reader, 8),
            ReadDouble(reader, 9),
            ReadString(reader, 10),
            ReadString(reader, 11),
            ReadString(reader, 12),
            ReadString(reader, 13),
            ReadString(reader, 14),
            ReadString(reader, 18),
            ReadInt32(reader, 15),
            ReadInt32(reader, 16),
            ReadInt32(reader, 17),
            ReadNullableInt64AsString(reader, 19),
            ReadNullableInt64AsString(reader, 20),
            ReadNullableInt64AsString(reader, 21),
            ReadNullableInt64AsString(reader, 22),
            ReadString(reader, 23),
            ReadString(reader, 24),
            ReadString(reader, 25),
            ReadString(reader, 26),
            ReadDouble(reader, 27),
            ReadDouble(reader, 28),
            ReadDouble(reader, 29),
            ReadDouble(reader, 30),
            ReadDouble(reader, 31),
            ReadDouble(reader, 32),
            [],
            ReadString(reader, 33),
            ReadDouble(reader, 34),
            ReadDouble(reader, 35),
            ReadDouble(reader, 36),
            ReadDouble(reader, 37),
            ReadDouble(reader, 38),
            ReadString(reader, 39),
            ReadDouble(reader, 40),
            ReadString(reader, 41),
            ReadDouble(reader, 42),
            ReadString(reader, 43),
            ReadDouble(reader, 44),
            ReadNullableInt32(reader, 45),
            ReadNullableInt32(reader, 46));

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadNullableInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static int? ReadNullableInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static double ReadDouble(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0d
            : Convert.ToDouble(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
}
