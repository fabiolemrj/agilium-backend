using System.Globalization;
using Agilium.Manager.Application.Pdvs;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Pdvs;

public sealed class MySqlPdvRepository : IPdvRepository
{
    internal const string SelectPageSql =
        "SELECT P.IDPDV, P.CDPDV, P.DSPDV, P.STPDV, P.NMMAQUINA, P.IDESTOQUE, E.DSESTOQUE, " +
        "P.DSCAMINHO_CERT " +
        "FROM pdv AS P " +
        "LEFT JOIN estoque AS E ON E.IDESTOQUE = P.IDESTOQUE " +
        "WHERE P.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR P.STPDV = @status) " +
        "AND (@pattern IS NULL OR P.CDPDV LIKE @pattern OR P.DSPDV LIKE @pattern " +
        "OR E.DSESTOQUE LIKE @pattern) " +
        "ORDER BY P.DSPDV " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountPageSql =
        "SELECT COUNT(*) FROM pdv AS P " +
        "LEFT JOIN estoque AS E ON E.IDESTOQUE = P.IDESTOQUE " +
        "WHERE P.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR P.STPDV = @status) " +
        "AND (@pattern IS NULL OR P.CDPDV LIKE @pattern OR P.DSPDV LIKE @pattern " +
        "OR E.DSESTOQUE LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT P.IDPDV, P.CDPDV, P.DSPDV, P.STPDV, P.NMMAQUINA, P.IDESTOQUE, E.DSESTOQUE, " +
        "P.DSCAMINHO_CERT, " +
        "CASE WHEN P.DSSENHA_CERT IS NULL OR P.DSSENHA_CERT = '' THEN 0 ELSE 1 END, " +
        "P.NMIMPRESSORA, P.DSPORTAIMPRESSORA, P.STGAVETA, P.CDMODELOBAL, P.CDHANDSHAKEBAL, " +
        "P.CDPARITYBAL, P.CDSERIALSTOPBITBAL, P.NUDATABITBAL, P.NUBAUDRATEBAL, P.DSPORTABAL " +
        "FROM pdv AS P " +
        "LEFT JOIN estoque AS E ON E.IDESTOQUE = P.IDESTOQUE " +
        "WHERE P.IDPDV = @pdvId AND P.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectExistingCodeSql =
        "SELECT CDPDV FROM pdv WHERE IDPDV = @pdvId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectMachineSql =
        "SELECT NMMAQUINA FROM pdv WHERE IDPDV = @pdvId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectStocksSql =
        "SELECT IDESTOQUE, DSESTOQUE FROM estoque " +
        "WHERE IDEMPRESA = @companyId ORDER BY DSESTOQUE";

    internal const string StockExistsSql =
        "SELECT COUNT(*) FROM estoque " +
        "WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId";

    internal const string CodeInUseSql =
        "SELECT COUNT(*) FROM pdv " +
        "WHERE IDEMPRESA = @companyId AND CDPDV = @code AND IDPDV <> @excludeId";

