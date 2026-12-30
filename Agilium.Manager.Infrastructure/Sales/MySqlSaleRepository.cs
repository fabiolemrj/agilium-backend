using System.Globalization;
using Agilium.Manager.Application.Sales;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Sales;

public sealed class MySqlSaleRepository : ISaleRepository
{
    private const string SaleFromClause =
        "FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "LEFT JOIN cliente AS l ON l.IDCLIENTE = v.IDCLIENTE " +
        "LEFT JOIN pdv AS p ON p.IDPDV = c.IDPDV " +
        "LEFT JOIN turno AS t ON t.IDTURNO = c.IDTURNO " +
        "LEFT JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC " +
        "LEFT JOIN venda_cancel AS canc ON canc.IDVENDA = v.IDVENDA " +
        "LEFT JOIN ca_usuarios AS uc ON uc.ID_USUARIO = canc.IDUSUARIOCANCEL ";

    private const string SaleFilterClause =
        "WHERE c.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR v.STVENDA = @status) " +
        "AND (@emission IS NULL OR v.STEMISSAO = @emission) " +
        "AND (@documentType IS NULL OR v.TPDOC = @documentType) " +
        "AND (@fromDate IS NULL OR v.DTHRVENDA >= @fromDate) " +
        "AND (@toDate IS NULL OR v.DTHRVENDA < @toDate) " +
        "AND (@pattern IS NULL " +
        "OR CAST(v.SQVENDA AS CHAR) LIKE @pattern " +
        "OR CAST(v.NUNF AS CHAR) LIKE @pattern " +
        "OR DATE_FORMAT(v.DTHRVENDA, '%d/%m/%Y') LIKE @pattern " +
        "OR DATE_FORMAT(t.DTTURNO, '%d/%m/%Y') LIKE @pattern " +
        "OR p.DSPDV LIKE @pattern " +
        "OR f.NMFUNC LIKE @pattern " +
        "OR l.NMCLIENTE LIKE @pattern " +
        "OR v.NUCPFCNPJ LIKE @pattern " +
        "OR v.DSSERIE LIKE @pattern " +
        "OR EXISTS (SELECT 1 FROM venda_item AS vi " +
        "INNER JOIN produto AS pr ON pr.IDPRODUTO = vi.IDPRODUTO " +
        "WHERE vi.IDVENDA = v.IDVENDA AND pr.NMPRODUTO LIKE @pattern) " +
        "OR EXISTS (SELECT 1 FROM venda_moeda AS vm " +
        "INNER JOIN moeda AS m ON m.IDMOEDA = vm.IDMOEDA " +
        "WHERE vm.IDVENDA = v.IDVENDA AND m.DSMOEDA LIKE @pattern)) ";

    internal const string SelectPageSql =
        "SELECT v.IDVENDA, v.SQVENDA, v.DTHRVENDA, l.NMCLIENTE, v.NUCPFCNPJ, f.NMFUNC, p.DSPDV, " +
        "c.SQCAIXA, c.STCAIXA, t.NUTURNO, t.DTTURNO, v.STVENDA, " +
        "v.VLVENDA, v.VLACRES, v.VLDESC, v.VLTOTAL, " +
        "COALESCE((SELECT SUM(VI.VLTOTAL) FROM venda_item AS VI " +
        "WHERE VI.IDVENDA = v.IDVENDA AND VI.STITEM = 2), 0), " +
        "v.NUNF, v.DSSERIE, v.TPDOC, v.STEMISSAO, v.DSCHAVEACESSO, v.TPORIGEM, " +
        "uc.NOME, canc.DTHRCANCEL, canc.DSMOTIVO " +
        SaleFromClause +
        SaleFilterClause +
        "ORDER BY v.DTHRVENDA DESC, c.SQCAIXA DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) " +
        SaleFromClause +
        SaleFilterClause;

