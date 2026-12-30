using System.Globalization;
using System.Text;
using Agilium.Manager.Application.Reports;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Reports;

public sealed class MySqlSalesReportRepository : ISalesReportRepository
{
    internal const string ReportFromClause =
        "FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "LEFT JOIN cliente AS l ON l.IDCLIENTE = v.IDCLIENTE " +
        "INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC " +
        "INNER JOIN turno AS t ON t.IDTURNO = c.IDTURNO " +
        "INNER JOIN pdv AS p ON p.IDPDV = c.IDPDV " +
        "LEFT JOIN venda_cancel AS vc ON v.IDVENDA = vc.IDVENDA " +
        "LEFT JOIN ca_usuarios AS u ON u.ID_USUARIO = vc.IDUSUARIOCANCEL ";

    internal const string CurrencyFromClause =
        "FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId " +
        "INNER JOIN turno AS t ON t.IDTURNO = c.IDTURNO " +
        "INNER JOIN venda_moeda AS vm ON v.IDVENDA = vm.IDVENDA " +
        "INNER JOIN moeda AS m ON m.IDMOEDA = vm.IDMOEDA ";

    internal const string ReportWhereClause =
        "WHERE c.IDEMPRESA = @companyId " +
        "AND v.DTHRVENDA >= @dateFrom " +
        "AND v.DTHRVENDA < @dateTo " +
        "AND (@employeeId IS NULL OR c.IDFUNC = @employeeId) " +
        "AND (@turnNumber IS NULL OR t.NUTURNO = @turnNumber) ";

    internal const string SelectPagePrefix =
        "SELECT v.IDVENDA, v.SQVENDA, v.DTHRVENDA, v.STVENDA, v.VLVENDA, v.VLACRES, " +
        "v.VLDESC, v.VLTOTAL, " +
        "COALESCE((SELECT SUM(VI.VLTOTAL) FROM venda_item AS VI " +
        "WHERE VI.IDVENDA = v.IDVENDA AND VI.STITEM = 2), 0), " +
        "c.SQCAIXA, f.NMFUNC, p.DSPDV, l.NMCLIENTE, v.NUCPFCNPJ, t.NUTURNO, t.DTTURNO, " +
        "u.NOME, vc.DTHRCANCEL " +
        ReportFromClause +
        ReportWhereClause;

    internal const string PageOrderAndLimitClause =
        "ORDER BY v.DTHRVENDA DESC, c.SQCAIXA DESC, v.SQVENDA DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string SelectSummaryPrefix =
        "SELECT COUNT(*), COALESCE(SUM(v.VLVENDA), 0), COALESCE(SUM(v.VLACRES), 0), " +
        "COALESCE(SUM(v.VLDESC), 0), COALESCE(SUM(v.VLTOTAL), 0), " +
        "COALESCE(SUM((SELECT SUM(VI.VLTOTAL) FROM venda_item AS VI " +
        "WHERE VI.IDVENDA = v.IDVENDA AND VI.STITEM = 2)), 0) " +
        ReportFromClause +
        ReportWhereClause;

    internal const string SelectCurrenciesPrefix =
        "SELECT m.DSMOEDA, SUM(vm.VLPAGO - vm.VLTROCO) " +
        CurrencyFromClause +
        ReportWhereClause;

    internal const string CurrenciesGroupAndOrderClause =
        "GROUP BY m.DSMOEDA ORDER BY m.DSMOEDA";

    internal const string SelectItemsPrefix =
        "SELECT i.IDVENDA, i.SQITEM, p.NMPRODUTO, i.VLUNIT, i.NUQTD, i.VLTOTAL, i.STITEM " +
        "FROM venda_item AS i " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = i.IDPRODUTO " +
        "WHERE i.STITEM = @activeItemStatus ";

    internal const string ItemsSaleFilterClause = "AND i.IDVENDA IN ";

    internal const string ItemsOrderClause =
        "ORDER BY i.IDVENDA, i.SQITEM, i.IDVENDA_ITEM";

    internal const string SelectPaymentsPrefix =
        "SELECT vm.IDVENDA, (vm.VLPAGO - vm.VLTROCO), m.DSMOEDA " +
        "FROM venda_moeda AS vm " +
        "INNER JOIN moeda AS m ON m.IDMOEDA = vm.IDMOEDA " +
        "WHERE vm.IDVENDA IN ";

    internal const string PaymentsOrderClause = "ORDER BY vm.IDVENDA, vm.IDVENDA_MOEDA";

    internal const string SelectEmployeesSql =
        "SELECT IDFUNC, NMFUNC FROM funcionario " +
        "WHERE STFUNC = 1 AND IDEMPRESA = @companyId ORDER BY NMFUNC";

