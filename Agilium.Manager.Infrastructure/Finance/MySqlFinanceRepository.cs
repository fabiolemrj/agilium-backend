using System.Globalization;
using Agilium.Manager.Application.Finance;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Finance;

public sealed class MySqlFinanceRepository : IFinanceRepository
{
    internal const string PayableTotalExpression =
        "(COALESCE(c.VLCONTA, 0) + COALESCE(c.VLACRESC, 0) - COALESCE(c.VLDESC, 0))";

    internal const string ReceivableTotalExpression =
        "(COALESCE(c.VLCONTA, 0) + COALESCE(c.VLACRES, 0) - COALESCE(c.VLDESC, 0))";

    internal const string PayableSource =
        "FROM contas_pagar AS c " +
        "INNER JOIN fornecedor AS f ON f.IDFORN = c.IDFORNEC " +
        "LEFT JOIN planoconta AS p ON p.IDCONTA = c.IDCONTA " +
        "INNER JOIN categ_financ AS g ON g.idcateg = c.IDCATEG_FINANC ";

    internal const string ReceivableSource =
        "FROM contas_receber AS c " +
        "INNER JOIN cliente AS k ON k.IDCLIENTE = c.IDCLIENTE " +
        "LEFT JOIN planoconta AS p ON p.IDCONTA = c.IDCONTA " +
        "INNER JOIN categ_financ AS g ON g.idcateg = c.IDCATEG_FINANC ";

    internal static string TotalInstallmentsSql(
        string table,
        string parentColumn,
        string idColumn) =>
        "(SELECT COUNT(*) FROM " + table + " AS x WHERE x." + parentColumn + " = " +
        "COALESCE(c." + parentColumn + ", c." + idColumn + "))";

    internal static readonly string PayableSelectSql =
        "SELECT c.IDCONTAPAG, c.DTVENC, c.DTPAG, f.NMFANTASIA, c.DESCR, c.PARCINI, " +
        TotalInstallmentsSql("contas_pagar", "IDCONTAPAI", "IDCONTAPAG") + " AS TOTPARC, " +
        "c.VLCONTA, c.VLDESC, c.VLACRESC, " +
        PayableTotalExpression + " AS VLTOTAL, p.DSCONTA, g.NMCATEG, c.STCONTA, c.TPCONTA, c.DTCAD, c.IDCONTAPAI " +
        PayableSource + BuildWhere("f.NMFANTASIA") +
        " ORDER BY c.DTVENC DESC, f.NMFANTASIA, c.PARCINI, c.IDCONTAPAG DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal static readonly string PayableCountSql =
        "SELECT COUNT(*) " + PayableSource + BuildWhere("f.NMFANTASIA");

    internal static readonly string PayableSummarySql = BuildSummarySql(
        PayableTotalExpression,
        PayableSource,
        "f.NMFANTASIA");

    internal static readonly string ReceivableSelectSql =
        "SELECT c.IDCONTAREC, c.DTVENC, c.DTPAG, k.NMCLIENTE, c.DESCR, c.PARCINI, " +
        TotalInstallmentsSql("contas_receber", "IDCONTAPAI", "IDCONTAREC") + " AS TOTPARC, " +
        "c.VLCONTA, c.VLDESC, c.VLACRES, " +
        ReceivableTotalExpression + " AS VLTOTAL, p.DSCONTA, g.NMCATEG, c.STCONTA, c.TPCONTA, c.DTCAD, c.IDCONTAPAI " +
        ReceivableSource + BuildWhere("k.NMCLIENTE") +
        " ORDER BY c.DTVENC DESC, k.NMCLIENTE, c.PARCINI, c.IDCONTAREC DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal static readonly string ReceivableCountSql =
        "SELECT COUNT(*) " + ReceivableSource + BuildWhere("k.NMCLIENTE");

    internal static readonly string ReceivableSummarySql = BuildSummarySql(
        ReceivableTotalExpression,
        ReceivableSource,
        "k.NMCLIENTE");

    internal const string UuidSql = "SELECT UUID_SHORT()";

    internal const string PayableDetailsSql =
        "SELECT IDCONTAPAG, IDCONTAPAI, IDFORNEC, DESCR, VLCONTA, VLDESC, VLACRESC, " +
        "IDCONTA, IDCATEG_FINANC, OBS, NUMNF, DTNF, DTVENC, DTPAG, PARCINI, STCONTA, TPCONTA, IDEMPRESA " +
        "FROM contas_pagar WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string ReceivableDetailsSql =
        "SELECT IDCONTAREC, IDCONTAPAI, IDCLIENTE, DESCR, VLCONTA, VLDESC, VLACRES, " +
        "IDCONTA, IDCATEG_FINANC, OBS, NUMNF, DTNF, DTVENC, DTPAG, PARCINI, STCONTA, TPCONTA, IDEMPRESA " +
        "FROM contas_receber WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string PayableInsertSql =
        "INSERT INTO contas_pagar (IDCONTAPAG, IDCONTAPAI, IDEMPRESA, IDFORNEC, VLCONTA, VLDESC, VLACRESC, " +
        "DESCR, IDCATEG_FINANC, IDCONTA, TPCONTA, OBS, NUMNF, DTNF, DTCAD, IDUSUARIO, STCONTA, PARCINI, DTVENC) " +
        "VALUES (@id, @id, @companyId, @partyId, @baseAmount, @discountAmount, @additionAmount, " +
        "@description, @categoryId, @accountPlanId, @kind, @notes, @invoiceNumber, @invoiceDate, CURDATE(), " +
        "@userId, 1, 1, @dueDate)";

