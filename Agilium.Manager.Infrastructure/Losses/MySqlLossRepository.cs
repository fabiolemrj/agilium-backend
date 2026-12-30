using System.Globalization;
using Agilium.Manager.Application.Losses;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Losses;

public sealed class MySqlLossRepository : ILossRepository
{
    internal const string SelectPageSql =
        "SELECT P.IDPERDA, P.CDPERDA, P.DTHRPERDA, P.IDPRODUTO, PR.NMPRODUTO, PR.UNVENDA, " +
        "P.IDESTOQUE, E.DSESTOQUE, P.NUQTDPERDA, P.TPMOV, P.TPPERDA, U.NOME, P.DSOBS " +
        "FROM perda AS P " +
        "INNER JOIN estoque AS E ON P.IDESTOQUE = E.IDESTOQUE " +
        "INNER JOIN produto AS PR ON P.IDPRODUTO = PR.IDPRODUTO " +
        "INNER JOIN ca_usuarios AS U ON P.IDUSUARIO = U.ID_USUARIO " +
        "WHERE P.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR P.CDPERDA LIKE @pattern OR PR.NMPRODUTO LIKE @pattern " +
        "OR E.DSESTOQUE LIKE @pattern OR U.NOME LIKE @pattern) " +
        "AND (@movement IS NULL OR P.TPMOV = @movement) " +
        "AND (@reason IS NULL OR P.TPPERDA = @reason) " +
        "AND (@dateFrom IS NULL OR P.DTHRPERDA >= @dateFrom) " +
        "AND (@dateTo IS NULL OR P.DTHRPERDA < @dateTo) " +
        "ORDER BY P.DTHRPERDA DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM perda AS P " +
        "INNER JOIN estoque AS E ON P.IDESTOQUE = E.IDESTOQUE " +
        "INNER JOIN produto AS PR ON P.IDPRODUTO = PR.IDPRODUTO " +
        "INNER JOIN ca_usuarios AS U ON P.IDUSUARIO = U.ID_USUARIO " +
        "WHERE P.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR P.CDPERDA LIKE @pattern OR PR.NMPRODUTO LIKE @pattern " +
        "OR E.DSESTOQUE LIKE @pattern OR U.NOME LIKE @pattern) " +
        "AND (@movement IS NULL OR P.TPMOV = @movement) " +
        "AND (@reason IS NULL OR P.TPPERDA = @reason) " +
        "AND (@dateFrom IS NULL OR P.DTHRPERDA >= @dateFrom) " +
        "AND (@dateTo IS NULL OR P.DTHRPERDA < @dateTo)";

    internal const string SelectByIdSql =
        "SELECT P.IDPERDA, P.CDPERDA, P.DTHRPERDA, P.IDPRODUTO, PR.NMPRODUTO, PR.UNVENDA, " +
        "P.IDESTOQUE, E.DSESTOQUE, P.NUQTDPERDA, P.TPMOV, P.TPPERDA, U.NOME, P.DSOBS, " +
        "P.VLCUSTOMEDIO, P.IDESTOQUEHST " +
        "FROM perda AS P " +
        "LEFT JOIN estoque AS E ON P.IDESTOQUE = E.IDESTOQUE " +
        "LEFT JOIN produto AS PR ON P.IDPRODUTO = PR.IDPRODUTO " +
        "LEFT JOIN ca_usuarios AS U ON P.IDUSUARIO = U.ID_USUARIO " +
        "WHERE P.IDPERDA = @lossId AND P.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectLookupStocksSql =
        "SELECT IDESTOQUE, DSESTOQUE FROM estoque " +
        "WHERE IDEMPRESA = @companyId ORDER BY DSESTOQUE";

    internal const string SelectProductsSql =
        "SELECT p.IDPRODUTO, p.CDPRODUTO, p.NMPRODUTO, p.UNVENDA FROM produto AS p " +
        "WHERE p.IDEMPRESA = @companyId " +
        "AND (p.CTPRODUTO IS NULL OR p.CTPRODUTO NOT IN ('2', '3')) " +
        "AND (@pattern IS NULL OR p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern) " +
        "ORDER BY p.NMPRODUTO " +
        "LIMIT @limit";

