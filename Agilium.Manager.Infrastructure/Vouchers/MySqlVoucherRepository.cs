using System.Globalization;
using Agilium.Manager.Application.Vouchers;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Vouchers;

public sealed class MySqlVoucherRepository : IVoucherRepository
{
    internal const string SelectPageSql =
        "SELECT V.IDVALE, V.CDVALE, V.DTHRVALE, V.IDCLIENTE, C.NMCLIENTE, V.TPVALE, V.VLVALE, " +
        "V.STVALE, V.CDBARRA " +
        "FROM vale AS V " +
        "LEFT JOIN cliente AS C ON V.IDCLIENTE = C.IDCLIENTE " +
        "WHERE V.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR V.CDVALE LIKE @pattern OR V.CDBARRA LIKE @pattern " +
        "OR C.NMCLIENTE LIKE @pattern) " +
        "AND (@status IS NULL OR V.STVALE = @status) " +
        "AND (@dateFrom IS NULL OR V.DTHRVALE >= @dateFrom) " +
        "AND (@dateTo IS NULL OR V.DTHRVALE < @dateTo) " +
        "ORDER BY V.DTHRVALE DESC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) " +
        "FROM vale AS V " +
        "LEFT JOIN cliente AS C ON V.IDCLIENTE = C.IDCLIENTE " +
        "WHERE V.IDEMPRESA = @companyId " +
        "AND (@pattern IS NULL OR V.CDVALE LIKE @pattern OR V.CDBARRA LIKE @pattern " +
        "OR C.NMCLIENTE LIKE @pattern) " +
        "AND (@status IS NULL OR V.STVALE = @status) " +
        "AND (@dateFrom IS NULL OR V.DTHRVALE >= @dateFrom) " +
        "AND (@dateTo IS NULL OR V.DTHRVALE < @dateTo)";

    internal const string SelectByIdSql =
        "SELECT V.IDVALE, V.CDVALE, V.DTHRVALE, V.IDCLIENTE, C.NMCLIENTE, V.TPVALE, V.VLVALE, " +
        "V.STVALE, V.CDBARRA " +
        "FROM vale AS V " +
        "LEFT JOIN cliente AS C ON V.IDCLIENTE = C.IDCLIENTE " +
        "WHERE V.IDVALE = @voucherId AND V.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectClientsSql =
        "SELECT IDCLIENTE, NMCLIENTE FROM cliente " +
        "WHERE STCLIENTE = 1 " +
        "AND (@pattern IS NULL OR NMCLIENTE LIKE @pattern OR CDCLIENTE LIKE @pattern) " +
        "ORDER BY NMCLIENTE " +
        "LIMIT @limit";

    internal const string SelectClientExistsSql =
        "SELECT COUNT(*) FROM cliente WHERE IDCLIENTE = @clientId AND STCLIENTE = 1";

    internal const string SelectCouponSql =
        "SELECT V.CDVALE, V.DTHRVALE, V.TPVALE, V.STVALE, V.VLVALE, V.CDBARRA, C.NMCLIENTE, " +
        "COALESCE(PF.NUCPF, PJ.NUCNPJ), E.NMRZSOCIAL, E.NMFANTASIA, E.NUCNPJ " +
        "FROM vale AS V " +
        "LEFT JOIN cliente AS C ON V.IDCLIENTE = C.IDCLIENTE " +
        "LEFT JOIN clientepf AS PF ON PF.IDCLIENTE = V.IDCLIENTE " +
        "LEFT JOIN clientepj AS PJ ON PJ.IDCLIENTE = V.IDCLIENTE " +
        "LEFT JOIN empresa AS E ON E.IDEMPRESA = V.IDEMPRESA " +
        "WHERE V.IDVALE = @voucherId AND V.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDVALE AS UNSIGNED)), 0) FROM vale";

    internal const string CodeInUseSql =
        "SELECT COUNT(*) FROM vale " +
        "WHERE IDEMPRESA = @companyId AND CDVALE = @code AND IDVALE <> @voucherId";

    internal const string BarcodeExistsSql =
        "SELECT COUNT(*) FROM vale WHERE CDBARRA = @barcode";

    internal const string InsertSql =
        "INSERT INTO vale (IDVALE, IDEMPRESA, IDCLIENTE, CDVALE, DTHRVALE, TPVALE, STVALE, " +
        "VLVALE, CDBARRA) " +
        "VALUES (@id, @companyId, @clientId, @code, NOW(), @type, @status, @value, @barcode)";

    internal const string SelectForUpdateSql =
        "SELECT CDVALE, IDCLIENTE, TPVALE, STVALE, VLVALE, CDBARRA " +
        "FROM vale WHERE IDVALE = @voucherId AND IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string UpdateSql =
        "UPDATE vale SET IDCLIENTE = @clientId, CDVALE = @code, VLVALE = @value " +
        "WHERE IDVALE = @voucherId AND IDEMPRESA = @companyId";