    internal const string SelectByIdSql =
        "SELECT v.IDVENDA, v.SQVENDA, v.DTHRVENDA, v.STVENDA, v.IDCLIENTE, l.NMCLIENTE, " +
        "v.NUCPFCNPJ, v.VLVENDA, v.VLACRES, v.VLDESC, v.VLTOTAL, " +
        "v.VLTOTIBPTFED, v.VLTOTIBPTEST, v.VLTOTIBPTMUN, v.VLTOTIBPTIMP, v.DSINFCOMPL, " +
        "v.TPORIGEM, v.TPDOC, v.STEMISSAO, v.NUNF, v.DSSERIE, v.DSCHAVEACESSO, " +
        "c.SQCAIXA, c.STCAIXA, c.DTHRABT, c.DTHRFECH, c.VLABT, c.VLFECH, " +
        "f.NMFUNC, p.DSPDV, t.NUTURNO, t.DTTURNO, " +
        "uc.NOME, canc.DTHRCANCEL, canc.DSMOTIVO, " +
        "COALESCE((SELECT SUM(VI.VLTOTAL) FROM venda_item AS VI " +
        "WHERE VI.IDVENDA = v.IDVENDA AND VI.STITEM = 2), 0) " +
        SaleFromClause +
        "WHERE v.IDVENDA = @saleId AND c.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectSaleExistsSql =
        "SELECT COUNT(*) FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "WHERE v.IDVENDA = @saleId";

    internal const string SelectItemsSql =
        "SELECT vi.IDVENDA_ITEM, vi.SQITEM, vi.IDPRODUTO, pr.CDPRODUTO, pr.NMPRODUTO, " +
        "vi.VLUNIT, vi.NUQTD, vi.VLITEM, vi.VLACRES, vi.VLDESC, vi.VLTOTAL, " +
        "vi.VLCUSTOMEDIO, vi.STITEM " +
        "FROM venda_item AS vi " +
        "INNER JOIN venda AS v ON v.IDVENDA = vi.IDVENDA " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "LEFT JOIN produto AS pr ON pr.IDPRODUTO = vi.IDPRODUTO " +
        "WHERE vi.IDVENDA = @saleId " +
        "AND (@pattern IS NULL OR pr.NMPRODUTO LIKE @pattern OR pr.CDPRODUTO LIKE @pattern) " +
        "ORDER BY vi.SQITEM, vi.IDVENDA_ITEM " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountItemsSql =
        "SELECT COUNT(*) FROM venda_item AS vi " +
        "INNER JOIN venda AS v ON v.IDVENDA = vi.IDVENDA " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "LEFT JOIN produto AS pr ON pr.IDPRODUTO = vi.IDPRODUTO " +
        "WHERE vi.IDVENDA = @saleId " +
        "AND (@pattern IS NULL OR pr.NMPRODUTO LIKE @pattern OR pr.CDPRODUTO LIKE @pattern)";

    internal const string SelectPaymentsSql =
        "SELECT vm.IDVENDA_MOEDA, vm.IDMOEDA, m.DSMOEDA, vm.IDVALE, vl.CDVALE, " +
        "vm.VLPAGO, vm.VLTROCO, vm.NUPARCELAS, vm.NSU " +
        "FROM venda_moeda AS vm " +
        "INNER JOIN venda AS v ON v.IDVENDA = vm.IDVENDA " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "LEFT JOIN moeda AS m ON m.IDMOEDA = vm.IDMOEDA " +
        "LEFT JOIN vale AS vl ON vl.IDVALE = vm.IDVALE " +
        "WHERE vm.IDVENDA = @saleId " +
        "ORDER BY vm.IDVENDA_MOEDA";

    internal const string SelectFiscalSql =
        "SELECT vf.TPDOC, vf.STDOCFISCAL, vf.DTHREMISSAO, v.NUNF, v.DSSERIE, v.DSCHAVEACESSO, " +
        "CASE WHEN vf.DSXML IS NOT NULL AND vf.DSXML <> '' THEN 1 ELSE 0 END " +
        "FROM venda_fiscal AS vf " +
        "INNER JOIN venda AS v ON v.IDVENDA = vf.IDVENDA " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "WHERE vf.IDVENDA = @saleId " +
        "ORDER BY vf.IDVENDAFISCAL DESC LIMIT 1";