    internal const string SelectCompanyNameSql =
        "SELECT COALESCE(NULLIF(TRIM(NMFANTASIA), ''), NULLIF(TRIM(NMRZSOCIAL), ''), " +
        "NULLIF(TRIM(CDEMPRESA), ''), CONCAT('Empresa ', IDEMPRESA)) " +
        "FROM empresa WHERE IDEMPRESA = @companyId LIMIT 1";

    internal const string StatusColumn = "AND v.STVENDA IN (";

    private readonly string _connectionString;

    public MySqlSalesReportRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<SalesReportResult> GetAsync(
        long companyId,
        SalesReportQuery query,
        bool detailed,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var companyName = await ReadCompanyNameAsync(connection, companyId, cancellationToken);
        var summary = await ReadSummaryAsync(connection, companyId, query, cancellationToken);
        var currencies = await ReadCurrenciesAsync(connection, companyId, query, cancellationToken);

        var offset = ((long)query.Page - 1) * query.PageSize;
        var rows = new List<SalesReportSale>();
        if (offset < summary.Count)
        {
            var pageRows = await ReadPageAsync(
                connection,
                companyId,
                query,
                offset,
                cancellationToken);
            rows = pageRows;
        }

        if (detailed && rows.Count > 0)
        {
            await AttachDetailsAsync(connection, rows, cancellationToken);
        }

        return new SalesReportResult(
            DateOnly.FromDateTime(query.DateFrom),
            DateOnly.FromDateTime(query.DateTo),
            companyName,
            summary,
            currencies,
            rows,
            query.Page,
            query.PageSize,
            summary.Count);
    }

    public async Task<SalesReportLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var employees = new List<SalesReportEmployeeOption>();
        await using var command = connection.CreateCommand();
        command.CommandText = SelectEmployeesSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            employees.Add(new SalesReportEmployeeOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return new SalesReportLookups([.. employees]);
    }

    internal static string BuildStatusClause(IReadOnlyList<int> statuses)
    {
        if (statuses.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(StatusColumn);
        for (var index = 0; index < statuses.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            builder.Append('@').Append(StatusParameterName(index));
        }

        builder.Append(") ");
        return builder.ToString();
    }

    internal static string StatusParameterName(int index) => $"status{index}";

    internal static string BuildSaleIdInClause(IReadOnlyList<long> saleIds)
    {
        var builder = new StringBuilder("(");
        for (var index = 0; index < saleIds.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            builder.Append('@').Append("saleId").Append(index);
        }

        builder.Append(')');
        return builder.ToString();
    }

    internal static string SaleIdParameterName(int index) => $"saleId{index}";

    private static void AddReportParameters(
        MySqlCommand command,
        long companyId,
        SalesReportQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@dateFrom", MySqlDbType.DateTime).Value = query.DateFrom;
        command.Parameters.Add("@dateTo", MySqlDbType.DateTime).Value =
            query.DateTo.AddDays(1);
        command.Parameters.Add("@employeeId", MySqlDbType.Int64).Value =
            query.EmployeeId is null ? DBNull.Value : query.EmployeeId.Value;
        command.Parameters.Add("@turnNumber", MySqlDbType.Int32).Value =
            query.TurnNumber is null ? DBNull.Value : query.TurnNumber.Value;

        for (var index = 0; index < query.Statuses.Count; index++)
        {
            command.Parameters.Add(
                    "@" + StatusParameterName(index),
                    MySqlDbType.Int32)
                .Value = query.Statuses[index];
        }
    }

    private static async Task<string?> ReadCompanyNameAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectCompanyNameSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull ? null : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    private static async Task<SalesReportSummary> ReadSummaryAsync(
        MySqlConnection connection,
        long companyId,
        SalesReportQuery query,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectSummaryPrefix + BuildStatusClause(query.Statuses);
        AddReportParameters(command, companyId, query);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new SalesReportSummary(0, 0m, 0m, 0m, 0m, 0m, 0m);
        }

        var count = reader.IsDBNull(0)
            ? 0L
            : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
        var amount = ReadMoney(reader, 1);
        var increase = ReadMoney(reader, 2);
        var discount = ReadMoney(reader, 3);
        var total = ReadMoney(reader, 4);
        var returned = ReadMoney(reader, 5);
        return new SalesReportSummary(
            count,
            amount,
            increase,
            discount,
            total,
            returned,
            total - returned);
    }

