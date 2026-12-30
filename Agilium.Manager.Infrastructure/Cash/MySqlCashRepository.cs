using System.Globalization;
using Agilium.Manager.Application.Cash;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Cash;

public sealed class MySqlCashRepository : ICashRepository
{
    internal const string CashRegisterSource =
        "FROM caixa AS c " +
        "INNER JOIN turno AS t ON t.IDTURNO = c.IDTURNO " +
        "INNER JOIN pdv AS p ON p.IDPDV = c.IDPDV " +
        "INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC ";

    internal const string CashRegisterAmountExpression =
        "CASE WHEN c.STCAIXA = 1 THEN " +
        "COALESCE(c.VLABT, 0) " +
        "+ (SELECT COALESCE(SUM(v.VLTOTAL), 0) FROM venda AS v " +
        "WHERE v.IDCAIXA = c.IDCAIXA AND v.STVENDA = 1) " +
        "+ (SELECT COALESCE(SUM(m.VLMOV), 0) FROM caixa_mov AS m " +
        "WHERE m.IDCAIXA = c.IDCAIXA AND m.TPMOV = 2 AND m.STMOV = 1) " +
        "- (SELECT COALESCE(SUM(m.VLMOV), 0) FROM caixa_mov AS m " +
        "WHERE m.IDCAIXA = c.IDCAIXA AND m.TPMOV = 1 AND m.STMOV = 1) " +
        "ELSE COALESCE(c.VLFECH, 0) END";

    internal static readonly string CashRegisterSelectSql =
        "SELECT c.IDCAIXA, c.SQCAIXA, c.STCAIXA, f.NMFUNC, t.NUTURNO, p.DSPDV, c.DTHRABT, " +
        "c.VLABT, c.DTHRFECH, " + CashRegisterAmountExpression + " AS VLREF " +
        CashRegisterSource + BuildCashRegisterWhere() +
        " ORDER BY c.SQCAIXA DESC, f.NMFUNC, c.IDCAIXA DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal static readonly string CashRegisterCountSql =
        "SELECT COUNT(*) " + CashRegisterSource + BuildCashRegisterWhere();

    internal const string CashRegisterByIdSql =
        "SELECT c.IDCAIXA, c.SQCAIXA, c.STCAIXA, f.NMFUNC, t.NUTURNO, p.DSPDV, c.DTHRABT, " +
        "c.VLABT, c.DTHRFECH, " + CashRegisterAmountExpression + " AS VLREF " +
        CashRegisterSource + "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId LIMIT 1";

    internal const string CashRegisterExistsSql =
        "SELECT COUNT(*) FROM caixa WHERE IDCAIXA = @cashRegisterId AND IDEMPRESA = @companyId";

    internal const string SalesSql =
        "SELECT v.IDVENDA, v.SQVENDA, v.DTHRVENDA, v.VLVENDA, v.VLACRES, v.VLDESC, v.VLTOTAL, " +
        "v.STVENDA, l.NMCLIENTE, v.NUCPFCNPJ " +
        "FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA " +
        "LEFT JOIN cliente AS l ON l.IDCLIENTE = v.IDCLIENTE " +
        "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId " +
        "ORDER BY v.SQVENDA, v.IDVENDA " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string SalesCountSql =
        "SELECT COUNT(*) FROM venda AS v " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA " +
        "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId";

    internal const string MovementsSql =
        "SELECT m.IDCAIXA_MOV, m.TPMOV, m.DSMOV, m.VLMOV, m.STMOV " +
        "FROM caixa_mov AS m " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = m.IDCAIXA " +
        "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId " +
        "ORDER BY m.IDCAIXA_MOV " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string MovementsCountSql =
        "SELECT COUNT(*) FROM caixa_mov AS m " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = m.IDCAIXA " +
        "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId";