    internal const string ReceivableInsertSql =
        "INSERT INTO contas_receber (IDCONTAREC, IDCONTAPAI, IDEMPRESA, IDCLIENTE, VLCONTA, VLDESC, VLACRES, " +
        "DESCR, IDCATEG_FINANC, IDCONTA, TPCONTA, OBS, NUMNF, DTNF, DTCAD, IDUSUARIO, STCONTA, PARCINI, DTVENC) " +
        "VALUES (@id, @id, @companyId, @partyId, @baseAmount, @discountAmount, @additionAmount, " +
        "@description, @categoryId, @accountPlanId, @kind, @notes, @invoiceNumber, @invoiceDate, CURDATE(), " +
        "@userId, 1, 1, @dueDate)";

    internal const string PayableUpdateSql =
        "UPDATE contas_pagar SET IDFORNEC = @partyId, DESCR = @description, VLCONTA = @baseAmount, " +
        "VLDESC = @discountAmount, VLACRESC = @additionAmount, IDCATEG_FINANC = @categoryId, " +
        "IDCONTA = @accountPlanId, TPCONTA = @kind, OBS = @notes, NUMNF = @invoiceNumber, " +
        "DTNF = @invoiceDate, DTVENC = @dueDate WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId";

    internal const string ReceivableUpdateSql =
        "UPDATE contas_receber SET IDCLIENTE = @partyId, DESCR = @description, VLCONTA = @baseAmount, " +
        "VLDESC = @discountAmount, VLACRES = @additionAmount, IDCATEG_FINANC = @categoryId, " +
        "IDCONTA = @accountPlanId, TPCONTA = @kind, OBS = @notes, NUMNF = @invoiceNumber, " +
        "DTNF = @invoiceDate, DTVENC = @dueDate WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId";

    internal const string PayableStatusSql =
        "SELECT STCONTA FROM contas_pagar WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string ReceivableStatusSql =
        "SELECT STCONTA FROM contas_receber WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string PayableDeleteSql =
        "DELETE FROM contas_pagar WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId";

    internal const string ReceivableDeleteSql =
        "DELETE FROM contas_receber WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId";

    internal const string SupplierExistsSql =
        "SELECT 1 FROM fornecedor WHERE IDFORN = @id LIMIT 1";

    internal const string CustomerExistsSql =
        "SELECT 1 FROM cliente WHERE IDCLIENTE = @id LIMIT 1";

    internal const string CategoryExistsSql =
        "SELECT 1 FROM categ_financ WHERE IDCATEG = @id LIMIT 1";

    internal const string AccountPlanExistsSql =
        "SELECT 1 FROM planoconta WHERE IDCONTA = @id LIMIT 1";

    internal const string SuppliersSql =
        "SELECT IDFORN, NMFANTASIA FROM fornecedor ORDER BY NMFANTASIA, IDFORN";

    internal const string CustomersSql =
        "SELECT IDCLIENTE, NMCLIENTE FROM cliente WHERE STCLIENTE = 1 " +
        "ORDER BY NMCLIENTE, IDCLIENTE";

    internal const string CategoriesSql =
        "SELECT IDCATEG, NMCATEG FROM categ_financ ORDER BY NMCATEG, IDCATEG";

    internal const string AccountPlansSql =
        "SELECT IDCONTA, CONCAT(COALESCE(CDCONTA, ''), ' - ', COALESCE(DSCONTA, '')) AS PLANOCONTA " +
        "FROM planoconta ORDER BY CDCONTA, IDCONTA";

    internal const string PayableConsolidationSql =
        "SELECT IDCONTA, DESCR, VLCONTA, VLDESC, VLACRESC, STCONTA, IDLANC " +
        "FROM contas_pagar WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string ReceivableConsolidationSql =
        "SELECT IDCONTA, DESCR, VLCONTA, VLDESC, VLACRES, STCONTA, IDLANC " +
        "FROM contas_receber WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string AccountingEntryInsertSql =
        "INSERT INTO planoconta_lanc (IDLANC, IDCONTA, DTCAD, DTREF, NUANOMESREF, DSLANC, VLLANC, TPLANC, STLANC) " +
        "VALUES (@lancId, @accountId, CURDATE(), CURDATE(), @yearMonth, @description, @amount, @entryKind, 1)";

    internal const string AccountingEntryDeleteSql =
        "DELETE FROM planoconta_lanc WHERE IDLANC = @lancId";

    internal const string PayableConsolidateSql =
        "UPDATE contas_pagar SET DTPAG = CURDATE(), STCONTA = 2, IDLANC = @lancId " +
        "WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId";

