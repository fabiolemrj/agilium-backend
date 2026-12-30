using System.Globalization;
using Agilium.PDV.Application.Operator;
using Agilium.PDV.Application.Shift;
using MySqlConnector;

namespace Agilium.PDV.Infrastructure.Shift;

public sealed class MySqlShiftWriteRepository : IShiftWriteRepository
{
    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";
    internal const string SelectFuncIdSql =
        "SELECT IDFUNC FROM funcionario WHERE IDUSUARIO = @userId LIMIT 1";
    internal const string SelectOpenTurnForUpdateSql =
        "SELECT IDTURNO, NUTURNO FROM turno " +
        "WHERE IDEMPRESA = @companyId AND DTHRFIM IS NULL LIMIT 1 FOR UPDATE";
    internal const string SelectNextTurnNumberSql =
        "SELECT COALESCE(MAX(NUTURNO), 0) FROM turno " +
        "WHERE IDEMPRESA = @companyId AND DTTURNO = CURDATE()";
    internal const string InsertTurnSql =
        "INSERT INTO turno (IDTURNO, IDEMPRESA, IDUSUARIOINI, DTTURNO, NUTURNO, DTHRINI) " +
        "VALUES (@turnId, @companyId, @userId, NOW(), @number, NOW())";
    internal const string SelectTurnDatesSql =
        "SELECT DTTURNO, DTHRINI FROM turno WHERE IDTURNO = @turnId LIMIT 1";
    internal const string CountOpenCashForTurnSql =
        "SELECT COUNT(*) FROM caixa " +
        "WHERE ((STCAIXA = 1) OR (DTHRFECH IS NULL)) " +
        "AND IDEMPRESA = @companyId AND IDTURNO = @turnId";
    internal const string CloseTurnSql =
        "UPDATE turno SET IDUSUARIOFIM = @userId, DTHRFIM = NOW(), DSOBS = @observations " +
        "WHERE IDTURNO = @turnId";
    internal const string SelectOpenCashForFuncForUpdateSql =
        "SELECT IDCAIXA, IDPDV FROM caixa " +
        "WHERE ((STCAIXA = 1) OR (DTHRFECH IS NULL)) " +
        "AND IDEMPRESA = @companyId AND IDFUNC = @funcId LIMIT 1 FOR UPDATE";
    internal const string SelectPdvByMachineSql =
        "SELECT IDPDV FROM pdv WHERE NMMAQUINA = @machineName LIMIT 1";
    internal const string SelectConfigSql =
        "SELECT valor FROM config WHERE chave = @key AND IDEMPRESA = @companyId LIMIT 1";
    internal const string SelectLastClosingBalanceSql =
        "SELECT COALESCE(VLFECH, 0) FROM caixa " +
        "WHERE IDEMPRESA = @companyId AND IDFUNC = @funcId AND STCAIXA = 0 " +
        "ORDER BY SQCAIXA DESC LIMIT 1";
    internal const string SelectSeqForUpdateSql =
        "SELECT COALESCE(SEQUENCIAL, -1) FROM seq " +
        "WHERE IDEMPRESA = @companyId AND CHAVE = @key FOR UPDATE";
    internal const string InsertSeqSql =
        "INSERT INTO seq (CHAVE, IDEMPRESA, SEQUENCIAL) VALUES (@key, @companyId, 1)";
    internal const string UpdateSeqSql =
        "UPDATE seq SET SEQUENCIAL = @sequential WHERE CHAVE = @key AND IDEMPRESA = @companyId";
    internal const string InsertCashSql =
        "INSERT INTO caixa (IDCAIXA, IDEMPRESA, IDTURNO, IDPDV, IDFUNC, SQCAIXA, STCAIXA, " +
        "DTHRABT, VLABT) VALUES (@cashId, @companyId, @turnId, @pdvId, @funcId, @number, 1, " +
        "NOW(), @openingAmount)";
    internal const string InsertCashMovementSql =
        "INSERT INTO caixa_mov (IDCAIXA_MOV, IDCAIXA, TPMOV, DSMOV, VLMOV, STMOV) " +
        "VALUES (@movementId, @cashId, @type, @description, @amount, 1)";
    internal const string SelectCashPdvMachineSql =
        "SELECT P.NMMAQUINA FROM caixa AS C " +
        "INNER JOIN pdv AS P ON C.IDPDV = P.IDPDV WHERE C.IDCAIXA = @cashId";
    internal const string CountPendingOrdersSql =
        "SELECT COUNT(*) FROM pedido " +
        "WHERE IDCAIXA = @cashId AND STPEDIDO NOT IN (0, 2, 4)";
    internal const string SelectCashOpeningSql =
        "SELECT COALESCE(VLABT, 0) FROM caixa WHERE IDCAIXA = @cashId";
    internal const string SelectCashSalesSql =
        "SELECT COALESCE(SUM(VLTOTAL), 0) FROM venda " +
        "WHERE STVENDA = 1 AND IDCAIXA = @cashId";
    internal const string SelectCashMovementSumSql =
        "SELECT COALESCE(SUM(VLMOV), 0) FROM caixa_mov " +
        "WHERE IDCAIXA = @cashId AND TPMOV = @movementType";
    internal const string UpdateCloseCashSql =
        "UPDATE caixa SET STCAIXA = 0, DTHRFECH = NOW(), VLFECH = @closingAmount " +
        "WHERE IDCAIXA = @cashId";
    internal const string SelectCashCurrenciesSql =
        "SELECT VM.IDMOEDA, SUM(VM.VLPAGO - VM.VLTROCO) FROM venda_moeda AS VM " +
        "INNER JOIN venda AS V ON VM.IDVENDA = V.IDVENDA " +
        "WHERE V.IDCAIXA = @cashId AND V.STVENDA = 1 GROUP BY VM.IDMOEDA";
    internal const string InsertCashCurrencySql =
        "INSERT INTO caixa_moeda (IDCAIXA_MOEDA, IDCAIXA, IDMOEDA, VLMOEDAORIGINAL) " +
        "VALUES (@id, @cashId, @currencyId, @amount)";