    internal const string SelectStockExistsSql =
        "SELECT COUNT(*) FROM estoque WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId";

    internal const string SelectProductForLossSql =
        "SELECT CTPRODUTO, VLCUSTOMEDIO FROM produto " +
        "WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDPERDA AS UNSIGNED)), 0) FROM perda " +
        "WHERE IDEMPRESA = @companyId";

    internal const string InsertSql =
        "INSERT INTO perda (IDPERDA, IDEMPRESA, IDESTOQUE, IDPRODUTO, IDUSUARIO, CDPERDA, " +
        "DTHRPERDA, TPPERDA, NUQTDPERDA, DSOBS, TPMOV, VLCUSTOMEDIO) " +
        "VALUES (@id, @companyId, @stockId, @productId, @userId, @code, NOW(), @reason, " +
        "@quantity, @observation, @movement, @averageCost)";

    internal const string SelectStockProductSql =
        "SELECT IDESTOQUE_PROD FROM estoque_prod " +
        "WHERE IDESTOQUE = @stockId AND IDPRODUTO = @productId LIMIT 1 FOR UPDATE";

    internal const string InsertStockProductSql =
        "INSERT INTO estoque_prod (IDESTOQUE_PROD, IDESTOQUE, IDPRODUTO, NUQTD) " +
        "VALUES (@stockProductId, @stockId, @productId, @quantity)";

    internal const string IncreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD + @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string DecreaseStockProductSql =
        "UPDATE estoque_prod SET NUQTD = NUQTD - @quantity WHERE IDESTOQUE_PROD = @stockProductId";

    internal const string InsertStockHistorySql =
        "INSERT INTO estoquehst (IDESTOQUEHST, IDESTOQUE, IDPRODUTO, IDITEM, IDLANC, DTHRHST, " +
        "NMUSUARIO, TPHST, DSHST, QTDHST) " +
        "VALUES (@historyId, @stockId, @productId, NULL, NULL, NOW(), @userName, @type, " +
        "@description, @quantity)";

    internal const string UpdateLossHistorySql =
        "UPDATE perda SET IDESTOQUEHST = @historyId WHERE IDPERDA = @lossId";

    internal const string SelectForUpdateSql =
        "SELECT CDPERDA, IDESTOQUE, IDPRODUTO, TPMOV, NUQTDPERDA, TPPERDA, DSOBS, IDESTOQUEHST " +
        "FROM perda WHERE IDPERDA = @lossId AND IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string UpdateSql =
        "UPDATE perda SET TPPERDA = @reason, DSOBS = @observation " +
        "WHERE IDPERDA = @lossId AND IDEMPRESA = @companyId";

    internal const string UpdateHistoryDescriptionSql =
        "UPDATE estoquehst SET DSHST = @description WHERE IDESTOQUEHST = @historyId";

    internal const string DeleteSql =
        "DELETE FROM perda WHERE IDPERDA = @lossId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int StockHistoryEntry = 1;
    internal const int StockHistoryExit = 2;
    internal const int MaximumUserNameLength = 50;
    internal const int MaximumCodeValue = 999_999;

    private readonly string _connectionString;

    public MySqlLossRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<LossPage> GetPageAsync(
        long companyId,
        LossQuery query,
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

        var items = new List<LossListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new LossPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<LossDetail?> GetByIdAsync(
        long companyId,
        long lossId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@lossId", MySqlDbType.Int64).Value = lossId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return ReadDetail(reader);
    }

    public async Task<LossLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var stocks = new List<LossStockOption>();
        await using var command = connection.CreateCommand();
        command.CommandText = SelectLookupStocksSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            stocks.Add(new LossStockOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return new LossLookups([.. stocks]);
    }

    public async Task<LossProductOption[]> SearchProductsAsync(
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
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value =
            LossRules.MaximumProductOptions;

        var options = new List<LossProductOption>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            options.Add(new LossProductOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadString(reader, 3)));
        }