    internal const string ReceivableConsolidateSql =
        "UPDATE contas_receber SET DTPAG = CURDATE(), STCONTA = 2, IDLANC = @lancId " +
        "WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId";

    internal const string PayableReopenSql =
        "UPDATE contas_pagar SET DTPAG = NULL, STCONTA = 1, IDLANC = NULL " +
        "WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId";

    internal const string ReceivableReopenSql =
        "UPDATE contas_receber SET DTPAG = NULL, STCONTA = 1, IDLANC = NULL " +
        "WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId";

    internal const string AccountCodeSql =
        "SELECT CDCONTA FROM planoconta WHERE IDCONTA = @accountId LIMIT 1";

    internal const string AccountTreeSql =
        "SELECT IDCONTA FROM planoconta WHERE CDCONTA LIKE @pattern";

    internal const string AccountBalanceSql =
        "SELECT COALESCE(SUM(CASE WHEN PC.TPCONTA = PCL.TPLANC THEN PCL.VLLANC ELSE (PCL.VLLANC * -1) END), 0) " +
        "FROM planoconta_lanc AS PCL INNER JOIN planoconta AS PC ON PCL.IDCONTA = PC.IDCONTA " +
        "WHERE PCL.IDCONTA = @accountId";

    internal const string BalanceExistsSql =
        "SELECT COUNT(*) FROM planoconta_saldo WHERE IDCONTA = @accountId";

    internal const string BalanceUpdateSql =
        "UPDATE planoconta_saldo SET VLSALDO = @balance, NUANOMESREF = @yearMonth, DTHRATU = NOW() " +
        "WHERE IDCONTA = @accountId";

    internal const string BalanceInsertSql =
        "INSERT INTO planoconta_saldo (IDSALDO, IDCONTA, DTHRATU, NUANOMESREF, VLSALDO) " +
        "VALUES (UUID_SHORT(), @accountId, NOW(), @yearMonth, @balance)";

    internal const string PayableInstallmentSourceSql =
        "SELECT IDCONTAPAG, IDCONTAPAI, IDEMPRESA, IDFORNEC, VLCONTA, VLDESC, VLACRESC, DESCR, " +
        "IDCATEG_FINANC, IDCONTA, TPCONTA, OBS, NUMNF, DTNF, DTVENC, STCONTA " +
        "FROM contas_pagar WHERE IDCONTAPAG = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string ReceivableInstallmentSourceSql =
        "SELECT IDCONTAREC, IDCONTAPAI, IDEMPRESA, IDCLIENTE, VLCONTA, VLDESC, VLACRES, DESCR, " +
        "IDCATEG_FINANC, IDCONTA, TPCONTA, OBS, NUMNF, DTNF, DTVENC, STCONTA " +
        "FROM contas_receber WHERE IDCONTAREC = @id AND IDEMPRESA = @companyId LIMIT 1";

    internal const string PayableGroupSizeSql =
        "SELECT COUNT(*) FROM contas_pagar WHERE IDCONTAPAI = @id AND IDEMPRESA = @companyId";

    internal const string ReceivableGroupSizeSql =
        "SELECT COUNT(*) FROM contas_receber WHERE IDCONTAPAI = @id AND IDEMPRESA = @companyId";

    internal const string PayableGroupLockedSql =
        "SELECT COUNT(*) FROM contas_pagar WHERE IDCONTAPAI = @id AND STCONTA = 2 " +
        "AND IDEMPRESA = @companyId";

    internal const string ReceivableGroupLockedSql =
        "SELECT COUNT(*) FROM contas_receber WHERE IDCONTAPAI = @id AND STCONTA = 2 " +
        "AND IDEMPRESA = @companyId";

    internal const string PayableInstallmentInsertSql =
        "INSERT INTO contas_pagar (IDCONTAPAG, IDCONTAPAI, IDEMPRESA, IDFORNEC, VLCONTA, VLDESC, VLACRESC, " +
        "DESCR, IDCATEG_FINANC, IDCONTA, TPCONTA, OBS, NUMNF, DTNF, DTCAD, IDUSUARIO, STCONTA, PARCINI, DTVENC) " +
        "VALUES (@id, @parentId, @companyId, @partyId, @baseAmount, @discountAmount, @additionAmount, " +
        "@description, @categoryId, @accountPlanId, @kind, @notes, @invoiceNumber, @invoiceDate, NOW(), " +
        "@userId, @status, @installment, @dueDate)";

    internal const string ReceivableInstallmentInsertSql =
        "INSERT INTO contas_receber (IDCONTAREC, IDCONTAPAI, IDEMPRESA, IDCLIENTE, VLCONTA, VLDESC, VLACRES, " +
        "DESCR, IDCATEG_FINANC, IDCONTA, TPCONTA, OBS, NUMNF, DTNF, DTCAD, IDUSUARIO, STCONTA, PARCINI, DTVENC) " +
        "VALUES (@id, @parentId, @companyId, @partyId, @baseAmount, @discountAmount, @additionAmount, " +
        "@description, @categoryId, @accountPlanId, @kind, @notes, @invoiceNumber, @invoiceDate, NOW(), " +
        "@userId, @status, @installment, @dueDate)";

