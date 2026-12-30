using System.Globalization;
using Agilium.Manager.Application.Reports;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Reports;

public sealed class MySqlStockPositionRepository : IStockPositionRepository
{
    internal const string PositionFromClause =
        "FROM estoque AS e " +
        "INNER JOIN estoque_prod AS ep ON e.IDESTOQUE = ep.IDESTOQUE " +
        "INNER JOIN produto AS p ON p.IDPRODUTO = ep.IDPRODUTO " +
        "INNER JOIN prod_grupo AS pg ON pg.IDGRUPO = p.IDGRUPO ";

    internal const string PositionWhereClause =
        "WHERE e.IDESTOQUE = @stockId AND e.IDEMPRESA = @companyId " +
        "AND (@groupId IS NULL OR p.IDGRUPO = @groupId) " +
        "AND (@onlyBelowMinimum = 0 OR ep.NUQTD < COALESCE(p.NUQTDMIN, 0)) ";

    internal const string SelectPagePrefix =
        "SELECT p.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, pg.NMGRUPO, ep.NUQTD, " +
        "COALESCE(p.VLCUSTOMEDIO, 0), COALESCE(ep.NUQTD * p.VLCUSTOMEDIO, 0), " +
        "COALESCE(p.NUQTDMIN, 0) " +
        PositionFromClause +
        PositionWhereClause;

    internal const string PageOrderAndLimitClause =
        "ORDER BY p.NMPRODUTO, p.IDPRODUTO " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string SelectSummaryPrefix =
        "SELECT COUNT(*), COALESCE(SUM(ep.NUQTD), 0), " +
        "COALESCE(SUM(COALESCE(ep.NUQTD * p.VLCUSTOMEDIO, 0)), 0) " +
        PositionFromClause +
        PositionWhereClause;

    internal const string SelectStockSql =
        "SELECT DSESTOQUE, TPESTOQUE FROM estoque " +
        "WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectStocksSql =
        "SELECT IDESTOQUE, DSESTOQUE, TPESTOQUE FROM estoque " +
        "WHERE STESTOQUE = 1 AND IDEMPRESA = @companyId ORDER BY DSESTOQUE";

    internal const string SelectGroupsSql =
        "SELECT IDGRUPO, NMGRUPO FROM prod_grupo " +
        "WHERE STATIVO = 1 AND IDEMPRESA = @companyId ORDER BY NMGRUPO";

    internal const string SelectCompanyNameSql =
        "SELECT COALESCE(NULLIF(TRIM(NMFANTASIA), ''), NULLIF(TRIM(NMRZSOCIAL), ''), " +
        "NULLIF(TRIM(CDEMPRESA), ''), CONCAT('Empresa ', IDEMPRESA)) " +
        "FROM empresa WHERE IDEMPRESA = @companyId LIMIT 1";

    private readonly string _connectionString;

    public MySqlStockPositionRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<StockPositionResult?> GetAsync(
        long companyId,
        StockPositionQuery query,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        string stockDescription;
        int stockType;
        await using (var stockCommand = connection.CreateCommand())
        {
            stockCommand.CommandText = SelectStockSql;
            stockCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = query.StockId;
            stockCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await stockCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            stockDescription = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            stockType = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
        }

        var companyName = await ReadCompanyNameAsync(connection, companyId, cancellationToken);

        long productCount;
        double totalQuantity;
        double totalFinancialValue;
        await using (var summaryCommand = connection.CreateCommand())
        {
            summaryCommand.CommandText = SelectSummaryPrefix;
            AddFilterParameters(summaryCommand, companyId, query);
            await using var reader = await summaryCommand.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            productCount = reader.IsDBNull(0)
                ? 0
                : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
            totalQuantity = ReadDouble(reader, 1);
            totalFinancialValue = ReadDouble(reader, 2);
        }

        var offset = ((long)query.Page - 1) * query.PageSize;
        var items = new List<StockPositionItem>();
        if (offset < productCount)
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

        return new StockPositionResult(
            query.StockId.ToString(CultureInfo.InvariantCulture),
            stockDescription,
            stockType,
            companyName,
            new StockPositionSummary(productCount, totalQuantity, totalFinancialValue),
            items,
            query.Page,
            query.PageSize,
            productCount);
    }

    public async Task<StockPositionLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var stocks = new List<StockPositionStockOption>();
        await using (var stockCommand = connection.CreateCommand())
        {
            stockCommand.CommandText = SelectStocksSql;
            stockCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await stockCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                stocks.Add(new StockPositionStockOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty,
                    ReadInt32(reader, 2)));
            }
        }

        var groups = new List<StockPositionGroupOption>();
        await using (var groupCommand = connection.CreateCommand())
        {
            groupCommand.CommandText = SelectGroupsSql;
            groupCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await groupCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                groups.Add(new StockPositionGroupOption(
                    ReadInt64AsString(reader, 0),
                    ReadString(reader, 1) ?? string.Empty));
            }
        }

        return new StockPositionLookups([.. stocks], [.. groups]);
    }

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        StockPositionQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = query.StockId;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value =
            query.GroupId is null ? DBNull.Value : query.GroupId.Value;
        command.Parameters.Add("@onlyBelowMinimum", MySqlDbType.Int32).Value =
            query.OnlyBelowMinimum ? 1 : 0;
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

    private static StockPositionItem ReadItem(MySqlDataReader reader)
    {
        var quantity = ReadDouble(reader, 4);
        var minimumQuantity = ReadDouble(reader, 7);
        var belowMinimum = quantity < minimumQuantity;
        return new StockPositionItem(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadString(reader, 3),
            quantity,
            ReadDouble(reader, 5),
            ReadDouble(reader, 6),
            minimumQuantity,
            belowMinimum,
            StockPositionRules.Situation(quantity, minimumQuantity));
    }

    private static double ReadDouble(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? 0d : reader.GetDouble(ordinal);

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
}