    internal const string SelectReceiptSql =
        "SELECT ve.DSESPELHO " +
        "FROM venda_espelho AS ve " +
        "INNER JOIN venda AS v ON v.IDVENDA = ve.IDVENDA " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "WHERE ve.IDVENDA = @saleId LIMIT 1";

    internal const string SelectForUpdateSql =
        "SELECT v.STVENDA, c.STCAIXA " +
        "FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "WHERE v.IDVENDA = @saleId LIMIT 1 FOR UPDATE";

    internal const string SelectFiscalCountSql =
        "SELECT COUNT(*) FROM venda_fiscal WHERE IDVENDA = @saleId";

    internal const string CancelSaleSql =
        "UPDATE venda SET STVENDA = @cancelledStatus, STEMISSAO = @cancelledEmission " +
        "WHERE IDVENDA = @saleId";

    internal const string InsertCancelSql =
        "INSERT INTO venda_cancel (IDVENDACANCEL, IDVENDA, IDUSUARIOCANCEL, DTHRCANCEL, " +
        "DSMOTIVO, DSPROTOCOLO, DSXML) " +
        "VALUES (@cancelId, @saleId, @userId, NOW(), @reason, NULL, NULL)";

    internal const string ReactivateVouchersSql =
        "UPDATE vale SET STVALE = @activeVoucherStatus WHERE IDVALE IN " +
        "(SELECT COALESCE(IDVALE, 0) FROM venda_moeda WHERE IDVENDA = @saleId)";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int CashRegisterOpenStatus = 1;
    internal const int ActiveVoucherStatus = 1;
    internal const int ReturnedItemStatus = 2;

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

