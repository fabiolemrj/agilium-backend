using System.Globalization;
using Agilium.Manager.Application.Reports;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Reports;

public sealed class MySqlCashDifferenceRepository : ICashDifferenceRepository
{
    internal const string DifferenceFromClause =
        "FROM caixa AS c " +
        "INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC ";

    internal const string DifferenceWhereClause =
        "WHERE c.IDEMPRESA = @companyId " +
        "AND c.VLFECH <> 0 " +
        "AND c.DTHRFECH IS NOT NULL " +
        "AND c.DTHRFECH >= @dateFrom " +
        "AND c.DTHRFECH < @dateTo " +
        "AND (@employeeId IS NULL OR c.IDFUNC = @employeeId) ";

    internal const string SelectPagePrefix =
        "SELECT c.IDCAIXA, c.SQCAIXA, c.IDFUNC, f.NMFUNC, COALESCE(c.VLABT, 0), " +
        "COALESCE(c.VLFECH, 0), c.DTHRABT, c.DTHRFECH " +
        DifferenceFromClause +
        DifferenceWhereClause;

    internal const string PageOrderAndLimitClause =
        "ORDER BY c.DTHRFECH DESC, c.IDCAIXA DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string SelectSummaryPrefix =
        "SELECT COUNT(*), " +
        "COALESCE(SUM(CASE WHEN c.VLFECH > 0 THEN 1 ELSE 0 END), 0), " +
        "COALESCE(SUM(CASE WHEN c.VLFECH < 0 THEN 1 ELSE 0 END), 0), " +
        "COALESCE(SUM(CASE WHEN c.VLFECH > 0 THEN c.VLFECH ELSE 0 END), 0), " +
        "COALESCE(SUM(CASE WHEN c.VLFECH < 0 THEN -c.VLFECH ELSE 0 END), 0) " +
        DifferenceFromClause +
        DifferenceWhereClause;

    internal const string SelectEmployeesSql =
        "SELECT IDFUNC, NMFUNC FROM funcionario " +
        "WHERE STFUNC = 1 AND IDEMPRESA = @companyId ORDER BY NMFUNC";

    internal const string SelectCompanyNameSql =
        "SELECT COALESCE(NULLIF(TRIM(NMFANTASIA), ''), NULLIF(TRIM(NMRZSOCIAL), ''), " +
        "NULLIF(TRIM(CDEMPRESA), ''), CONCAT('Empresa ', IDEMPRESA)) " +
        "FROM empresa WHERE IDEMPRESA = @companyId LIMIT 1";

    private readonly string _connectionString;

    public MySqlCashDifferenceRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<CashDifferenceResult> GetAsync(
        long companyId,
        CashDifferenceQuery query,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var companyName = await ReadCompanyNameAsync(connection, companyId, cancellationToken);
        var summary = await ReadSummaryAsync(connection, companyId, query, cancellationToken);

        var offset = ((long)query.Page - 1) * query.PageSize;
        var items = new List<CashDifferenceItem>();
        if (offset < summary.RegisterCount)
        {
            await using var pageCommand = connection.CreateCommand();
            pageCommand.CommandText = SelectPagePrefix + PageOrderAndLimitClause;
            AddFilterParameters(pageCommand, companyId, query);
            pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
            pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

            await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(ReadItem(reader));
            }
        }

        return new CashDifferenceResult(
            DateOnly.FromDateTime(query.DateFrom),
            DateOnly.FromDateTime(query.DateTo),
            companyName,
            summary,
            items,
            query.Page,
            query.PageSize,
            summary.RegisterCount);
    }

    public async Task<CashDifferenceLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var employees = new List<CashDifferenceEmployeeOption>();
        await using var command = connection.CreateCommand();
        command.CommandText = SelectEmployeesSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            employees.Add(new CashDifferenceEmployeeOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return new CashDifferenceLookups([.. employees]);
    }

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        CashDifferenceQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@dateFrom", MySqlDbType.DateTime).Value = query.DateFrom;
        command.Parameters.Add("@dateTo", MySqlDbType.DateTime).Value = query.DateTo.AddDays(1);
        command.Parameters.Add("@employeeId", MySqlDbType.Int64).Value =
            query.EmployeeId is null ? DBNull.Value : query.EmployeeId.Value;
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
        return result is null or DBNull
            ? null
            : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    private static async Task<CashDifferenceSummary> ReadSummaryAsync(
        MySqlConnection connection,
        long companyId,
        CashDifferenceQuery query,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectSummaryPrefix;
        AddFilterParameters(command, companyId, query);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new CashDifferenceSummary(0, 0, 0, 0, 0);
        }

        return new CashDifferenceSummary(
            reader.IsDBNull(0)
                ? 0
                : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
            reader.IsDBNull(1)
                ? 0
                : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
            reader.IsDBNull(2)
                ? 0
                : Convert.ToInt64(reader.GetValue(2), CultureInfo.InvariantCulture),
            Math.Round(ReadDouble(reader, 3), 2, MidpointRounding.AwayFromZero),
            Math.Round(ReadDouble(reader, 4), 2, MidpointRounding.AwayFromZero));
    }

    private static CashDifferenceItem ReadItem(MySqlDataReader reader)
    {
        var closingAmount = ReadDouble(reader, 5);
        var type = CashDifferenceRules.DifferenceType(closingAmount);
        return new CashDifferenceItem(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
            reader.IsDBNull(2)
                ? null
                : Convert.ToInt64(reader.GetValue(2), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
            ReadString(reader, 3),
            ReadDouble(reader, 4),
            closingAmount,
            CashDifferenceRules.SignedDifference(closingAmount),
            type,
            CashDifferenceRules.TypeLabel(type),
            ReadDateTime(reader, 6),
            ReadDateTime(reader, 7));
    }

    private static double ReadDouble(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0d
            : Convert.ToDouble(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateTime? ReadDateTime(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
}