    private readonly string _connectionString;

    public MySqlFinanceRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public Task<FinancePage> GetPayablesAsync(
        long companyId,
        FinanceQuery query,
        CancellationToken cancellationToken) =>
        GetPageAsync(companyId, query, isPayable: true, cancellationToken);

    public Task<FinancePage> GetReceivablesAsync(
        long companyId,
        FinanceQuery query,
        CancellationToken cancellationToken) =>
        GetPageAsync(companyId, query, isPayable: false, cancellationToken);

    public async Task<FinanceEntryDetails?> GetDetailsAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = kind == FinanceKind.Payable ? PayableDetailsSql : ReceivableDetailsSql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadDetails(reader) : null;
    }

    public async Task<FinanceLookups> GetLookupsAsync(
        FinanceKind kind,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var partiesSql = kind == FinanceKind.Payable ? SuppliersSql : CustomersSql;
        return new FinanceLookups(
            await ReadLookupAsync(connection, partiesSql, cancellationToken),
            await ReadLookupAsync(connection, CategoriesSql, cancellationToken),
            await ReadLookupAsync(connection, AccountPlansSql, cancellationToken));
    }

    public async Task<FinanceWriteResult> CreateAsync(
        FinanceKind kind,
        FinanceEntryInput input,
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var validation = await ValidateReferencesAsync(connection, kind, input, cancellationToken);
        if (validation != FinanceWriteOutcome.Success)
        {
            return new FinanceWriteResult(validation, null);
        }

        long newId;
        await using (var idCommand = connection.CreateCommand())
        {
            idCommand.CommandText = UuidSql;
            newId = Convert.ToInt64(
                await idCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
        }

        await using var insertCommand = connection.CreateCommand();
        insertCommand.CommandText = kind == FinanceKind.Payable ? PayableInsertSql : ReceivableInsertSql;
        insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = newId;
        insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        insertCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        AddWriteParameters(insertCommand, input);
        await insertCommand.ExecuteNonQueryAsync(cancellationToken);

        return new FinanceWriteResult(
            FinanceWriteOutcome.Success,
            newId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinanceWriteResult> UpdateAsync(
        FinanceKind kind,
        long companyId,
        long id,
        FinanceEntryInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var status = await ReadStatusAsync(connection, kind, id, companyId, cancellationToken);
        if (status is null)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.NotFound, null);
        }

        if (status == 2)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.Consolidated, null);
        }

        var validation = await ValidateReferencesAsync(connection, kind, input, cancellationToken);
        if (validation != FinanceWriteOutcome.Success)
        {
            return new FinanceWriteResult(validation, null);
        }

        await using var updateCommand = connection.CreateCommand();
        updateCommand.CommandText = kind == FinanceKind.Payable ? PayableUpdateSql : ReceivableUpdateSql;
        updateCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        AddWriteParameters(updateCommand, input);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);

        return new FinanceWriteResult(
            FinanceWriteOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinanceWriteResult> DeleteAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var status = await ReadStatusAsync(connection, kind, id, companyId, cancellationToken);
        if (status is null)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.NotFound, null);
        }

        if (status == 2)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.Consolidated, null);
        }

        await using var deleteCommand = connection.CreateCommand();
        deleteCommand.CommandText = kind == FinanceKind.Payable ? PayableDeleteSql : ReceivableDeleteSql;
        deleteCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        deleteCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await deleteCommand.ExecuteNonQueryAsync(cancellationToken);

        return new FinanceWriteResult(
            FinanceWriteOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinanceWriteResult> ConsolidateAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var row = await ReadConsolidationRowAsync(
            connection,
            transaction,
            kind,
            companyId,
            id,
            cancellationToken);
        if (row is null)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.NotFound, null);
        }

        if (row.Status == 2)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.AlreadyConsolidated, null);
        }

        long? accountingEntryId = null;
        if (row.AccountPlanId is > 0)
        {
            var lancId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = AccountingEntryInsertSql;
            insertCommand.Parameters.Add("@lancId", MySqlDbType.Int64).Value = lancId;
            insertCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = row.AccountPlanId.Value;
            insertCommand.Parameters.Add("@yearMonth", MySqlDbType.Int32).Value = YearMonth(DateTime.Today);
            insertCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = Truncate(row.Description, 500);
            insertCommand.Parameters.Add("@amount", MySqlDbType.Double).Value = (double)row.TotalAmount;
            insertCommand.Parameters.Add("@entryKind", MySqlDbType.Int32).Value =
                kind == FinanceKind.Payable ? 1 : 2;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            accountingEntryId = lancId;
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = kind == FinanceKind.Payable
                ? PayableConsolidateSql
                : ReceivableConsolidateSql;
            updateCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            updateCommand.Parameters.Add("@lancId", MySqlDbType.Int64).Value =
                accountingEntryId is null ? DBNull.Value : accountingEntryId.Value;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (row.AccountPlanId is > 0)
        {
            await RecalculateBalancesAsync(
                connection,
                transaction,
                row.AccountPlanId.Value,
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new FinanceWriteResult(
            FinanceWriteOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture),
            DateOnly.FromDateTime(DateTime.Today),
            accountingEntryId?.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinanceWriteResult> ReopenAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var row = await ReadConsolidationRowAsync(
            connection,
            transaction,
            kind,
            companyId,
            id,
            cancellationToken);
        if (row is null)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.NotFound, null);
        }

        if (row.Status != 2)
        {
            return new FinanceWriteResult(FinanceWriteOutcome.NotConsolidated, null);
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = kind == FinanceKind.Payable
                ? PayableReopenSql
                : ReceivableReopenSql;
            updateCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (row.AccountingEntryId is > 0)
        {
            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = AccountingEntryDeleteSql;
            deleteCommand.Parameters.Add("@lancId", MySqlDbType.Int64).Value =
                row.AccountingEntryId.Value;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (row.AccountPlanId is > 0)
        {
            await RecalculateBalancesAsync(
                connection,
                transaction,
                row.AccountPlanId.Value,
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new FinanceWriteResult(
            FinanceWriteOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<FinanceInstallmentResult> CreateInstallmentsAsync(
        FinanceKind kind,
        long companyId,
        long id,
        int installments,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var source = await ReadInstallmentSourceAsync(
            connection,
            transaction,
            kind,
            companyId,
            id,
            cancellationToken);
        if (source is null)
        {
            return new FinanceInstallmentResult(FinanceWriteOutcome.NotFound, null, 0, 0);
        }

        if (source.Id != source.ParentId)
        {
            return new FinanceInstallmentResult(FinanceWriteOutcome.InstallmentNotRoot, null, 0, 0);
        }

        var locked = await ScalarCountAsync(
            connection,
            transaction,
            kind == FinanceKind.Payable ? PayableGroupLockedSql : ReceivableGroupLockedSql,
            companyId,
            id,
            cancellationToken);
        if (locked > 0)
        {
            return new FinanceInstallmentResult(FinanceWriteOutcome.InstallmentLocked, null, 0, 0);
        }

        var groupSize = await ScalarCountAsync(
            connection,
            transaction,
            kind == FinanceKind.Payable ? PayableGroupSizeSql : ReceivableGroupSizeSql,
            companyId,
            id,
            cancellationToken);

        for (var index = 1; index <= installments; index++)
        {
            var newId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = kind == FinanceKind.Payable
                ? PayableInstallmentInsertSql
                : ReceivableInstallmentInsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = newId;
            insertCommand.Parameters.Add("@parentId", MySqlDbType.Int64).Value = source.ParentId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value =
                source.CompanyId is null ? DBNull.Value : source.CompanyId.Value;
            insertCommand.Parameters.Add("@partyId", MySqlDbType.Int64).Value = source.PartyId;
            insertCommand.Parameters.Add("@baseAmount", MySqlDbType.Double).Value = (double)source.BaseAmount;
            insertCommand.Parameters.Add("@discountAmount", MySqlDbType.Double).Value = (double)source.DiscountAmount;
            insertCommand.Parameters.Add("@additionAmount", MySqlDbType.Double).Value = (double)source.AdditionAmount;
            insertCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = source.Description;
            insertCommand.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = source.CategoryId;
            insertCommand.Parameters.Add("@accountPlanId", MySqlDbType.Int64).Value =
                source.AccountPlanId is null ? DBNull.Value : source.AccountPlanId.Value;
            insertCommand.Parameters.Add("@kind", MySqlDbType.Int32).Value = source.Kind;
            insertCommand.Parameters.Add("@notes", MySqlDbType.VarChar).Value =
                source.Notes ?? (object)DBNull.Value;
            insertCommand.Parameters.Add("@invoiceNumber", MySqlDbType.VarChar).Value =
                source.InvoiceNumber ?? (object)DBNull.Value;
            insertCommand.Parameters.Add("@invoiceDate", MySqlDbType.Date).Value =
                source.InvoiceDate is null ? DBNull.Value : source.InvoiceDate.Value.ToDateTime(TimeOnly.MinValue);
            insertCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = source.Status;
            insertCommand.Parameters.Add("@installment", MySqlDbType.Int32).Value = groupSize + index;
            insertCommand.Parameters.Add("@dueDate", MySqlDbType.Date).Value =
                source.DueDate is null
                    ? DBNull.Value
                    : source.DueDate.Value.AddMonths(index).ToDateTime(TimeOnly.MinValue);
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new FinanceInstallmentResult(
            FinanceWriteOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture),
            installments,
            groupSize + installments);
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

    internal static string MapStatus(int? value) => value switch
    {
        1 => "pending",
        2 => "consolidated",
        _ => "unknown"
    };

    internal static string MapKind(int? value) => value switch
    {
        1 => "eventual",
        2 => "fixed",
        _ => "unknown"
    };

    private static string BuildWhere(string partyColumn) =>
        "WHERE c.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR c.STCONTA = @status) " +
        "AND (@pattern IS NULL OR c.DESCR LIKE @pattern OR " + partyColumn + " LIKE @pattern " +
        "OR p.DSCONTA LIKE @pattern OR g.NMCATEG LIKE @pattern) " +
        "AND (@dueFrom IS NULL OR c.DTVENC >= @dueFrom) " +
        "AND (@dueTo IS NULL OR c.DTVENC <= @dueTo) " +
        "AND (@paymentFrom IS NULL OR c.DTPAG >= @paymentFrom) " +
        "AND (@paymentTo IS NULL OR c.DTPAG <= @paymentTo)";

    private static string BuildSummarySql(
        string totalExpression,
        string source,
        string partyColumn) =>
        "SELECT COALESCE(SUM(x.VLTOTAL), 0), " +
        "COALESCE(SUM(CASE WHEN x.DTPAG IS NULL AND x.DTVENC < CURDATE() THEN x.VLTOTAL ELSE 0 END), 0), " +
        "COALESCE(SUM(CASE WHEN x.DTPAG IS NULL AND x.DTVENC = CURDATE() THEN x.VLTOTAL ELSE 0 END), 0), " +
        "COALESCE(SUM(CASE WHEN x.DTPAG IS NOT NULL THEN x.VLTOTAL ELSE 0 END), 0) " +
        "FROM (SELECT " + totalExpression + " AS VLTOTAL, c.DTPAG, c.DTVENC " +
        source + BuildWhere(partyColumn) + ") AS x";

    private async Task<FinancePage> GetPageAsync(
        long companyId,
        FinanceQuery query,
        bool isPayable,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var selectSql = isPayable ? PayableSelectSql : ReceivableSelectSql;
        var countSql = isPayable ? PayableCountSql : ReceivableCountSql;
        var summarySql = isPayable ? PayableSummarySql : ReceivableSummarySql;

        long totalCount;
        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.CommandText = countSql;
            AddFilterParameters(countCommand, companyId, pattern, query);
            totalCount = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
        }

        FinanceSummary summary;
        await using (var summaryCommand = connection.CreateCommand())
        {
            summaryCommand.CommandText = summarySql;
            AddFilterParameters(summaryCommand, companyId, pattern, query);
            await using var reader = await summaryCommand.ExecuteReaderAsync(cancellationToken);
            summary = await reader.ReadAsync(cancellationToken)
                ? new FinanceSummary(
                    ReadMoney(reader, 0),
                    ReadMoney(reader, 1),
                    ReadMoney(reader, 2),
                    ReadMoney(reader, 3))
                : new FinanceSummary(0, 0, 0, 0);
        }

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = selectSql;
        AddFilterParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<FinanceEntry>(query.PageSize);
        await using var pageReader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await pageReader.ReadAsync(cancellationToken))
        {
            items.Add(ReadEntry(pageReader));
        }

        return new FinancePage(items, query.Page, query.PageSize, totalCount, summary);
    }

    private static FinanceEntryDetails ReadDetails(MySqlDataReader reader)
    {
        var id = reader.GetInt64(0).ToString(CultureInfo.InvariantCulture);
        var parentId = reader.IsDBNull(1)
            ? null
            : reader.GetInt64(1).ToString(CultureInfo.InvariantCulture);
        var partyId = reader.GetInt64(2).ToString(CultureInfo.InvariantCulture);
        var description = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
        var baseAmount = ReadMoney(reader, 4);
        var discountAmount = ReadMoney(reader, 5);
        var additionAmount = ReadMoney(reader, 6);
        var accountPlanId = reader.IsDBNull(7)
            ? null
            : reader.GetInt64(7).ToString(CultureInfo.InvariantCulture);
        var categoryId = reader.IsDBNull(8)
            ? null
            : reader.GetInt64(8).ToString(CultureInfo.InvariantCulture);
        var notes = reader.IsDBNull(9) ? null : reader.GetString(9);
        var invoiceNumber = reader.IsDBNull(10) ? null : reader.GetString(10);
        var invoiceDate = ReadDate(reader, 11);
        var dueDate = ReadDate(reader, 12);
        var paymentDate = ReadDate(reader, 13);
        var installment = reader.IsDBNull(14) ? 0 : Convert.ToInt32(reader.GetValue(14), CultureInfo.InvariantCulture);
        var status = MapStatus(ReadInt32(reader, 15));
        var kind = MapKind(ReadInt32(reader, 16));
        var companyId = reader.IsDBNull(17)
            ? null
            : reader.GetInt64(17).ToString(CultureInfo.InvariantCulture);

        return new FinanceEntryDetails(
            id,
            parentId,
            partyId,
            description,
            baseAmount,
            discountAmount,
            additionAmount,
            Math.Round(baseAmount + additionAmount - discountAmount, 2, MidpointRounding.AwayFromZero),
            accountPlanId,
            categoryId,
            notes,
            invoiceNumber,
            invoiceDate,
            dueDate,
            paymentDate,
            installment,
            status,
            kind,
            companyId);
    }

    private static async Task<IReadOnlyList<FinanceLookupItem>> ReadLookupAsync(
        MySqlConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        var items = new List<FinanceLookupItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = reader.GetInt64(0).ToString(CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            items.Add(new FinanceLookupItem(id, name));
        }

        return items;
    }

    private static async Task<int?> ReadStatusAsync(
        MySqlConnection connection,
        FinanceKind kind,
        long id,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = kind == FinanceKind.Payable ? PayableStatusSql : ReceivableStatusSql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull
            ? null
            : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    private static async Task<FinanceWriteOutcome> ValidateReferencesAsync(
        MySqlConnection connection,
        FinanceKind kind,
        FinanceEntryInput input,
        CancellationToken cancellationToken)
    {
        var partySql = kind == FinanceKind.Payable ? SupplierExistsSql : CustomerExistsSql;
        if (!await ExistsAsync(connection, partySql, input.PartyId, cancellationToken))
        {
            return FinanceWriteOutcome.InvalidParty;
        }

        if (!await ExistsAsync(connection, CategoryExistsSql, input.CategoryId, cancellationToken))
        {
            return FinanceWriteOutcome.InvalidCategory;
        }

        if (input.AccountPlanId is long accountPlanId
            && !await ExistsAsync(connection, AccountPlanExistsSql, accountPlanId, cancellationToken))
        {
            return FinanceWriteOutcome.InvalidAccountPlan;
        }

        return FinanceWriteOutcome.Success;
    }

    private static async Task<bool> ExistsAsync(
        MySqlConnection connection,
        string sql,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is not null and not DBNull;
    }

    private static async Task<ConsolidationRow?> ReadConsolidationRowAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = kind == FinanceKind.Payable
            ? PayableConsolidationSql
            : ReceivableConsolidationSql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ConsolidationRow(
            reader.IsDBNull(0) ? null : reader.GetInt64(0),
            reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
            ReadMoney(reader, 2) - ReadMoney(reader, 3) + ReadMoney(reader, 4),
            ReadInt32(reader, 5),
            reader.IsDBNull(6) ? null : reader.GetInt64(6));
    }

    private static async Task<InstallmentSource?> ReadInstallmentSourceAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = kind == FinanceKind.Payable
            ? PayableInstallmentSourceSql
            : ReceivableInstallmentSourceSql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new InstallmentSource(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.IsDBNull(2) ? null : reader.GetInt64(2),
            reader.GetInt64(3),
            ReadMoney(reader, 4),
            ReadMoney(reader, 5),
            ReadMoney(reader, 6),
            reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
            reader.GetInt64(8),
            reader.IsDBNull(9) ? null : reader.GetInt64(9),
            ReadInt32(reader, 10) ?? 1,
            reader.IsDBNull(11) ? null : reader.GetString(11),
            reader.IsDBNull(12) ? null : reader.GetString(12),
            ReadDate(reader, 13),
            ReadDate(reader, 14),
            ReadInt32(reader, 15) ?? 1);
    }

    private static async Task<long> NextUuidAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UuidSql;
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static async Task<int> ScalarCountAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        return Convert.ToInt32(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static async Task RecalculateBalancesAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long accountId,
        CancellationToken cancellationToken)
    {
        string? accountCode;
        await using (var codeCommand = connection.CreateCommand())
        {
            codeCommand.Transaction = transaction;
            codeCommand.CommandText = AccountCodeSql;
            codeCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = accountId;
            accountCode = await codeCommand.ExecuteScalarAsync(cancellationToken) as string;
        }

        if (string.IsNullOrWhiteSpace(accountCode))
        {
            return;
        }

        var accountIds = new List<long>();
        await using (var treeCommand = connection.CreateCommand())
        {
            treeCommand.Transaction = transaction;
            treeCommand.CommandText = AccountTreeSql;
            treeCommand.Parameters.Add("@pattern", MySqlDbType.VarChar).Value = accountCode + "%";
            await using var reader = await treeCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                accountIds.Add(reader.GetInt64(0));
            }
        }

        var yearMonth = YearMonth(DateTime.Today);
        foreach (var treeAccountId in accountIds)
        {
            double balance;
            await using (var balanceCommand = connection.CreateCommand())
            {
                balanceCommand.Transaction = transaction;
                balanceCommand.CommandText = AccountBalanceSql;
                balanceCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = treeAccountId;
                balance = Convert.ToDouble(
                    await balanceCommand.ExecuteScalarAsync(cancellationToken),
                    CultureInfo.InvariantCulture);
            }

            int existingRows;
            await using (var existsCommand = connection.CreateCommand())
            {
                existsCommand.Transaction = transaction;
                existsCommand.CommandText = BalanceExistsSql;
                existsCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = treeAccountId;
                existingRows = Convert.ToInt32(
                    await existsCommand.ExecuteScalarAsync(cancellationToken),
                    CultureInfo.InvariantCulture);
            }

            var exists = existingRows > 0;

            await using var saveCommand = connection.CreateCommand();
            saveCommand.Transaction = transaction;
            saveCommand.CommandText = exists ? BalanceUpdateSql : BalanceInsertSql;
            saveCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = treeAccountId;
            saveCommand.Parameters.Add("@yearMonth", MySqlDbType.Int32).Value = yearMonth;
            saveCommand.Parameters.Add("@balance", MySqlDbType.Double).Value = balance;
            await saveCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    internal static int YearMonth(DateTime value) => (value.Year * 100) + value.Month;

    internal static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    private sealed record ConsolidationRow(
        long? AccountPlanId,
        string Description,
        decimal TotalAmount,
        int? Status,
        long? AccountingEntryId);

    private sealed record InstallmentSource(
        long Id,
        long ParentId,
        long? CompanyId,
        long PartyId,
        decimal BaseAmount,
        decimal DiscountAmount,
        decimal AdditionAmount,
        string Description,
        long CategoryId,
        long? AccountPlanId,
        int Kind,
        string? Notes,
        string? InvoiceNumber,
        DateOnly? InvoiceDate,
        DateOnly? DueDate,
        int Status);

    private static void AddWriteParameters(MySqlCommand command, FinanceEntryInput input)
    {
        command.Parameters.Add("@partyId", MySqlDbType.Int64).Value = input.PartyId;
        command.Parameters.Add("@description", MySqlDbType.VarChar).Value = input.Description;
        command.Parameters.Add("@baseAmount", MySqlDbType.Double).Value = (double)input.BaseAmount;
        command.Parameters.Add("@discountAmount", MySqlDbType.Double).Value = (double)input.DiscountAmount;
        command.Parameters.Add("@additionAmount", MySqlDbType.Double).Value = (double)input.AdditionAmount;
        command.Parameters.Add("@categoryId", MySqlDbType.Int64).Value = input.CategoryId;
        command.Parameters.Add("@accountPlanId", MySqlDbType.Int64).Value =
            input.AccountPlanId is null ? DBNull.Value : input.AccountPlanId.Value;
        command.Parameters.Add("@kind", MySqlDbType.Int32).Value = input.Kind;
        command.Parameters.Add("@notes", MySqlDbType.VarChar).Value =
            input.Notes is null ? DBNull.Value : input.Notes;
        command.Parameters.Add("@invoiceNumber", MySqlDbType.VarChar).Value =
            input.InvoiceNumber is null ? DBNull.Value : input.InvoiceNumber;
        command.Parameters.Add("@invoiceDate", MySqlDbType.Date).Value =
            input.InvoiceDate is null
                ? DBNull.Value
                : input.InvoiceDate.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@dueDate", MySqlDbType.Date).Value =
            input.DueDate.ToDateTime(TimeOnly.MinValue);
    }

    private static FinanceEntry ReadEntry(MySqlDataReader reader)
    {
        var id = reader.GetInt64(0).ToString(CultureInfo.InvariantCulture);
        var dueDate = ReadDate(reader, 1);
        var paymentDate = ReadDate(reader, 2);
        var partyName = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
        var description = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);
        var installment = reader.IsDBNull(5)
            ? 0
            : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture);
        var totalInstallments = reader.IsDBNull(6)
            ? 0
            : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture);
        var baseAmount = ReadMoney(reader, 7);
        var discountAmount = ReadMoney(reader, 8);
        var additionAmount = ReadMoney(reader, 9);
        var totalAmount = ReadMoney(reader, 10);
        var accountPlan = reader.IsDBNull(11) ? null : reader.GetString(11);
        var category = reader.IsDBNull(12) ? null : reader.GetString(12);
        var status = MapStatus(ReadInt32(reader, 13));
        var kind = MapKind(ReadInt32(reader, 14));
        var createdDate = ReadDate(reader, 15);
        var parentId = reader.IsDBNull(16)
            ? null
            : reader.GetInt64(16).ToString(CultureInfo.InvariantCulture);

        return new FinanceEntry(
            id,
            dueDate,
            paymentDate,
            partyName,
            description,
            installment,
            totalInstallments,
            baseAmount,
            discountAmount,
            additionAmount,
            totalAmount,
            accountPlan,
            category,
            status,
            kind,
            createdDate,
            parentId);
    }

    private static DateOnly? ReadDate(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : DateOnly.FromDateTime(reader.GetDateTime(ordinal));

    private static int? ReadInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static decimal ReadMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Math.Round(
                Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture),
                2,
                MidpointRounding.AwayFromZero);

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        FinanceQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@dueFrom", MySqlDbType.Date).Value =
            query.DueFrom is null ? DBNull.Value : query.DueFrom.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@dueTo", MySqlDbType.Date).Value =
            query.DueTo is null ? DBNull.Value : query.DueTo.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@paymentFrom", MySqlDbType.Date).Value =
            query.PaymentFrom is null
                ? DBNull.Value
                : query.PaymentFrom.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@paymentTo", MySqlDbType.Date).Value =
            query.PaymentTo is null
                ? DBNull.Value
                : query.PaymentTo.Value.ToDateTime(TimeOnly.MinValue);
    }
}