    internal const string CoinsSql =
        "SELECT cm.IDCAIXA_MOEDA, COALESCE(mo.DSMOEDA, ''), cm.VLMOEDAORIGINAL, " +
        "cm.VLMOEDACORRECAO, u.nome, cm.DTHRCORRECAO " +
        "FROM caixa_moeda AS cm " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = cm.IDCAIXA " +
        "LEFT JOIN moeda AS mo ON mo.IDMOEDA = cm.IDMOEDA " +
        "LEFT JOIN ca_usuarios AS u ON u.id_usuario = cm.IDUSUARIOCORRECAO " +
        "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId " +
        "ORDER BY cm.VLMOEDAORIGINAL DESC, cm.IDCAIXA_MOEDA " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CoinsCountSql =
        "SELECT COUNT(*) FROM caixa_moeda AS cm " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = cm.IDCAIXA " +
        "WHERE c.IDCAIXA = @cashRegisterId AND c.IDEMPRESA = @companyId";

    internal const string CoinForCorrectionSql =
        "SELECT cm.IDCAIXA_MOEDA " +
        "FROM caixa_moeda AS cm " +
        "INNER JOIN caixa AS c ON c.IDCAIXA = cm.IDCAIXA " +
        "WHERE cm.IDCAIXA_MOEDA = @coinId AND cm.IDCAIXA = @cashRegisterId " +
        "AND c.IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string UpdateCoinCorrectionSql =
        "UPDATE caixa_moeda SET VLMOEDACORRECAO = @correctedAmount, " +
        "IDUSUARIOCORRECAO = @userId, DTHRCORRECAO = NOW() " +
        "WHERE IDCAIXA_MOEDA = @coinId AND IDCAIXA = @cashRegisterId";

    internal const string CoinByIdSql =
        "SELECT cm.IDCAIXA_MOEDA, COALESCE(mo.DSMOEDA, ''), cm.VLMOEDAORIGINAL, " +
        "cm.VLMOEDACORRECAO, u.nome, cm.DTHRCORRECAO " +
        "FROM caixa_moeda AS cm " +
        "LEFT JOIN moeda AS mo ON mo.IDMOEDA = cm.IDMOEDA " +
        "LEFT JOIN ca_usuarios AS u ON u.id_usuario = cm.IDUSUARIOCORRECAO " +
        "WHERE cm.IDCAIXA_MOEDA = @coinId AND cm.IDCAIXA = @cashRegisterId LIMIT 1";

    internal const string ShiftSource =
        "FROM turno AS T " +
        "INNER JOIN empresa AS E ON T.IDEMPRESA = E.IDEMPRESA " +
        "LEFT JOIN ca_usuarios AS USUINI ON T.IDUSUARIOINI = USUINI.id_usuario " +
        "LEFT JOIN ca_usuarios AS USUFIM ON T.IDUSUARIOFIM = USUFIM.id_usuario ";

    internal static readonly string ShiftSelectSql =
        "SELECT T.IDTURNO, T.NUTURNO, T.DTTURNO, T.DTHRINI, T.DTHRFIM, E.NMFANTASIA, " +
        "USUINI.NOME, USUFIM.NOME, T.DSOBS " +
        ShiftSource + BuildShiftWhere() +
        " ORDER BY T.DTHRINI DESC, T.DTHRFIM DESC, T.IDTURNO DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal static readonly string ShiftCountSql =
        "SELECT COUNT(*) " + ShiftSource + BuildShiftWhere();

    internal const string ShiftOpenSql =
        "SELECT T.IDTURNO, T.NUTURNO, T.DTTURNO, T.DTHRINI, T.DTHRFIM, E.NMFANTASIA, " +
        "USUINI.NOME, USUFIM.NOME, T.DSOBS " +
        ShiftSource + "WHERE T.IDEMPRESA = @companyId AND T.DTHRFIM IS NULL " +
        "ORDER BY T.DTHRINI DESC, T.IDTURNO DESC LIMIT 1";

    internal const string SelectOpenShiftForUpdateSql =
        "SELECT IDTURNO, NUTURNO FROM turno " +
        "WHERE IDEMPRESA = @companyId AND DTHRFIM IS NULL LIMIT 1 FOR UPDATE";

    internal const string SelectNextShiftNumberSql =
        "SELECT COALESCE(MAX(NUTURNO), 0) FROM turno " +
        "WHERE IDEMPRESA = @companyId AND DTTURNO = CURDATE()";

    internal const string InsertShiftSql =
        "INSERT INTO turno (IDTURNO, IDEMPRESA, IDUSUARIOINI, DTTURNO, NUTURNO, DTHRINI) " +
        "VALUES (@id, @companyId, @userId, CURDATE(), @number, NOW())";