    public async Task<SalePage> GetPageAsync(
        long companyId,
        SaleQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        var from = query.From?.Date;
        var toExclusive = query.To?.Date.AddDays(1);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountSql;
        AddListParameters(countCommand, companyId, pattern, query, from, toExclusive);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddListParameters(pageCommand, companyId, pattern, query, from, toExclusive);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<SaleListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new SalePage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<SaleDetail?> GetByIdAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var total = ReadMoney(reader, 10);
        var returned = ReadMoney(reader, 33);
        return new SaleDetail(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            reader.IsDBNull(3) ? SaleStatus.Active : ReadInt32(reader, 3),
            ReadNullableInt64AsString(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            ReadMoney(reader, 7),
            ReadMoney(reader, 8),
            ReadMoney(reader, 9),
            total,
            returned,
            total - returned,
            ReadMoney(reader, 11),
            ReadMoney(reader, 12),
            ReadMoney(reader, 13),
            ReadMoney(reader, 14),
            ReadString(reader, 15),
            reader.IsDBNull(16) ? SaleOrigin.Direct : ReadInt32(reader, 16),
            reader.IsDBNull(17) ? 0 : ReadInt32(reader, 17),
            reader.IsDBNull(18) ? SaleEmissionStatus.NotIssued : ReadInt32(reader, 18),
            reader.IsDBNull(19) ? null : ReadInt32(reader, 19),
            ReadString(reader, 20),
            ReadString(reader, 21),
            reader.IsDBNull(22) ? null : ReadInt32(reader, 22),
            reader.IsDBNull(23) ? CashRegisterOpenStatus : ReadInt32(reader, 23),
            reader.IsDBNull(24) ? null : reader.GetDateTime(24),
            reader.IsDBNull(25) ? null : reader.GetDateTime(25),
            ReadOptionalMoney(reader, 26),
            ReadOptionalMoney(reader, 27),
            ReadString(reader, 28),
            ReadString(reader, 29),
            reader.IsDBNull(30) ? null : ReadInt32(reader, 30),
            reader.IsDBNull(31) ? null : reader.GetDateTime(31),
            ReadString(reader, 32),
            reader.IsDBNull(33) ? null : reader.GetDateTime(33),
            ReadString(reader, 34));
    }

    public async Task<SaleItemPage?> GetItemsAsync(
        long companyId,
        long saleId,
        SaleItemQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await SaleExistsAsync(connection, companyId, saleId, cancellationToken))
        {
            return null;
        }

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountItemsSql;
        countCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        countCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        countCommand.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectItemsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;
        var items = new List<SaleItem>(query.PageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader));
        }

        return new SaleItemPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<IReadOnlyList<SalePayment>?> GetPaymentsAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await SaleExistsAsync(connection, companyId, saleId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectPaymentsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        var payments = new List<SalePayment>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            payments.Add(new SalePayment(
                ReadInt64AsString(reader, 0),
                ReadNullableInt64AsString(reader, 1),
                ReadString(reader, 2),
                ReadNullableInt64AsString(reader, 3),
                ReadString(reader, 4),
                ReadMoney(reader, 5),
                ReadMoney(reader, 6),
                reader.IsDBNull(7) ? null : ReadInt32(reader, 7),
                ReadString(reader, 8)));
        }

        return payments;
    }

    public async Task<SaleFiscalInfo?> GetFiscalAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await SaleExistsAsync(connection, companyId, saleId, cancellationToken))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectFiscalSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new SaleFiscalInfo(null, null, null, null, null, null, false);
        }

        return new SaleFiscalInfo(
            reader.IsDBNull(0) ? null : ReadInt32(reader, 0),
            reader.IsDBNull(1) ? null : ReadInt32(reader, 1),
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            reader.IsDBNull(3) ? null : ReadInt32(reader, 3),
            ReadString(reader, 4),
            ReadString(reader, 5),
            !reader.IsDBNull(6) && ReadInt32(reader, 6) == 1);
    }

    public async Task<SaleReceiptResult> GetReceiptAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await SaleExistsAsync(connection, companyId, saleId, cancellationToken))
        {
            return new SaleReceiptResult(SaleReceiptOutcome.SaleNotFound);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = SelectReceiptSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null or DBNull)
        {
            return new SaleReceiptResult(SaleReceiptOutcome.ReceiptNotFound);
        }

        var text = Convert.ToString(result, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text)
            ? new SaleReceiptResult(SaleReceiptOutcome.ReceiptNotFound)
            : new SaleReceiptResult(SaleReceiptOutcome.Success, new SaleReceipt(text));
    }

    public async Task<SaleCancelResult> CancelAsync(
        long companyId,
        long saleId,
        long userId,
        string reason,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int status;
        int cashRegisterStatus;
        await using (var lockCommand = connection.CreateCommand())
        {
            lockCommand.Transaction = transaction;
            lockCommand.CommandText = SelectForUpdateSql;
            lockCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            lockCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await lockCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new SaleCancelResult(SaleCancelOutcome.NotFound);
            }

            status = reader.IsDBNull(0) ? SaleStatus.Cancelled : ReadInt32(reader, 0);
            cashRegisterStatus = reader.IsDBNull(1)
                ? CashRegisterOpenStatus
                : ReadInt32(reader, 1);
        }

        if (status != SaleStatus.Active)
        {
            return new SaleCancelResult(SaleCancelOutcome.NotActive);
        }

        if (cashRegisterStatus != CashRegisterOpenStatus)
        {
            return new SaleCancelResult(SaleCancelOutcome.CashRegisterClosed);
        }

        await using (var fiscalCommand = connection.CreateCommand())
        {
            fiscalCommand.Transaction = transaction;
            fiscalCommand.CommandText = SelectFiscalCountSql;
            fiscalCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            var fiscalRows = Convert.ToInt64(
                await fiscalCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (fiscalRows > 0)
            {
                return new SaleCancelResult(SaleCancelOutcome.FiscalDocumentPresent);
            }
        }

        await using (var cancelCommand = connection.CreateCommand())
        {
            cancelCommand.Transaction = transaction;
            cancelCommand.CommandText = CancelSaleSql;
            cancelCommand.Parameters.Add("@cancelledStatus", MySqlDbType.Int32).Value =
                SaleStatus.Cancelled;
            cancelCommand.Parameters.Add("@cancelledEmission", MySqlDbType.Int32).Value =
                SaleEmissionStatus.Cancelled;
            cancelCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await cancelCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var cancelId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertCancelSql;
            insertCommand.Parameters.Add("@cancelId", MySqlDbType.Int64).Value = cancelId;
            insertCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            insertCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            insertCommand.Parameters.Add("@reason", MySqlDbType.VarChar).Value = reason;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var voucherCommand = connection.CreateCommand())
        {
            voucherCommand.Transaction = transaction;
            voucherCommand.CommandText = ReactivateVouchersSql;
            voucherCommand.Parameters.Add("@activeVoucherStatus", MySqlDbType.Int32).Value =
                ActiveVoucherStatus;
            voucherCommand.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
            await voucherCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new SaleCancelResult(SaleCancelOutcome.Success);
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

    private static async Task<bool> SaleExistsAsync(
        MySqlConnection connection,
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectSaleExistsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@saleId", MySqlDbType.Int64).Value = saleId;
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

    private static SaleListItem ReadListItem(MySqlDataReader reader)
    {
        var total = ReadMoney(reader, 15);
        var returned = ReadMoney(reader, 16);
        return new SaleListItem(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            ReadString(reader, 3),
            ReadString(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            reader.IsDBNull(7) ? null : ReadInt32(reader, 7),
            reader.IsDBNull(8) ? CashRegisterOpenStatus : ReadInt32(reader, 8),
            reader.IsDBNull(9) ? null : ReadInt32(reader, 9),
            reader.IsDBNull(10) ? null : reader.GetDateTime(10),
            reader.IsDBNull(11) ? SaleStatus.Active : ReadInt32(reader, 11),
            ReadMoney(reader, 12),
            ReadMoney(reader, 13),
            ReadMoney(reader, 14),
            total,
            returned,
            total - returned,
            reader.IsDBNull(17) ? null : ReadInt32(reader, 17),
            ReadString(reader, 18),
            reader.IsDBNull(19) ? 0 : ReadInt32(reader, 19),
            reader.IsDBNull(20) ? SaleEmissionStatus.NotIssued : ReadInt32(reader, 20),
            ReadString(reader, 21),
            reader.IsDBNull(22) ? SaleOrigin.Direct : ReadInt32(reader, 22),
            ReadString(reader, 23),
            reader.IsDBNull(24) ? null : reader.GetDateTime(24),
            ReadString(reader, 25));
    }

    private static SaleItem ReadItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
            ReadNullableInt64AsString(reader, 2),
            ReadString(reader, 3),
            ReadString(reader, 4),
            ReadMoney(reader, 5),
            ReadMoney(reader, 6),
            ReadMoney(reader, 7),
            ReadMoney(reader, 8),
            ReadMoney(reader, 9),
            ReadMoney(reader, 10),
            ReadOptionalMoney(reader, 11),
            reader.IsDBNull(12) ? SaleItemStatus.Active : ReadInt32(reader, 12));

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        SaleQuery query,
        DateTime? from,
        DateTime? toExclusive)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@emission", MySqlDbType.Int32).Value =
            query.EmissionStatus is null ? DBNull.Value : query.EmissionStatus.Value;
        command.Parameters.Add("@documentType", MySqlDbType.Int32).Value =
            query.DocumentType is null ? DBNull.Value : query.DocumentType.Value;
        command.Parameters.Add("@fromDate", MySqlDbType.DateTime).Value =
            from is null ? DBNull.Value : from.Value;
        command.Parameters.Add("@toDate", MySqlDbType.DateTime).Value =
            toExclusive is null ? DBNull.Value : toExclusive.Value;
    }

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

    private static decimal ReadMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static decimal? ReadOptionalMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
}