    internal const string CancelSql =
        "UPDATE vale SET STVALE = @status " +
        "WHERE IDVALE = @voucherId AND IDEMPRESA = @companyId";

    internal const string UnlinkReturnSql =
        "UPDATE devolucao SET IDVALE = NULL WHERE IDVALE = @voucherId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int MaximumCodeNumber = 999_999;

    private readonly string _connectionString;

    public MySqlVoucherRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<VoucherPage> GetPageAsync(
        long companyId,
        VoucherQuery query,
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

        var items = new List<VoucherListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new VoucherPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<VoucherDetail?> GetByIdAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return ReadDetail(reader);
    }

    public async Task<VoucherClientOption[]> SearchClientsAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(search);
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectClientsSql;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@limit", MySqlDbType.Int32).Value =
            VoucherRules.MaximumClientOptions;

        var options = new List<VoucherClientOption>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            options.Add(new VoucherClientOption(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty));
        }

        return [.. options];
    }

    public async Task<VoucherCoupon?> GetCouponAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectCouponSql;
        command.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new VoucherCoupon(
            voucherId.ToString(CultureInfo.InvariantCulture),
            ReadString(reader, 0) ?? string.Empty,
            ReadInt32(reader, 2),
            ReadInt32(reader, 3),
            reader.IsDBNull(4) ? 0 : reader.GetDouble(4),
            ReadString(reader, 5),
            reader.IsDBNull(1) ? null : reader.GetDateTime(1),
            ReadString(reader, 6),
            ReadString(reader, 7),
            ReadString(reader, 8) ?? ReadString(reader, 9),
            ReadString(reader, 10));
    }

    public async Task<VoucherWriteResult> CreateAsync(
        long companyId,
        VoucherWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (input.ClientId is > 0
            && !await ClientExistsAsync(
                connection,
                transaction,
                input.ClientId.Value,
                cancellationToken))
        {
            return new VoucherWriteResult(VoucherWriteOutcome.ClientNotFound);
        }

        string? code;
        if (input.Code is null)
        {
            code = await NextFreeCodeAsync(connection, transaction, companyId, cancellationToken);
            if (code is null)
            {
                return new VoucherWriteResult(VoucherWriteOutcome.Conflict);
            }
        }
        else
        {
            if (await CodeInUseAsync(
                    connection,
                    transaction,
                    companyId,
                    input.Code,
                    0,
                    cancellationToken))
            {
                return new VoucherWriteResult(VoucherWriteOutcome.CodeInUse);
            }

            code = input.Code;
        }

        var barcode = await NextBarcodeAsync(connection, transaction, cancellationToken);
        if (barcode is null)
        {
            return new VoucherWriteResult(VoucherWriteOutcome.Conflict);
        }

        var voucherId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = voucherId;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value =
                input.ClientId is > 0 ? input.ClientId.Value : DBNull.Value;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@type", MySqlDbType.Int32).Value =
                input.Type ?? VoucherRules.DefaultType;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value = VoucherStatus.Active;
            insertCommand.Parameters.Add("@value", MySqlDbType.Double).Value = input.Value;
            insertCommand.Parameters.Add("@barcode", MySqlDbType.VarChar).Value = barcode;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new VoucherWriteResult(
            VoucherWriteOutcome.Success,
            voucherId.ToString(CultureInfo.InvariantCulture),
            code,
            barcode);
    }

    public async Task<VoucherWriteResult> UpdateAsync(
        long companyId,
        long voucherId,
        VoucherWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        ExistingVoucher existing;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectForUpdateSql;
            existingCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new VoucherWriteResult(VoucherWriteOutcome.NotFound);
            }

            existing = new ExistingVoucher(
                ReadString(reader, 0) ?? string.Empty,
                reader.IsDBNull(1)
                    ? null
                    : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                ReadInt32(reader, 2),
                ReadInt32(reader, 3),
                ReadString(reader, 5));
        }

        if (existing.Status != VoucherStatus.Active)
        {
            return new VoucherWriteResult(VoucherWriteOutcome.NotActive);
        }

        if (existing.Type == VoucherType.Exchange)
        {
            return new VoucherWriteResult(VoucherWriteOutcome.ExchangeVoucher);
        }

        if (input.Type is int requestedType && requestedType != existing.Type)
        {
            return new VoucherWriteResult(VoucherWriteOutcome.TypeNotEditable);
        }

        if (input.ClientId is > 0
            && !await ClientExistsAsync(
                connection,
                transaction,
                input.ClientId.Value,
                cancellationToken))
        {
            return new VoucherWriteResult(VoucherWriteOutcome.ClientNotFound);
        }

        var code = input.Code ?? existing.Code;
        if (!string.Equals(code, existing.Code, StringComparison.Ordinal)
            && await CodeInUseAsync(
                connection,
                transaction,
                companyId,
                code,
                voucherId,
                cancellationToken))
        {
            return new VoucherWriteResult(VoucherWriteOutcome.CodeInUse);
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            updateCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
            updateCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            updateCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value =
                input.ClientId is > 0 ? input.ClientId.Value : DBNull.Value;
            updateCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            updateCommand.Parameters.Add("@value", MySqlDbType.Double).Value = input.Value;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new VoucherWriteResult(
            VoucherWriteOutcome.Success,
            voucherId.ToString(CultureInfo.InvariantCulture),
            code,
            existing.Barcode);
    }

    public async Task<VoucherWriteResult> CancelAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        ExistingVoucher existing;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectForUpdateSql;
            existingCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new VoucherWriteResult(VoucherWriteOutcome.NotFound);
            }

            existing = new ExistingVoucher(
                ReadString(reader, 0) ?? string.Empty,
                reader.IsDBNull(1)
                    ? null
                    : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
                ReadInt32(reader, 2),
                ReadInt32(reader, 3),
                ReadString(reader, 5));
        }

        if (existing.Status == VoucherStatus.Used)
        {
            return new VoucherWriteResult(VoucherWriteOutcome.AlreadyUsed, null, existing.Code);
        }

        await using (var cancelCommand = connection.CreateCommand())
        {
            cancelCommand.Transaction = transaction;
            cancelCommand.CommandText = CancelSql;
            cancelCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                VoucherStatus.Cancelled;
            cancelCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
            cancelCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await cancelCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (existing.Type == VoucherType.Exchange)
        {
            await using var unlinkCommand = connection.CreateCommand();
            unlinkCommand.Transaction = transaction;
            unlinkCommand.CommandText = UnlinkReturnSql;
            unlinkCommand.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = voucherId;
            await unlinkCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new VoucherWriteResult(
            VoucherWriteOutcome.Success,
            voucherId.ToString(CultureInfo.InvariantCulture),
            existing.Code,
            existing.Barcode);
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

    private static void AddFilterParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        VoucherQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@dateFrom", MySqlDbType.DateTime).Value =
            query.DateFrom is null ? DBNull.Value : query.DateFrom.Value;
        command.Parameters.Add("@dateTo", MySqlDbType.DateTime).Value =
            query.DateTo is null ? DBNull.Value : query.DateTo.Value.AddDays(1);
    }

    private static async Task<bool> ClientExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long clientId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectClientExistsSql;
        command.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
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
        long ignoreVoucherId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = CodeInUseSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        command.Parameters.Add("@voucherId", MySqlDbType.Int64).Value = ignoreVoucherId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<string?> NextFreeCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectNextCodeSql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        var current = result is null or DBNull
            ? 0L
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);

        for (var next = current + 1; next <= MaximumCodeNumber; next++)
        {
            var code = VoucherRules.FormatCode(next);
            if (!await CodeInUseAsync(
                    connection,
                    transaction,
                    companyId,
                    code,
                    0,
                    cancellationToken))
            {
                return code;
            }
        }

        return null;
    }

    private static async Task<string?> NextBarcodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var timestamp = DateTime.Now;
        for (var attempt = 0; attempt < VoucherRules.MaximumBarcodeAttempts; attempt++)
        {
            var candidate = VoucherRules.BuildBarcode(timestamp, Random.Shared.Next(1, 10_000));
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = BarcodeExistsSql;
            command.Parameters.Add("@barcode", MySqlDbType.VarChar).Value = candidate;
            var count = Convert.ToInt64(
                await command.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (count == 0)
            {
                return candidate;
            }
        }

        return null;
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

    private static VoucherListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            ReadNullableIdAsString(reader, 3),
            ReadString(reader, 4),
            ReadInt32(reader, 5),
            reader.IsDBNull(6) ? 0 : reader.GetDouble(6),
            ReadInt32(reader, 7),
            ReadString(reader, 8));

    private static VoucherDetail ReadDetail(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            ReadNullableIdAsString(reader, 3),
            ReadString(reader, 4),
            ReadInt32(reader, 5),
            reader.IsDBNull(6) ? 0 : reader.GetDouble(6),
            ReadInt32(reader, 7),
            ReadString(reader, 8));

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadNullableIdAsString(MySqlDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var value = Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
        return value > 0 ? value.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private sealed record ExistingVoucher(
        string Code,
        long? ClientId,
        int Type,
        int Status,
        string? Barcode);
}