    internal const string SelectShiftForCloseSql =
        "SELECT IDTURNO, NUTURNO, DTHRFIM FROM turno " +
        "WHERE IDTURNO = @shiftId AND IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string CountOpenCashForShiftSql =
        "SELECT COUNT(*) FROM caixa " +
        "WHERE ((STCAIXA = 1) OR (DTHRFECH IS NULL)) " +
        "AND IDEMPRESA = @companyId AND IDTURNO = @shiftId";

    internal const string CloseShiftSql =
        "UPDATE turno SET IDUSUARIOFIM = @userId, DTHRFIM = NOW(), DSOBS = @observations " +
        "WHERE IDTURNO = @shiftId AND IDEMPRESA = @companyId";

    internal const string ShiftUuidSql = "SELECT UUID_SHORT()";

    private readonly string _connectionString;

    public MySqlCashRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<CashRegisterPage> GetCashRegistersAsync(
        long companyId,
        CashRegisterQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CashRegisterCountSql;
        AddCashRegisterParameters(countCommand, companyId, pattern, query.Status);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = CashRegisterSelectSql;
        AddCashRegisterParameters(pageCommand, companyId, pattern, query.Status);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<CashRegisterItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadCashRegister(reader));
        }

        return new CashRegisterPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<CashRegisterItem?> GetCashRegisterAsync(
        long companyId,
        long cashRegisterId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = CashRegisterByIdSql;
        command.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadCashRegister(reader) : null;
    }

    public async Task<CashSalePage?> GetSalesAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ExistsAsync(connection, companyId, cashRegisterId, cancellationToken))
        {
            return null;
        }

        var offset = ((long)page - 1) * pageSize;
        var totalCount = await CountAsync(
            connection,
            SalesCountSql,
            companyId,
            cashRegisterId,
            cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SalesSql;
        AddSublistParameters(command, companyId, cashRegisterId, pageSize, offset);
        var items = new List<CashSaleItem>(pageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new CashSaleItem(
                Number(reader, 0),
                reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
                ReadDateTime(reader, 2),
                ReadMoney(reader, 3),
                ReadMoney(reader, 4),
                ReadMoney(reader, 5),
                ReadMoney(reader, 6),
                reader.IsDBNull(7)
                    ? "unknown"
                    : Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture) == 1
                        ? "active"
                        : "cancelled",
                ReadString(reader, 8),
                ReadString(reader, 9)));
        }

        return new CashSalePage([.. items], page, pageSize, totalCount);
    }

    public async Task<CashMovementPage?> GetMovementsAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ExistsAsync(connection, companyId, cashRegisterId, cancellationToken))
        {
            return null;
        }

        var offset = ((long)page - 1) * pageSize;
        var totalCount = await CountAsync(
            connection,
            MovementsCountSql,
            companyId,
            cashRegisterId,
            cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = MovementsSql;
        AddSublistParameters(command, companyId, cashRegisterId, pageSize, offset);
        var items = new List<CashMovementItem>(pageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new CashMovementItem(
                Number(reader, 0),
                MapMovementType(reader.IsDBNull(1) ? null : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture)),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                ReadMoney(reader, 3),
                reader.IsDBNull(4)
                    ? "unknown"
                    : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture) == 1
                        ? "active"
                        : "cancelled"));
        }

        return new CashMovementPage([.. items], page, pageSize, totalCount);
    }

    public async Task<CashCoinPage?> GetCoinsAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ExistsAsync(connection, companyId, cashRegisterId, cancellationToken))
        {
            return null;
        }

        var offset = ((long)page - 1) * pageSize;
        var totalCount = await CountAsync(
            connection,
            CoinsCountSql,
            companyId,
            cashRegisterId,
            cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = CoinsSql;
        AddSublistParameters(command, companyId, cashRegisterId, pageSize, offset);
        var items = new List<CashCoinItem>(pageSize);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadCoin(reader));
        }

        return new CashCoinPage([.. items], page, pageSize, totalCount);
    }

    public async Task<CashCoinCorrectionResult> CorrectCoinAsync(
        long companyId,
        long userId,
        long cashRegisterId,
        long coinId,
        decimal correctedAmount,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var coinCommand = connection.CreateCommand())
        {
            coinCommand.Transaction = transaction;
            coinCommand.CommandText = CoinForCorrectionSql;
            coinCommand.Parameters.Add("@coinId", MySqlDbType.Int64).Value = coinId;
            coinCommand.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
            coinCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            if (await coinCommand.ExecuteScalarAsync(cancellationToken) is null)
            {
                var cashExists = await ExistsInTransactionAsync(
                    connection,
                    transaction,
                    companyId,
                    cashRegisterId,
                    cancellationToken);
                return new CashCoinCorrectionResult(
                    cashExists
                        ? CashCoinCorrectionOutcome.CoinNotFound
                        : CashCoinCorrectionOutcome.CashRegisterNotFound);
            }
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateCoinCorrectionSql;
            updateCommand.Parameters.Add("@correctedAmount", MySqlDbType.Double).Value =
                (double)correctedAmount;
            updateCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            updateCommand.Parameters.Add("@coinId", MySqlDbType.Int64).Value = coinId;
            updateCommand.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        CashCoinItem? coin = null;
        await using (var readCommand = connection.CreateCommand())
        {
            readCommand.Transaction = transaction;
            readCommand.CommandText = CoinByIdSql;
            readCommand.Parameters.Add("@coinId", MySqlDbType.Int64).Value = coinId;
            readCommand.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
            await using var reader = await readCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                coin = ReadCoin(reader);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new CashCoinCorrectionResult(CashCoinCorrectionOutcome.Success, coin);
    }

    public async Task<ShiftPage> GetShiftsAsync(
        long companyId,
        ShiftQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = ShiftCountSql;
        AddShiftParameters(countCommand, companyId, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = ShiftSelectSql;
        AddShiftParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<ShiftItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadShift(reader));
        }

        return new ShiftPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<ShiftItem?> GetOpenShiftAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = ShiftOpenSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadShift(reader) : null;
    }

    public async Task<ShiftWriteResult> OpenShiftAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var openCommand = connection.CreateCommand())
        {
            openCommand.Transaction = transaction;
            openCommand.CommandText = SelectOpenShiftForUpdateSql;
            openCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await openCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return new ShiftWriteResult(ShiftWriteOutcome.AlreadyOpen);
            }
        }

        int nextNumber;
        await using (var numberCommand = connection.CreateCommand())
        {
            numberCommand.Transaction = transaction;
            numberCommand.CommandText = SelectNextShiftNumberSql;
            numberCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            nextNumber = checked((int)Convert.ToInt64(
                await numberCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture)) + 1;
        }

        long shiftId;
        await using (var idCommand = connection.CreateCommand())
        {
            idCommand.Transaction = transaction;
            idCommand.CommandText = ShiftUuidSql;
            shiftId = Convert.ToInt64(
                await idCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
        }

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertShiftSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = shiftId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            insertCommand.Parameters.Add("@number", MySqlDbType.Int32).Value = nextNumber;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ShiftWriteResult(
            ShiftWriteOutcome.Success,
            shiftId.ToString(CultureInfo.InvariantCulture),
            nextNumber);
    }

    public async Task<ShiftWriteResult> CloseShiftAsync(
        long companyId,
        long userId,
        long shiftId,
        string? observations,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int? number;
        await using (var shiftCommand = connection.CreateCommand())
        {
            shiftCommand.Transaction = transaction;
            shiftCommand.CommandText = SelectShiftForCloseSql;
            shiftCommand.Parameters.Add("@shiftId", MySqlDbType.Int64).Value = shiftId;
            shiftCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await shiftCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ShiftWriteResult(ShiftWriteOutcome.NotFound);
            }

            number = reader.IsDBNull(1)
                ? null
                : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
            if (!reader.IsDBNull(2))
            {
                return new ShiftWriteResult(ShiftWriteOutcome.AlreadyClosed);
            }
        }

        await using (var cashCommand = connection.CreateCommand())
        {
            cashCommand.Transaction = transaction;
            cashCommand.CommandText = CountOpenCashForShiftSql;
            cashCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            cashCommand.Parameters.Add("@shiftId", MySqlDbType.Int64).Value = shiftId;
            var openCash = Convert.ToInt64(
                await cashCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (openCash > 0)
            {
                return new ShiftWriteResult(ShiftWriteOutcome.HasOpenCash);
            }
        }

        await using (var closeCommand = connection.CreateCommand())
        {
            closeCommand.Transaction = transaction;
            closeCommand.CommandText = CloseShiftSql;
            closeCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            closeCommand.Parameters.Add("@observations", MySqlDbType.VarChar).Value =
                observations is null ? DBNull.Value : observations;
            closeCommand.Parameters.Add("@shiftId", MySqlDbType.Int64).Value = shiftId;
            closeCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await closeCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ShiftWriteResult(
            ShiftWriteOutcome.Success,
            shiftId.ToString(CultureInfo.InvariantCulture),
            number);
    }

    internal static string MapMovementType(int? value) => value switch
    {
        1 => "sangria",
        2 => "suprimento",
        _ => "unknown"
    };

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

    private static string BuildCashRegisterWhere() =>
        "WHERE c.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR c.STCAIXA = @status) " +
        "AND (@pattern IS NULL OR CAST(c.SQCAIXA AS CHAR) LIKE @pattern " +
        "OR p.DSPDV LIKE @pattern OR f.NMFUNC LIKE @pattern) ";

    private static string BuildShiftWhere() =>
        "WHERE T.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR E.NMFANTASIA LIKE @pattern OR USUINI.NOME LIKE @pattern " +
        "OR USUFIM.NOME LIKE @pattern OR T.DSOBS LIKE @pattern " +
        "OR CAST(T.NUTURNO AS CHAR) LIKE @pattern) " +
        "AND (@dateFrom IS NULL OR T.DTTURNO >= @dateFrom) " +
        "AND (@dateTo IS NULL OR T.DTTURNO <= @dateTo) ";

    private static void AddCashRegisterParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        int? status)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            status is null ? DBNull.Value : status.Value;
    }

    private static void AddSublistParameters(
        MySqlCommand command,
        long companyId,
        long cashRegisterId,
        int pageSize,
        long offset)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
        command.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = pageSize;
        command.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;
    }

    private static void AddShiftParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        ShiftQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@dateFrom", MySqlDbType.Date).Value =
            query.DateFrom is null ? DBNull.Value : query.DateFrom.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@dateTo", MySqlDbType.Date).Value =
            query.DateTo is null ? DBNull.Value : query.DateTo.Value.ToDateTime(TimeOnly.MinValue);
    }

    private static async Task<bool> ExistsAsync(
        MySqlConnection connection,
        long companyId,
        long cashRegisterId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = CashRegisterExistsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<bool> ExistsInTransactionAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long cashRegisterId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = CashRegisterExistsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<long> CountAsync(
        MySqlConnection connection,
        string sql,
        long companyId,
        long cashRegisterId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@cashRegisterId", MySqlDbType.Int64).Value = cashRegisterId;
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static CashCoinItem ReadCoin(MySqlDataReader reader) =>
        new(
            Number(reader, 0),
            reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
            ReadMoney(reader, 2),
            ReadOptionalMoney(reader, 3),
            ReadString(reader, 4),
            ReadDateTime(reader, 5));

    private static ShiftItem ReadShift(MySqlDataReader reader) =>
        new(
            Number(reader, 0),
            reader.IsDBNull(1) ? null : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
            reader.IsDBNull(2) ? null : DateOnly.FromDateTime(reader.GetDateTime(2)),
            ReadDateTime(reader, 3),
            ReadDateTime(reader, 4),
            reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
            ReadString(reader, 6),
            ReadString(reader, 7),
            ReadString(reader, 8));

    private static CashRegisterItem ReadCashRegister(MySqlDataReader reader) =>
        new(
            Number(reader, 0),
            reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
            reader.IsDBNull(2)
                ? "unknown"
                : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) == 1
                    ? "open"
                    : "closed",
            reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
            reader.IsDBNull(4) ? null : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture),
            reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
            ReadDateTime(reader, 6),
            ReadMoney(reader, 7),
            ReadDateTime(reader, 8),
            ReadMoney(reader, 9));

    private static string Number(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static DateTime? ReadDateTime(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);

    private static decimal ReadMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Math.Round(
                Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture),
                2,
                MidpointRounding.AwayFromZero);

    private static decimal? ReadOptionalMoney(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Math.Round(
                Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture),
                2,
                MidpointRounding.AwayFromZero);
}
