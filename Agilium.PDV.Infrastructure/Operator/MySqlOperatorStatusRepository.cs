using System.Globalization;
using Agilium.PDV.Application.Operator;
using MySqlConnector;

namespace Agilium.PDV.Infrastructure.Operator;

public sealed class MySqlOperatorStatusRepository : IOperatorStatusRepository
{
    internal const string SelectFuncIdSql =
        "SELECT IDFUNC FROM funcionario WHERE IDUSUARIO = @userId LIMIT 1";

    internal const string SelectOpenTurnSql =
        "SELECT IDTURNO, NUTURNO, DTTURNO, DTHRINI, IDUSUARIOINI FROM turno " +
        "WHERE IDEMPRESA = @companyId AND DTHRFIM IS NULL LIMIT 1";

    internal const string SelectOpenCashSql =
        "SELECT IDCAIXA, IDTURNO, IDPDV, SQCAIXA, STCAIXA, DTHRABT, VLABT FROM caixa " +
        "WHERE IDEMPRESA = @companyId AND IDFUNC = @funcId " +
        "AND ((STCAIXA = 1) OR (DTHRFECH IS NULL)) LIMIT 1";

    internal const string SelectCashSalesSql =
        "SELECT COALESCE(SUM(VLTOTAL), 0) FROM venda " +
        "WHERE STVENDA = 1 AND IDCAIXA = @cashId";

    internal const string SelectCashMovementSql =
        "SELECT COALESCE(SUM(VLMOV), 0) FROM caixa_mov " +
        "WHERE IDCAIXA = @cashId AND TPMOV = @movementType";

    internal const int OpenCashStatus = 1;
    internal const int ActiveSaleStatus = 1;
    internal const int WithdrawalMovementType = 1;
    internal const int SupplyMovementType = 2;

    private readonly string _connectionString;

    public MySqlOperatorStatusRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<OperatorStatus> GetAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var funcId = await SelectFuncIdAsync(connection, userId, cancellationToken);
        var turn = await SelectOpenTurnAsync(connection, companyId, cancellationToken);
        var cash = funcId is null
            ? null
            : await SelectOpenCashAsync(connection, companyId, funcId.Value, cancellationToken);

        if (cash is not null)
        {
            var sales = await SelectCashTotalAsync(
                connection,
                SelectCashSalesSql,
                cash.CashId,
                null,
                cancellationToken);
            var supplies = await SelectCashTotalAsync(
                connection,
                SelectCashMovementSql,
                cash.CashId,
                SupplyMovementType,
                cancellationToken);
            var withdrawals = await SelectCashTotalAsync(
                connection,
                SelectCashMovementSql,
                cash.CashId,
                WithdrawalMovementType,
                cancellationToken);
            var balance = RoundMoney(cash.OpeningAmount + sales + supplies - withdrawals);
            cash = cash with
            {
                SalesTotal = sales,
                SuppliesTotal = supplies,
                WithdrawalsTotal = withdrawals,
                Balance = balance
            };
        }

        return new OperatorStatus(
            companyId.ToString(CultureInfo.InvariantCulture),
            userId.ToString(CultureInfo.InvariantCulture),
            funcId?.ToString(CultureInfo.InvariantCulture),
            turn,
            cash);
    }

    internal static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static async Task<long?> SelectFuncIdAsync(
        MySqlConnection connection,
        long userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectFuncIdSql;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
    }

    private static async Task<OpenTurnStatus?> SelectOpenTurnAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectOpenTurnSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new OpenTurnStatus(
            ReadInt64AsString(reader, 0),
            reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
            FormatDateTime(reader, 2, "yyyy-MM-dd"),
            FormatDateTime(reader, 3, "yyyy-MM-dd HH:mm:ss"),
            ReadInt64AsString(reader, 4));
    }

    private static async Task<OpenCashStatus?> SelectOpenCashAsync(
        MySqlConnection connection,
        long companyId,
        long funcId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectOpenCashSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@funcId", MySqlDbType.Int64).Value = funcId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new OpenCashStatus(
            ReadInt64AsString(reader, 0),
            ReadInt64AsString(reader, 1),
            ReadInt64AsString(reader, 2),
            funcId.ToString(CultureInfo.InvariantCulture),
            reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
            reader.IsDBNull(4) ? 0 : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture),
            FormatDateTime(reader, 5, "yyyy-MM-dd HH:mm:ss"),
            RoundMoney(ReadDecimal(reader, 6)),
            0,
            0,
            0,
            0);
    }

    private static async Task<decimal> SelectCashTotalAsync(
        MySqlConnection connection,
        string sql,
        string cashId,
        int? movementType,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@cashId", MySqlDbType.Int64).Value =
            long.Parse(cashId, CultureInfo.InvariantCulture);
        if (movementType is int type)
        {
            command.Parameters.Add("@movementType", MySqlDbType.Int32).Value = type;
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0m
            : RoundMoney(Convert.ToDecimal(result, CultureInfo.InvariantCulture));
    }

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static decimal ReadDecimal(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0m
            : Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static string FormatDateTime(MySqlDataReader reader, int ordinal, string format) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : reader.GetDateTime(ordinal).ToString(format, CultureInfo.InvariantCulture);
}