    internal const string NextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDPDV AS UNSIGNED)), 0) FROM pdv WHERE IDEMPRESA = @companyId";

    internal const string InUseSql =
        "SELECT (SELECT COUNT(*) FROM caixa WHERE IDPDV = @pdvId) " +
        "+ (SELECT COUNT(*) FROM pedido WHERE IDPDV = @pdvId)";

    internal const string InsertSql =
        "INSERT INTO pdv (IDPDV, IDEMPRESA, IDESTOQUE, CDPDV, DSPDV, STPDV, NMMAQUINA, " +
        "DSCAMINHO_CERT, DSSENHA_CERT, NMIMPRESSORA, STGAVETA, DSPORTAIMPRESSORA, CDMODELOBAL, " +
        "CDHANDSHAKEBAL, CDPARITYBAL, CDSERIALSTOPBITBAL, NUDATABITBAL, NUBAUDRATEBAL, DSPORTABAL) " +
        "VALUES (@id, @companyId, @stockId, @code, @name, @status, NULL, @certificatePath, " +
        "@certificatePassword, @printerName, @usesDrawer, @printerPort, @scaleModel, " +
        "@scaleHandshake, @scaleParity, @scaleStopBits, @scaleDataBits, @scaleBaudRate, " +
        "@scalePort)";

    internal const string UpdateSql =
        "UPDATE pdv SET IDESTOQUE = @stockId, CDPDV = @code, DSPDV = @name, STPDV = @status, " +
        "DSCAMINHO_CERT = @certificatePath, " +
        "DSSENHA_CERT = CASE WHEN @updatePassword = 0 THEN DSSENHA_CERT " +
        "ELSE @certificatePassword END, " +
        "NMIMPRESSORA = @printerName, STGAVETA = @usesDrawer, DSPORTAIMPRESSORA = @printerPort, " +
        "CDMODELOBAL = @scaleModel, CDHANDSHAKEBAL = @scaleHandshake, CDPARITYBAL = @scaleParity, " +
        "CDSERIALSTOPBITBAL = @scaleStopBits, NUDATABITBAL = @scaleDataBits, " +
        "NUBAUDRATEBAL = @scaleBaudRate, DSPORTABAL = @scalePort " +
        "WHERE IDPDV = @pdvId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM pdv WHERE IDPDV = @pdvId AND IDEMPRESA = @companyId";

    internal const string DetachMachineSql =
        "UPDATE pdv SET NMMAQUINA = NULL WHERE IDPDV = @pdvId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int ActiveStatus = 1;
    internal const int UnsetBalanceIndex = -1;
    internal const int DefaultBalanceNumber = 0;

    private readonly string _connectionString;

    public MySqlPdvRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<PdvPage> GetPageAsync(
        long companyId,
        PdvQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountPageSql;
        AddListParameters(countCommand, companyId, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddListParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<PdvListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new PdvPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<PdvDetail?> GetByIdAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new PdvDetail(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadInt(reader, 3),
            ReadNullableInt64AsString(reader, 5),
            ReadString(reader, 6),
            ReadString(reader, 4),
            ReadString(reader, 7),
            ReadInt(reader, 8) == 1,
            ReadString(reader, 9),
            ReadString(reader, 10),
            ReadInt(reader, 11),
            ReadInt(reader, 12),
            ReadInt(reader, 13),
            ReadInt(reader, 14),
            ReadInt(reader, 15),
            ReadInt(reader, 16),
            ReadInt(reader, 17),
            ReadString(reader, 18));
    }

    public async Task<PdvLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectStocksSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;

        var stocks = new List<PdvStockReference>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            stocks.Add(new PdvStockReference(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return new PdvLookups([.. stocks]);
    }

    public async Task<PdvWriteResult> CreateAsync(
        long companyId,
        PdvWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await StockExistsAsync(connection, transaction, companyId, input.StockId, cancellationToken))
        {
            return new PdvWriteResult(PdvOutcome.InvalidStock);
        }

        string code;
        if (input.Code is null)
        {
            code = FormatCode(
                await NextCodeAsync(connection, transaction, companyId, cancellationToken) + 1);
        }
        else
        {
            if (await CodeInUseAsync(connection, transaction, companyId, input.Code, 0, cancellationToken))
            {
                return new PdvWriteResult(PdvOutcome.CodeInUse);
            }

            code = input.Code;
        }

        var id = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSql;
            AddWriteParameters(command, companyId, input, code);
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            command.Parameters.Add("@certificatePassword", MySqlDbType.VarChar).Value =
                (object?)NormalizePasswordForStore(input.CertificatePassword) ?? DBNull.Value;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PdvWriteResult(
            PdvOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PdvWriteResult> UpdateAsync(
        long companyId,
        long pdvId,
        PdvWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var existingCode = await ReadExistingCodeAsync(
            connection,
            transaction,
            companyId,
            pdvId,
            cancellationToken);
        if (existingCode is null)
        {
            return new PdvWriteResult(PdvOutcome.NotFound);
        }

        if (!await StockExistsAsync(connection, transaction, companyId, input.StockId, cancellationToken))
        {
            return new PdvWriteResult(PdvOutcome.InvalidStock);
        }

        var code = existingCode;
        if (input.Code is not null)
        {
            if (await CodeInUseAsync(
                    connection,
                    transaction,
                    companyId,
                    input.Code,
                    pdvId,
                    cancellationToken))
            {
                return new PdvWriteResult(PdvOutcome.CodeInUse);
            }

            code = input.Code;
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            AddWriteParameters(command, companyId, input, code);
            command.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
            command.Parameters.Add("@updatePassword", MySqlDbType.Int32).Value =
                input.CertificatePassword is null ? 0 : 1;
            command.Parameters.Add("@certificatePassword", MySqlDbType.VarChar).Value =
                (object?)NormalizePasswordForStore(input.CertificatePassword) ?? DBNull.Value;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PdvWriteResult(
            PdvOutcome.Success,
            pdvId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<PdvWriteResult> DeleteAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await PdvExistsAsync(connection, transaction, companyId, pdvId, cancellationToken))
        {
            return new PdvWriteResult(PdvOutcome.NotFound);
        }

        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = InUseSql;
            countCommand.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
            var inUse = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new PdvWriteResult(PdvOutcome.InUse);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSql;
            command.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PdvWriteResult(PdvOutcome.Success);
    }

    public async Task<PdvWriteResult> DetachMachineAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        string? machine;
        await using (var readCommand = connection.CreateCommand())
        {
            readCommand.Transaction = transaction;
            readCommand.CommandText = SelectMachineSql;
            readCommand.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
            readCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await readCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new PdvWriteResult(PdvOutcome.NotFound);
            }

            machine = ReadString(reader, 0);
        }

        if (string.IsNullOrWhiteSpace(machine))
        {
            return new PdvWriteResult(PdvOutcome.MachineNotAssociated);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DetachMachineSql;
            command.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PdvWriteResult(
            PdvOutcome.Success,
            pdvId.ToString(CultureInfo.InvariantCulture));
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

    internal static string FormatCode(long value) =>
        value.ToString("D6", CultureInfo.InvariantCulture);

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        PdvQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static void AddWriteParameters(
        MySqlCommand command,
        long companyId,
        PdvWriteInput input,
        string code)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = input.StockId;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status;
        command.Parameters.Add("@certificatePath", MySqlDbType.VarChar).Value =
            (object?)input.CertificatePath ?? DBNull.Value;
        command.Parameters.Add("@printerName", MySqlDbType.VarChar).Value =
            (object?)input.PrinterName ?? DBNull.Value;
        command.Parameters.Add("@printerPort", MySqlDbType.VarChar).Value =
            (object?)input.PrinterPort ?? DBNull.Value;
        command.Parameters.Add("@usesDrawer", MySqlDbType.Int32).Value = input.UsesDrawer;
        command.Parameters.Add("@scaleModel", MySqlDbType.Int32).Value = input.ScaleModel;
        command.Parameters.Add("@scaleHandshake", MySqlDbType.Int32).Value = input.ScaleHandshake;
        command.Parameters.Add("@scaleParity", MySqlDbType.Int32).Value = input.ScaleParity;
        command.Parameters.Add("@scaleStopBits", MySqlDbType.Int32).Value = input.ScaleStopBits;
        command.Parameters.Add("@scaleDataBits", MySqlDbType.Int32).Value = input.ScaleDataBits;
        command.Parameters.Add("@scaleBaudRate", MySqlDbType.Int32).Value = input.ScaleBaudRate;
        command.Parameters.Add("@scalePort", MySqlDbType.VarChar).Value =
            (object?)input.ScalePort ?? DBNull.Value;
    }

    private static string? NormalizePasswordForStore(string? password) =>
        string.IsNullOrEmpty(password) ? null : password;

    private static async Task<bool> StockExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = StockExistsSql;
        command.Parameters.Add("@stockId", MySqlDbType.Int64).Value = stockId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<bool> CodeInUseAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        string code,
        long excludeId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = CodeInUseSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        command.Parameters.Add("@excludeId", MySqlDbType.Int64).Value = excludeId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<bool> PdvExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long pdvId,
        CancellationToken cancellationToken) =>
        await ReadExistingCodeAsync(connection, transaction, companyId, pdvId, cancellationToken)
            is not null;

    private static async Task<string?> ReadExistingCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectExistingCodeSql;
        command.Parameters.Add("@pdvId", MySqlDbType.Int64).Value = pdvId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ReadString(reader, 0) ?? string.Empty
            : null;
    }

    private static async Task<long> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = NextCodeSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? 0L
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

    private static PdvListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadInt(reader, 3),
            ReadString(reader, 4),
            ReadNullableInt64AsString(reader, 5),
            ReadString(reader, 6),
            ReadString(reader, 7));

    private static int ReadInt(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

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
}