        return [.. options];
    }

    public async Task<LossWriteResult> CreateAsync(
        long companyId,
        long userId,
        string userName,
        LossWriteInput input,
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
            return new LossWriteResult(LossWriteOutcome.StockNotFound);
        }

        string? productType;
        double? averageCost;
        await using (var productCommand = connection.CreateCommand())
        {
            productCommand.Transaction = transaction;
            productCommand.CommandText = SelectProductForLossSql;
            productCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                input.ProductId;
            productCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await productCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new LossWriteResult(LossWriteOutcome.ProductNotFound);
            }

            productType = ReadString(reader, 0);
            averageCost = reader.IsDBNull(1) ? null : reader.GetDouble(1);
        }

        if (LossRules.IsBlockedProductType(productType))
        {
            return new LossWriteResult(LossWriteOutcome.BlockedProduct);
        }

        var nextCode = await NextCodeNumberAsync(
            connection,
            transaction,
            companyId,
            cancellationToken) + 1;
        if (nextCode > MaximumCodeValue)
        {
            return new LossWriteResult(LossWriteOutcome.Conflict);
        }

        var code = nextCode.ToString("D6", CultureInfo.InvariantCulture);
        var lossId = await NextUuidAsync(connection, transaction, cancellationToken);
        var observation = string.IsNullOrEmpty(input.Observation) ? null : input.Observation;
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = lossId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@stockId", MySqlDbType.Int64).Value = input.StockId;
            insertCommand.Parameters.Add("@productId", MySqlDbType.Int64).Value =
                input.ProductId;
            insertCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@reason", MySqlDbType.Int32).Value = input.Reason;
            insertCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value =
                input.Quantity;
            insertCommand.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                observation is null ? DBNull.Value : observation;
            insertCommand.Parameters.Add("@movement", MySqlDbType.Int32).Value =
                input.Movement;
            insertCommand.Parameters.Add("@averageCost", MySqlDbType.Double).Value =
                averageCost ?? 0;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var historyId = await MoveStockAsync(
            connection,
            transaction,
            input.StockId,
            input.ProductId,
            input.Movement == LossMovement.Loss,
            userName,
            input.Quantity,
            LossRules.BuildHistoryDescription(
                input.Movement,
                input.Reason,
                code,
                observation),
            cancellationToken);

        await using (var linkCommand = connection.CreateCommand())
        {
            linkCommand.Transaction = transaction;
            linkCommand.CommandText = UpdateLossHistorySql;
            linkCommand.Parameters.Add("@historyId", MySqlDbType.Int64).Value = historyId;
            linkCommand.Parameters.Add("@lossId", MySqlDbType.Int64).Value = lossId;
            await linkCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new LossWriteResult(
            LossWriteOutcome.Success,
            lossId.ToString(CultureInfo.InvariantCulture),
            code);
    }

    public async Task<LossWriteResult> UpdateAsync(
        long companyId,
        long lossId,
        LossWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        ExistingLoss existing;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectForUpdateSql;
            existingCommand.Parameters.Add("@lossId", MySqlDbType.Int64).Value = lossId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new LossWriteResult(LossWriteOutcome.NotFound);
            }

            existing = new ExistingLoss(
                ReadString(reader, 0) ?? string.Empty,
                reader.IsDBNull(1)
                    ? 0
                    : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                reader.IsDBNull(2)
                    ? 0
                    : Convert.ToInt64(reader.GetValue(2), CultureInfo.InvariantCulture),
                ReadInt32(reader, 3),
                reader.IsDBNull(4) ? 0 : reader.GetDouble(4),
                reader.IsDBNull(7)
                    ? null
                    : Convert.ToInt64(reader.GetValue(7), CultureInfo.InvariantCulture));
        }

        var sameStock = existing.StockId == input.StockId;
        var sameProduct = existing.ProductId == input.ProductId;
        var sameMovement = existing.Movement == input.Movement;
        var sameQuantity = Math.Abs(existing.Quantity - input.Quantity) < 0.0000001;
        if (!sameStock || !sameProduct || !sameMovement || !sameQuantity)
        {
            return new LossWriteResult(LossWriteOutcome.NotEditable);
        }

        var observation = string.IsNullOrEmpty(input.Observation) ? null : input.Observation;
        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            updateCommand.Parameters.Add("@lossId", MySqlDbType.Int64).Value = lossId;
            updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            updateCommand.Parameters.Add("@reason", MySqlDbType.Int32).Value = input.Reason;
            updateCommand.Parameters.Add("@observation", MySqlDbType.VarChar).Value =
                observation is null ? DBNull.Value : observation;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (existing.HistoryId is long historyId)
        {
            await using var historyCommand = connection.CreateCommand();
            historyCommand.Transaction = transaction;
            historyCommand.CommandText = UpdateHistoryDescriptionSql;
            historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                LossRules.BuildHistoryDescription(
                    existing.Movement,
                    input.Reason,
                    existing.Code,
                    observation);
            historyCommand.Parameters.Add("@historyId", MySqlDbType.Int64).Value = historyId;
            await historyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new LossWriteResult(
            LossWriteOutcome.Success,
            lossId.ToString(CultureInfo.InvariantCulture),
            existing.Code);
    }

    public async Task<LossWriteResult> DeleteAsync(
        long companyId,
        long lossId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = DeleteSql;
        command.Parameters.Add("@lossId", MySqlDbType.Int64).Value = lossId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected == 0)
        {
            return new LossWriteResult(LossWriteOutcome.NotFound);
        }

        return new LossWriteResult(
            LossWriteOutcome.Success,
            lossId.ToString(CultureInfo.InvariantCulture));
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

    internal static string NormalizeUserName(string? userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return "api";
        }

        var trimmed = userName.Trim();
        return trimmed.Length <= MaximumUserNameLength
            ? trimmed
            : trimmed[..MaximumUserNameLength];
    }

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        LossQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@movement", MySqlDbType.Int32).Value =
            query.Movement is null ? DBNull.Value : query.Movement.Value;
        command.Parameters.Add("@reason", MySqlDbType.Int32).Value =
            query.Reason is null ? DBNull.Value : query.Reason.Value;
        command.Parameters.Add("@dateFrom", MySqlDbType.DateTime).Value =
            query.DateFrom is null ? DBNull.Value : query.DateFrom.Value;
        command.Parameters.Add("@dateTo", MySqlDbType.DateTime).Value =
            query.DateTo is null ? DBNull.Value : query.DateTo.Value.AddDays(1);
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

    private static async Task<long> NextCodeNumberAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectNextCodeSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull
            ? 0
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

    private static async Task<long> MoveStockAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long stockId,
        long productId,
        bool isLoss,
        string userName,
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
            var newStockProductId = await NextUuidAsync(
                connection,
                transaction,
                cancellationToken);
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
                NormalizeUserName(userName);
            historyCommand.Parameters.Add("@type", MySqlDbType.Int32).Value =
                isLoss ? StockHistoryExit : StockHistoryEntry;
            historyCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                description;
            historyCommand.Parameters.Add("@quantity", MySqlDbType.Double).Value = quantity;
            await historyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        return historyId;
    }

    private static LossListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            reader.IsDBNull(3)
                ? null
                : Convert.ToInt64(reader.GetValue(3), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
            ReadString(reader, 4),
            ReadString(reader, 5),
            reader.IsDBNull(6)
                ? null
                : Convert.ToInt64(reader.GetValue(6), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
            ReadString(reader, 7),
            reader.IsDBNull(8) ? 0 : reader.GetDouble(8),
            ReadInt32(reader, 9),
            ReadInt32(reader, 10),
            ReadString(reader, 11),
            ReadString(reader, 12));

    private static LossDetail ReadDetail(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            reader.IsDBNull(3)
                ? null
                : Convert.ToInt64(reader.GetValue(3), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
            ReadString(reader, 4),
            ReadString(reader, 5),
            reader.IsDBNull(6)
                ? null
                : Convert.ToInt64(reader.GetValue(6), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture),
            ReadString(reader, 7),
            reader.IsDBNull(8) ? 0 : reader.GetDouble(8),
            ReadInt32(reader, 9),
            ReadInt32(reader, 10),
            ReadString(reader, 11),
            ReadString(reader, 12),
            reader.IsDBNull(13) ? null : reader.GetDouble(13),
            reader.IsDBNull(14)
                ? null
                : Convert.ToInt64(reader.GetValue(14), CultureInfo.InvariantCulture)
                    .ToString(CultureInfo.InvariantCulture));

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

    private sealed record ExistingLoss(
        string Code,
        long StockId,
        long ProductId,
        int Movement,
        double Quantity,
        long? HistoryId);
}
