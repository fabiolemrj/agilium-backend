using System.Globalization;
using Agilium.Manager.Application.Currencies;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Currencies;

public sealed class MySqlCurrencyRepository : ICurrencyRepository
{
    private static readonly Dictionary<string, string> LegacyNamedColors = new(
        StringComparer.OrdinalIgnoreCase)
    {
        ["clBlack"] = "#000000",
        ["clMaroon"] = "#800000",
        ["clGreen"] = "#008000",
        ["clOlive"] = "#808000",
        ["clNavy"] = "#000080",
        ["clPurple"] = "#800080",
        ["clTeal"] = "#008080",
        ["clGray"] = "#808080",
        ["clSilver"] = "#c0c0c0",
        ["clRed"] = "#ff0000",
        ["clLime"] = "#00ff00",
        ["clYellow"] = "#ffff00",
        ["clBlue"] = "#0000ff",
        ["clFuchsia"] = "#ff00ff",
        ["clAqua"] = "#00ffff",
        ["clWhite"] = "#ffffff",
        ["clMoneyGreen"] = "#c0dcc0",
        ["clSkyBlue"] = "#a6caf0",
        ["clCream"] = "#fffbf0",
        ["clMedGray"] = "#a4a0a0",
        ["clBtnFace"] = "#f0f0f0",
        ["clWindow"] = "#ffffff",
        ["clBtnText"] = "#000000",
        ["clWindowText"] = "#000000",
        ["clHighlight"] = "#0078d7",
        ["clGrayText"] = "#6d6d6d"
    };

    internal const string DefaultButtonColor = "#f0f0f0";
    internal const string DefaultFontColor = "#000000";

    internal const string SelectPageSql =
        "SELECT M.IDMOEDA, M.CDMOEDA, M.DSMOEDA, M.STMOEDA, M.TPDOCFISCAL, M.TPMOEDA, " +
        "M.PCTAXA, M.STTROCO, M.TECLA_ATALHO, M.COR_BOTAO, M.COR_FONTE " +
        "FROM moeda AS M " +
        "WHERE M.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR M.STMOEDA = @status) " +
        "AND (@pattern IS NULL OR M.DSMOEDA LIKE @pattern OR M.CDMOEDA LIKE @pattern) " +
        "ORDER BY M.DSMOEDA " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountPageSql =
        "SELECT COUNT(*) FROM moeda AS M " +
        "WHERE M.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR M.STMOEDA = @status) " +
        "AND (@pattern IS NULL OR M.DSMOEDA LIKE @pattern OR M.CDMOEDA LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT M.IDMOEDA, M.CDMOEDA, M.DSMOEDA, M.STMOEDA, M.TPDOCFISCAL, M.TPMOEDA, " +
        "M.PCTAXA, M.STTROCO, M.TECLA_ATALHO, M.COR_BOTAO, M.COR_FONTE " +
        "FROM moeda AS M " +
        "WHERE M.IDMOEDA = @currencyId AND M.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectExistingCodeSql =
        "SELECT CDMOEDA FROM moeda WHERE IDMOEDA = @currencyId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string CodeInUseSql =
        "SELECT COUNT(*) FROM moeda " +
        "WHERE IDEMPRESA = @companyId AND CDMOEDA = @code AND IDMOEDA <> @excludeId";

    internal const string ShortcutInUseSql =
        "SELECT DSMOEDA FROM moeda " +
        "WHERE IDEMPRESA = @companyId AND TECLA_ATALHO = @shortcut AND IDMOEDA <> @excludeId " +
        "LIMIT 1";