    private static async Task<List<SalesReportCurrencyTotal>> ReadCurrenciesAsync(
        MySqlConnection connection,
        long companyId,
        SalesReportQuery query,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            SelectCurrenciesPrefix +
            BuildStatusClause(query.Statuses) +
            CurrenciesGroupAndOrderClause;
        AddReportParameters(command, companyId, query);

        var currencies = new List<SalesReportCurrencyTotal>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            currencies.Add(new SalesReportCurrencyTotal(
                ReadString(reader, 0) ?? string.Empty,
                ReadMoney(reader, 1)));
        }

        return currencies;
    }

    private static async Task<List<SalesReportSale>> ReadPageAsync(
        MySqlConnection connection,
        long companyId,
        SalesReportQuery query,
        long offset,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            SelectPagePrefix +
            BuildStatusClause(query.Statuses) +
            PageOrderAndLimitClause;
        AddReportParameters(command, companyId, query);
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var rows = new List<SalesReportSale>(query.PageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(ReadSale(reader));
        }

        return rows;
    }

    private static async Task AttachDetailsAsync(
        MySqlConnection connection,
        List<SalesReportSale> rows,
        CancellationToken cancellationToken)
    {
        var saleIds = rows
            .Select(row => long.Parse(row.SaleId, CultureInfo.InvariantCulture))
            .ToArray();
        var inClause = BuildSaleIdInClause(saleIds);

        var itemsBySale = new Dictionary<long, List<SalesReportSaleItem>>();
        await using (var itemsCommand = connection.CreateCommand())
        {
            itemsCommand.CommandText =
                SelectItemsPrefix + ItemsSaleFilterClause + inClause + " " + ItemsOrderClause;
            itemsCommand.Parameters.Add("@activeItemStatus", MySqlDbType.Int32).Value =
                SalesReportItemStatus.Active;
            AddSaleIdParameters(itemsCommand, saleIds);

            await using var reader = await itemsCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var saleId = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
                if (!itemsBySale.TryGetValue(saleId, out var list))
                {
                    list = [];
                    itemsBySale[saleId] = list;
                }

                list.Add(new SalesReportSaleItem(
                    ReadInt32(reader, 1),
                    ReadString(reader, 2),
                    ReadMoney(reader, 3),
                    ReadDoubleAsDecimal(reader, 4),
                    ReadMoney(reader, 5),
                    ReadInt32(reader, 6)));
            }
        }

        var paymentsBySale = new Dictionary<long, List<SalesReportPayment>>();
        await using (var paymentsCommand = connection.CreateCommand())
        {
            paymentsCommand.CommandText =
                SelectPaymentsPrefix + inClause + " " + PaymentsOrderClause;
            AddSaleIdParameters(paymentsCommand, saleIds);

            await using var reader = await paymentsCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var saleId = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
                if (!paymentsBySale.TryGetValue(saleId, out var list))
                {
                    list = [];
                    paymentsBySale[saleId] = list;
                }

                list.Add(new SalesReportPayment(
                    ReadString(reader, 2),
                    ReadMoney(reader, 1)));
            }
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var saleId = saleIds[index];
            var items = itemsBySale.TryGetValue(saleId, out var saleItems)
                ? saleItems.ToArray()
                : [];
            var payments = paymentsBySale.TryGetValue(saleId, out var salePayments)
                ? salePayments.ToArray()
                : [];
            rows[index] = row with { Items = items, Payments = payments };
        }
    }

    private static void AddSaleIdParameters(MySqlCommand command, long[] saleIds)
    {
        for (var index = 0; index < saleIds.Length; index++)
        {
            command.Parameters.Add(
                    "@" + SaleIdParameterName(index),
                    MySqlDbType.Int64)
                .Value = saleIds[index];
        }
    }

    private static SalesReportSale ReadSale(MySqlDataReader reader)
    {
        var total = ReadMoney(reader, 7);
        var returned = ReadMoney(reader, 8);
        return new SalesReportSale(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : ReadInt32(reader, 1),
            ReadDateTime(reader, 2),
            reader.IsDBNull(3) ? 0 : ReadInt32(reader, 3),
            ReadMoney(reader, 4),
            ReadMoney(reader, 5),
            ReadMoney(reader, 6),
            total,
            returned,
            total - returned,
            reader.IsDBNull(9) ? null : ReadInt32(reader, 9),
            ReadString(reader, 10),
            ReadString(reader, 11),
            ReadString(reader, 12),
            ReadString(reader, 13),
            reader.IsDBNull(14) ? null : ReadInt32(reader, 14),
            reader.IsDBNull(15) ? null : DateOnly.FromDateTime(reader.GetDateTime(15)),
            ReadString(reader, 16),
            ReadDateTime(reader, 17),
            [],
            []);
    }

    private static decimal ReadMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static decimal ReadDoubleAsDecimal(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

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

    private static DateTime? ReadDateTime(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
}