    internal const string ConfigOpeningTypeKey = "CAIXA_TPABERTURA";
    internal const string ConfigSupplyValueKey = "CAIXA_VLSUPRIMENTO";
    internal const string ConfigSupplyDescriptionKey = "CAIXA_DSSUPRIMENTO";
    internal const string CashSequenceKey = "CAIXA";

    internal const int CaixaOpeningTypePreviousBalance = 1;
    internal const int WithdrawalMovementType = 1;
    internal const int SupplyMovementType = 2;
    internal const int FinalWithdrawalDescriptionLimit = 50;

    private readonly string _connectionString;

    public MySqlShiftWriteRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<TurnOpenResult> OpenTurnAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var openTurnCommand = connection.CreateCommand())
        {
            openTurnCommand.Transaction = transaction;
            openTurnCommand.CommandText = SelectOpenTurnForUpdateSql;
            openTurnCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await openTurnCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return new TurnOpenResult(TurnOpenOutcome.AlreadyOpen);
            }
        }

        var number = checked((int)await ScalarInt64Async(
            connection,
            transaction,
            SelectNextTurnNumberSql,
            ("@companyId", companyId),
            cancellationToken).ConfigureAwait(false)) + 1;
        var turnId = await NextUuidAsync(connection, transaction, cancellationToken);

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertTurnSql;
            insertCommand.Parameters.Add("@turnId", MySqlDbType.Int64).Value = turnId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            insertCommand.Parameters.Add("@number", MySqlDbType.Int32).Value = number;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        string turnDate;
        string openedAt;
        await using (var datesCommand = connection.CreateCommand())
        {
            datesCommand.Transaction = transaction;
            datesCommand.CommandText = SelectTurnDatesSql;
            datesCommand.Parameters.Add("@turnId", MySqlDbType.Int64).Value = turnId;
            await using var reader = await datesCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new TurnOpenResult(TurnOpenOutcome.AlreadyOpen);
            }

            turnDate = reader.IsDBNull(0)
                ? string.Empty
                : reader.GetDateTime(0).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            openedAt = reader.IsDBNull(1)
                ? string.Empty
                : reader.GetDateTime(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        await transaction.CommitAsync(cancellationToken);
        return new TurnOpenResult(
            TurnOpenOutcome.Success,
            new OpenTurnStatus(
                turnId.ToString(CultureInfo.InvariantCulture),
                number,
                turnDate,
                openedAt,
                userId.ToString(CultureInfo.InvariantCulture)));
    }

    public async Task<TurnCloseResult> CloseTurnAsync(
        long companyId,
        long userId,
        string? observations,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long turnId;
        int number;
        await using (var openTurnCommand = connection.CreateCommand())
        {
            openTurnCommand.Transaction = transaction;
            openTurnCommand.CommandText = SelectOpenTurnForUpdateSql;
            openTurnCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await openTurnCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new TurnCloseResult(TurnCloseOutcome.NotFound);
            }

            turnId = reader.GetInt64(0);
            number = reader.IsDBNull(1)
                ? 0
                : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
        }

        var openCashCount = await ScalarInt64Async(
            connection,
            transaction,
            CountOpenCashForTurnSql,
            ("@companyId", companyId),
            ("@turnId", turnId),
            cancellationToken).ConfigureAwait(false);
        if (openCashCount > 0)
        {
            return new TurnCloseResult(TurnCloseOutcome.HasOpenCash);
        }

        await using (var closeCommand = connection.CreateCommand())
        {
            closeCommand.Transaction = transaction;
            closeCommand.CommandText = CloseTurnSql;
            closeCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            closeCommand.Parameters.Add("@observations", MySqlDbType.VarChar).Value =
                observations is null ? DBNull.Value : observations;
            closeCommand.Parameters.Add("@turnId", MySqlDbType.Int64).Value = turnId;
            await closeCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new TurnCloseResult(
            TurnCloseOutcome.Success,
            turnId.ToString(CultureInfo.InvariantCulture),
            number);
    }

    public async Task<CashOpenResult> OpenCashAsync(
        long companyId,
        long userId,
        string machineName,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var funcId = await SelectFuncIdAsync(connection, transaction, userId, cancellationToken);
        if (funcId is null)
        {
            return new CashOpenResult(CashOpenOutcome.OperatorWithoutEmployee);
        }

        long turnId;
        await using (var turnCommand = connection.CreateCommand())
        {
            turnCommand.Transaction = transaction;
            turnCommand.CommandText = SelectOpenTurnForUpdateSql;
            turnCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await turnCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new CashOpenResult(CashOpenOutcome.TurnNotOpen);
            }

            turnId = reader.GetInt64(0);
        }

        await using (var cashCommand = connection.CreateCommand())
        {
            cashCommand.Transaction = transaction;
            cashCommand.CommandText = SelectOpenCashForFuncForUpdateSql;
            cashCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            cashCommand.Parameters.Add("@funcId", MySqlDbType.Int64).Value = funcId.Value;
            await using var reader = await cashCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return new CashOpenResult(CashOpenOutcome.CashAlreadyOpen);
            }
        }

        long? pdvId;
        await using (var pdvCommand = connection.CreateCommand())
        {
            pdvCommand.Transaction = transaction;
            pdvCommand.CommandText = SelectPdvByMachineSql;
            pdvCommand.Parameters.Add("@machineName", MySqlDbType.VarChar).Value = machineName;
            var result = await pdvCommand.ExecuteScalarAsync(cancellationToken);
            pdvId = result is null || result is DBNull
                ? null
                : Convert.ToInt64(result, CultureInfo.InvariantCulture);
        }

        if (pdvId is null)
        {
            return new CashOpenResult(CashOpenOutcome.PdvNotFound);
        }

        var openingType = await SelectConfigAsync(
            connection,
            transaction,
            ConfigOpeningTypeKey,
            companyId,
            cancellationToken);
        var openingAmount = 0m;
        if (ParseConfigInt(openingType) == CaixaOpeningTypePreviousBalance)
        {
            await using var balanceCommand = connection.CreateCommand();
            balanceCommand.Transaction = transaction;
            balanceCommand.CommandText = SelectLastClosingBalanceSql;
            balanceCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            balanceCommand.Parameters.Add("@funcId", MySqlDbType.Int64).Value = funcId.Value;
            var result = await balanceCommand.ExecuteScalarAsync(cancellationToken);
            openingAmount = result is null || result is DBNull
                ? 0m
                : RoundMoney(Convert.ToDecimal(result, CultureInfo.InvariantCulture));
            if (openingAmount < 0)
            {
                openingAmount = 0m;
            }
        }

        var number = await NextCashNumberAsync(connection, transaction, companyId, cancellationToken);
        var cashId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCashCommand = connection.CreateCommand())
        {
            insertCashCommand.Transaction = transaction;
            insertCashCommand.CommandText = InsertCashSql;
            insertCashCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            insertCashCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCashCommand.Parameters.Add("@turnId", MySqlDbType.Int64).Value = turnId;
            insertCashCommand.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId.Value;
            insertCashCommand.Parameters.Add("@funcId", MySqlDbType.Int64).Value = funcId.Value;
            insertCashCommand.Parameters.Add("@number", MySqlDbType.Int32).Value = number;
            insertCashCommand.Parameters.Add("@openingAmount", MySqlDbType.Decimal).Value = openingAmount;
            await insertCashCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var supplyRaw = await SelectConfigAsync(
            connection,
            transaction,
            ConfigSupplyValueKey,
            companyId,
            cancellationToken);
        var openingSupply = RoundMoney(ParseConfigDecimal(supplyRaw));
        if (openingSupply > 0)
        {
            var supplyDescription = await SelectConfigAsync(
                connection,
                transaction,
                ConfigSupplyDescriptionKey,
                companyId,
                cancellationToken);
            var movementId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var movementCommand = connection.CreateCommand();
            movementCommand.Transaction = transaction;
            movementCommand.CommandText = InsertCashMovementSql;
            movementCommand.Parameters.Add("@movementId", MySqlDbType.Int64).Value = movementId;
            movementCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            movementCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = SupplyMovementType;
            movementCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                string.IsNullOrWhiteSpace(supplyDescription)
                    ? DBNull.Value
                    : supplyDescription.Trim();
            movementCommand.Parameters.Add("@amount", MySqlDbType.Decimal).Value = openingSupply;
            await movementCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            openingSupply = 0m;
        }

        await transaction.CommitAsync(cancellationToken);
        return new CashOpenResult(
            CashOpenOutcome.Success,
            cashId.ToString(CultureInfo.InvariantCulture),
            turnId.ToString(CultureInfo.InvariantCulture),
            pdvId.Value.ToString(CultureInfo.InvariantCulture),
            funcId.Value.ToString(CultureInfo.InvariantCulture),
            checked((int)number),
            openingAmount,
            openingSupply);
    }

    public async Task<CashCloseResult> CloseCashAsync(
        long companyId,
        long userId,
        decimal? finalWithdrawalAmount,
        string? finalWithdrawalDescription,
        string? machineName,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var funcId = await SelectFuncIdAsync(connection, transaction, userId, cancellationToken);
        if (funcId is null)
        {
            return new CashCloseResult(CashCloseOutcome.NotFound);
        }

        long cashId;
        await using (var cashCommand = connection.CreateCommand())
        {
            cashCommand.Transaction = transaction;
            cashCommand.CommandText = SelectOpenCashForFuncForUpdateSql;
            cashCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            cashCommand.Parameters.Add("@funcId", MySqlDbType.Int64).Value = funcId.Value;
            await using var reader = await cashCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new CashCloseResult(CashCloseOutcome.NotFound);
            }

            cashId = reader.GetInt64(0);
        }

        var machineMismatch = await ValidateMachineAsync(
            connection,
            transaction,
            cashId,
            machineName,
            cancellationToken);
        if (machineMismatch is not null)
        {
            return new CashCloseResult(
                CashCloseOutcome.MachineMismatch,
                OpenMachineName: machineMismatch);
        }

        var pendingOrders = await ScalarInt64Async(
            connection,
            transaction,
            CountPendingOrdersSql,
            ("@cashId", cashId),
            cancellationToken).ConfigureAwait(false);
        if (pendingOrders > 0)
        {
            return new CashCloseResult(
                CashCloseOutcome.PendingOrders,
                PendingOrders: checked((int)pendingOrders));
        }

        if (finalWithdrawalAmount is > 0m)
        {
            var movementId = await NextUuidAsync(connection, transaction, cancellationToken);
            var truncatedDescription = Truncate(
                finalWithdrawalDescription?.Trim(),
                FinalWithdrawalDescriptionLimit);
            await using var movementCommand = connection.CreateCommand();
            movementCommand.Transaction = transaction;
            movementCommand.CommandText = InsertCashMovementSql;
            movementCommand.Parameters.Add("@movementId", MySqlDbType.Int64).Value = movementId;
            movementCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            movementCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = WithdrawalMovementType;
            movementCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                truncatedDescription is null ? DBNull.Value : truncatedDescription;
            movementCommand.Parameters.Add("@amount", MySqlDbType.Decimal).Value =
                RoundMoney(finalWithdrawalAmount.Value);
            await movementCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var openingAmount = await ScalarDecimalAsync(
            connection,
            transaction,
            SelectCashOpeningSql,
            [("@cashId", cashId)],
            cancellationToken).ConfigureAwait(false);
        var sales = await ScalarDecimalAsync(
            connection,
            transaction,
            SelectCashSalesSql,
            [("@cashId", cashId)],
            cancellationToken).ConfigureAwait(false);
        var supplies = await ScalarDecimalAsync(
            connection,
            transaction,
            SelectCashMovementSumSql,
            [("@cashId", cashId), ("@movementType", SupplyMovementType)],
            cancellationToken).ConfigureAwait(false);
        var withdrawals = await ScalarDecimalAsync(
            connection,
            transaction,
            SelectCashMovementSumSql,
            [("@cashId", cashId), ("@movementType", WithdrawalMovementType)],
            cancellationToken).ConfigureAwait(false);
        var closingAmount = RoundMoney(openingAmount + sales + supplies - withdrawals);

        await using (var closeCommand = connection.CreateCommand())
        {
            closeCommand.Transaction = transaction;
            closeCommand.CommandText = UpdateCloseCashSql;
            closeCommand.Parameters.Add("@closingAmount", MySqlDbType.Decimal).Value = closingAmount;
            closeCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            await closeCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        var currencies = new List<(long CurrencyId, decimal Amount)>();
        await using (var currencyCommand = connection.CreateCommand())
        {
            currencyCommand.Transaction = transaction;
            currencyCommand.CommandText = SelectCashCurrenciesSql;
            currencyCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            await using var reader = await currencyCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                currencies.Add((
                    Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                    RoundMoney(reader.IsDBNull(1)
                        ? 0m
                        : Convert.ToDecimal(reader.GetValue(1), CultureInfo.InvariantCulture))));
            }
        }

        foreach (var (currencyId, amount) in currencies)
        {
            var currencyMovementId = await NextUuidAsync(connection, transaction, cancellationToken);
            await using var currencyInsert = connection.CreateCommand();
            currencyInsert.Transaction = transaction;
            currencyInsert.CommandText = InsertCashCurrencySql;
            currencyInsert.Parameters.Add("@id", MySqlDbType.Int64).Value = currencyMovementId;
            currencyInsert.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            currencyInsert.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
            currencyInsert.Parameters.Add("@amount", MySqlDbType.Decimal).Value = amount;
            await currencyInsert.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CashCloseResult(
            CashCloseOutcome.Success,
            cashId.ToString(CultureInfo.InvariantCulture),
            closingAmount);
    }

    public async Task<CashMovementResult> AddCashMovementAsync(
        long companyId,
        long userId,
        CashMovementType type,
        decimal amount,
        string description,
        string? machineName,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var funcId = await SelectFuncIdAsync(connection, transaction, userId, cancellationToken);
        if (funcId is null)
        {
            return new CashMovementResult(CashMovementOutcome.NotFound);
        }

        long cashId;
        await using (var cashCommand = connection.CreateCommand())
        {
            cashCommand.Transaction = transaction;
            cashCommand.CommandText = SelectOpenCashForFuncForUpdateSql;
            cashCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            cashCommand.Parameters.Add("@funcId", MySqlDbType.Int64).Value = funcId.Value;
            await using var reader = await cashCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new CashMovementResult(CashMovementOutcome.NotFound);
            }

            cashId = reader.GetInt64(0);
        }

        var machineMismatch = await ValidateMachineAsync(
            connection,
            transaction,
            cashId,
            machineName,
            cancellationToken);
        if (machineMismatch is not null)
        {
            return new CashMovementResult(
                CashMovementOutcome.MachineMismatch,
                OpenMachineName: machineMismatch);
        }

        var roundedAmount = RoundMoney(amount);
        var movementId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var movementCommand = connection.CreateCommand())
        {
            movementCommand.Transaction = transaction;
            movementCommand.CommandText = InsertCashMovementSql;
            movementCommand.Parameters.Add("@movementId", MySqlDbType.Int64).Value = movementId;
            movementCommand.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
            movementCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = (int)type;
            movementCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                description.Trim();
            movementCommand.Parameters.Add("@amount", MySqlDbType.Decimal).Value = roundedAmount;
            await movementCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CashMovementResult(
            CashMovementOutcome.Success,
            movementId.ToString(CultureInfo.InvariantCulture),
            cashId.ToString(CultureInfo.InvariantCulture),
            (int)type,
            roundedAmount);
    }

    internal static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static int ParseConfigInt(string? value) =>
        int.TryParse(
            value?.Trim(),
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out var parsed)
            ? parsed
            : -1;

    internal static decimal ParseConfigDecimal(string? value)
    {
        var normalized = value?.Trim().Replace(',', '.') ?? string.Empty;
        return decimal.TryParse(
            normalized,
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsed)
            ? RoundMoney(parsed)
            : 0m;
    }

    private static string? Truncate(string? value, int maximumLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return value.Length <= maximumLength ? value : value[..maximumLength];
    }

    private static async Task<long?> SelectFuncIdAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectFuncIdSql;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<string?> SelectConfigAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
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
        return result is null || result is DBNull ? null : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    private static async Task<string?> ValidateMachineAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long cashId,
        string? machineName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(machineName))
        {
            return null;
        }

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCashPdvMachineSql;
        command.Parameters.Add("@cashId", MySqlDbType.Int64).Value = cashId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        var openMachine = result is null || result is DBNull
            ? string.Empty
            : Convert.ToString(result, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        if (openMachine.Length == 0)
        {
            return null;
        }

        return string.Equals(openMachine, machineName.Trim(), StringComparison.OrdinalIgnoreCase)
            ? null
            : openMachine;
    }

    private static async Task<long> NextCashNumberAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        bool exists;
        long current;
        await using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = SelectSeqForUpdateSql;
            selectCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            selectCommand.Parameters.Add("@key", MySqlDbType.VarChar).Value = CashSequenceKey;
            await using var reader = await selectCommand.ExecuteReaderAsync(cancellationToken);
            exists = await reader.ReadAsync(cancellationToken);
            current = exists && !reader.IsDBNull(0)
                ? Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture)
                : -1;
        }

        if (!exists || current < 0)
        {
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSeqSql;
            insertCommand.Parameters.Add("@key", MySqlDbType.VarChar).Value = CashSequenceKey;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            return 1;
        }

        var next = current + 1;
        await using var updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText = UpdateSeqSql;
        updateCommand.Parameters.Add("@sequential", MySqlDbType.Int64).Value = next;
        updateCommand.Parameters.Add("@key", MySqlDbType.VarChar).Value = CashSequenceKey;
        updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        return next;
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

    private static async Task<long> ScalarInt64Async(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        (string Name, long Value) parameter,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add(parameter.Name, MySqlDbType.Int64).Value = parameter.Value;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<long> ScalarInt64Async(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        (string Name, long Value) first,
        (string Name, long Value) second,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add(first.Name, MySqlDbType.Int64).Value = first.Value;
        command.Parameters.Add(second.Name, MySqlDbType.Int64).Value = second.Value;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<decimal> ScalarDecimalAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        (string Name, long Value)[] parameters,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var parameter = command.Parameters.Add(name, MySqlDbType.Int64);
            parameter.Value = value;
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0m
            : RoundMoney(Convert.ToDecimal(result, CultureInfo.InvariantCulture));
    }
}