    internal const string NextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDMOEDA AS UNSIGNED)), 0) FROM moeda WHERE IDEMPRESA = @companyId";

    internal const string InUseSql =
        "SELECT (SELECT COUNT(*) FROM caixa_moeda WHERE IDMOEDA = @currencyId) " +
        "+ (SELECT COUNT(*) FROM venda_moeda WHERE IDMOEDA = @currencyId) " +
        "+ (SELECT COUNT(*) FROM pedido_pagamento WHERE IDMOEDA = @currencyId) " +
        "+ (SELECT COUNT(*) FROM tmp_venda_moeda WHERE IDMOEDA = @currencyId) " +
        "+ (SELECT COUNT(*) FROM moeda_sitemercado WHERE IDMOEDA = @currencyId) " +
        "+ (SELECT COUNT(*) FROM pedido_pagamento_sitemercado WHERE IDMOEDA = @currencyId)";

    internal const string InsertSql =
        "INSERT INTO moeda (IDMOEDA, IDEMPRESA, CDMOEDA, DSMOEDA, STMOEDA, TPDOCFISCAL, TPMOEDA, " +
        "PCTAXA, STTROCO, COR_BOTAO, COR_FONTE, TECLA_ATALHO) " +
        "VALUES (@id, @companyId, @code, @name, @status, @documentType, @type, @rate, " +
        "@changeStatus, @buttonColor, @fontColor, @shortcut)";

    internal const string UpdateSql =
        "UPDATE moeda SET CDMOEDA = @code, DSMOEDA = @name, STMOEDA = @status, " +
        "TPDOCFISCAL = @documentType, TPMOEDA = @type, PCTAXA = @rate, STTROCO = @changeStatus, " +
        "COR_BOTAO = @buttonColor, COR_FONTE = @fontColor, TECLA_ATALHO = @shortcut " +
        "WHERE IDMOEDA = @currencyId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM moeda WHERE IDMOEDA = @currencyId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    private readonly string _connectionString;

    public MySqlCurrencyRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<CurrencyPage> GetPageAsync(
        long companyId,
        CurrencyQuery query,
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

        var items = new List<CurrencyItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader));
        }

        return new CurrencyPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<CurrencyItem?> GetByIdAsync(
        long companyId,
        long currencyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadItem(reader) : null;
    }

    public async Task<CurrencyWriteResult> CreateAsync(
        long companyId,
        CurrencyWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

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
                return new CurrencyWriteResult(CurrencyOutcome.CodeInUse);
            }

            code = input.Code;
        }

        if (input.ShortcutKey is not null)
        {
            var conflict = await FindShortcutOwnerAsync(
                connection,
                transaction,
                companyId,
                input.ShortcutKey,
                0,
                cancellationToken);
            if (conflict is not null)
            {
                return new CurrencyWriteResult(CurrencyOutcome.ShortcutInUse, ConflictName: conflict);
            }
        }

        var id = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSql;
            AddWriteParameters(command, companyId, input, code);
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CurrencyWriteResult(
            CurrencyOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<CurrencyWriteResult> UpdateAsync(
        long companyId,
        long currencyId,
        CurrencyWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var existingCode = await ReadExistingCodeAsync(
            connection,
            transaction,
            companyId,
            currencyId,
            cancellationToken);
        if (existingCode is null)
        {
            return new CurrencyWriteResult(CurrencyOutcome.NotFound);
        }

        var code = existingCode;
        if (input.Code is not null)
        {
            if (await CodeInUseAsync(
                    connection,
                    transaction,
                    companyId,
                    input.Code,
                    currencyId,
                    cancellationToken))
            {
                return new CurrencyWriteResult(CurrencyOutcome.CodeInUse);
            }

            code = input.Code;
        }

        if (input.ShortcutKey is not null)
        {
            var conflict = await FindShortcutOwnerAsync(
                connection,
                transaction,
                companyId,
                input.ShortcutKey,
                currencyId,
                cancellationToken);
            if (conflict is not null)
            {
                return new CurrencyWriteResult(CurrencyOutcome.ShortcutInUse, ConflictName: conflict);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            AddWriteParameters(command, companyId, input, code);
            command.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CurrencyWriteResult(
            CurrencyOutcome.Success,
            currencyId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<CurrencyWriteResult> DeleteAsync(
        long companyId,
        long currencyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (await ReadExistingCodeAsync(connection, transaction, companyId, currencyId, cancellationToken)
            is null)
        {
            return new CurrencyWriteResult(CurrencyOutcome.NotFound);
        }

        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = InUseSql;
            countCommand.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
            var inUse = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new CurrencyWriteResult(CurrencyOutcome.InUse);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSql;
            command.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CurrencyWriteResult(CurrencyOutcome.Success);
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

    internal static string? LegacyColorToHex(string? legacyColor)
    {
        if (string.IsNullOrWhiteSpace(legacyColor))
        {
            return null;
        }

        var value = legacyColor.Trim();
        if (value.StartsWith('$'))
        {
            var digits = value[1..];
            if (digits.Length != 8 || !digits.All(character => Uri.IsHexDigit(character)))
            {
                return null;
            }

            var blue = digits[2..4];
            var green = digits[4..6];
            var red = digits[6..8];
            return $"#{red}{green}{blue}".ToLowerInvariant();
        }

        return LegacyNamedColors.TryGetValue(value, out var hex) ? hex : null;
    }

    internal static string HexToLegacyColor(string hexColor)
    {
        var value = hexColor.Trim();
        var red = value[1..3];
        var green = value[3..5];
        var blue = value[5..7];
        return $"$00{blue}{green}{red}".ToUpperInvariant();
    }

    private static CurrencyItem ReadItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadInt(reader, 3),
            ReadInt(reader, 4),
            ReadInt(reader, 5),
            reader.IsDBNull(6)
                ? null
                : Convert.ToDouble(reader.GetValue(6), CultureInfo.InvariantCulture),
            ReadInt(reader, 7),
            ReadString(reader, 8) is { Length: > 0 } shortcut ? shortcut.Trim() : null,
            LegacyColorToHex(ReadString(reader, 9)) ?? DefaultButtonColor,
            LegacyColorToHex(ReadString(reader, 10)) ?? DefaultFontColor);

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        CurrencyQuery query)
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
        CurrencyWriteInput input,
        string code)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status;
        command.Parameters.Add("@documentType", MySqlDbType.Int32).Value = input.DocumentType;
        command.Parameters.Add("@type", MySqlDbType.Int32).Value = input.Type;
        command.Parameters.Add("@rate", MySqlDbType.Double).Value =
            input.Rate is null ? DBNull.Value : input.Rate.Value;
        command.Parameters.Add("@changeStatus", MySqlDbType.Int32).Value = input.ChangeStatus;
        command.Parameters.Add("@buttonColor", MySqlDbType.VarChar).Value =
            HexToLegacyColor(input.ButtonColor);
        command.Parameters.Add("@fontColor", MySqlDbType.VarChar).Value =
            HexToLegacyColor(input.FontColor);
        command.Parameters.Add("@shortcut", MySqlDbType.VarChar).Value =
            (object?)input.ShortcutKey ?? DBNull.Value;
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

    private static async Task<string?> FindShortcutOwnerAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        string shortcut,
        long excludeId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ShortcutInUseSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@shortcut", MySqlDbType.VarChar).Value = shortcut;
        command.Parameters.Add("@excludeId", MySqlDbType.Int64).Value = excludeId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull
            ? null
            : Convert.ToString(result, CultureInfo.InvariantCulture)?.Trim();
    }

    private static async Task<string?> ReadExistingCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long currencyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectExistingCodeSql;
        command.Parameters.Add("@currencyId", MySqlDbType.Int64).Value = currencyId;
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

    private static int ReadInt(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
