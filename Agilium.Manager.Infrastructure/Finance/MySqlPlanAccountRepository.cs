using System.Globalization;
using Agilium.Manager.Application.Finance;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Finance;

public sealed class MySqlPlanAccountRepository : IPlanAccountRepository
{
    internal const string SelectPageSql =
        "SELECT p.IDCONTA, p.IDCONTAPAI, p.CDCONTA, p.DSCONTA, p.TPCONTA, p.STCONTA, " +
        "COALESCE(s.VLSALDO, 0) AS VLSALDO, " +
        "EXISTS(SELECT 1 FROM planoconta c WHERE c.IDCONTAPAI = p.IDCONTA) AS HASCHILDREN " +
        "FROM planoconta AS p " +
        "LEFT JOIN planoconta_saldo AS s ON s.IDCONTA = p.IDCONTA " +
        "WHERE p.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR p.STCONTA = @status) " +
        "AND (@type IS NULL OR p.TPCONTA = @type) " +
        "AND (@parentId IS NULL OR p.IDCONTAPAI = @parentId) " +
        "AND (@pattern IS NULL OR p.CDCONTA LIKE @pattern OR p.DSCONTA LIKE @pattern) " +
        "ORDER BY p.CDCONTA, p.IDCONTA " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountPageSql =
        "SELECT COUNT(*) FROM planoconta AS p " +
        "WHERE p.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR p.STCONTA = @status) " +
        "AND (@type IS NULL OR p.TPCONTA = @type) " +
        "AND (@parentId IS NULL OR p.IDCONTAPAI = @parentId) " +
        "AND (@pattern IS NULL OR p.CDCONTA LIKE @pattern OR p.DSCONTA LIKE @pattern)";

    internal const string SelectTreeSql =
        "SELECT p.IDCONTA, p.IDCONTAPAI, p.CDCONTA, p.DSCONTA, p.TPCONTA, p.STCONTA, " +
        "COALESCE(s.VLSALDO, 0) AS VLSALDO, " +
        "EXISTS(SELECT 1 FROM planoconta c WHERE c.IDCONTAPAI = p.IDCONTA) AS HASCHILDREN " +
        "FROM planoconta AS p " +
        "LEFT JOIN planoconta_saldo AS s ON s.IDCONTA = p.IDCONTA " +
        "WHERE p.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR p.STCONTA = @status) " +
        "ORDER BY p.CDCONTA, p.IDCONTA";

    internal const string SelectByIdSql =
        "SELECT p.IDCONTA, p.IDCONTAPAI, p.CDCONTA, p.DSCONTA, p.TPCONTA, p.STCONTA, " +
        "COALESCE(s.VLSALDO, 0) AS VLSALDO, " +
        "EXISTS(SELECT 1 FROM planoconta c WHERE c.IDCONTAPAI = p.IDCONTA) AS HASCHILDREN " +
        "FROM planoconta AS p " +
        "LEFT JOIN planoconta_saldo AS s ON s.IDCONTA = p.IDCONTA " +
        "WHERE p.IDCONTA = @accountId AND p.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectCoreByIdSql =
        "SELECT p.IDCONTA, p.IDCONTAPAI, p.CDCONTA, p.DSCONTA, p.TPCONTA, p.STCONTA, " +
        "EXISTS(SELECT 1 FROM planoconta c WHERE c.IDCONTAPAI = p.IDCONTA) AS HASCHILDREN " +
        "FROM planoconta AS p WHERE p.IDCONTA = @accountId AND p.IDEMPRESA = @companyId LIMIT 1";

    internal const string CountChildrenSql =
        "SELECT COUNT(*) FROM planoconta WHERE IDCONTAPAI = @accountId";

    internal const string InUseSql =
        "SELECT (SELECT COUNT(*) FROM contas_pagar WHERE IDCONTA = @accountId) + " +
        "(SELECT COUNT(*) FROM contas_receber WHERE IDCONTA = @accountId) + " +
        "(SELECT COUNT(*) FROM planoconta_lanc WHERE IDCONTA = @accountId) + " +
        "(SELECT COUNT(*) FROM planoconta_saldo WHERE IDCONTA = @accountId)";

    internal const string CodeExistsSql =
        "SELECT COUNT(*) FROM planoconta " +
        "WHERE IDEMPRESA = @companyId AND CDCONTA = @code AND IDCONTA <> COALESCE(@ignoreId, 0)";

    internal const string SelectMaxChildCodeSql =
        "SELECT MAX(CDCONTA) FROM planoconta " +
        "WHERE IDEMPRESA = @companyId AND (CDCONTA = @parentCode OR CDCONTA LIKE @childPattern)";

    internal const string InsertSql =
        "INSERT INTO planoconta (IDCONTA, IDEMPRESA, IDCONTAPAI, CDCONTA, DSCONTA, TPCONTA, STCONTA) " +
        "VALUES (@id, @companyId, @parentId, @code, @name, @type, @status)";

    internal const string UpdateSql =
        "UPDATE planoconta SET DSCONTA = @name, TPCONTA = @type, STCONTA = @status " +
        "WHERE IDCONTA = @accountId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM planoconta WHERE IDCONTA = @accountId AND IDEMPRESA = @companyId";

    internal const string MovimentoTotalsSql =
        "SELECT COUNT(*), " +
        "COALESCE(SUM(CASE WHEN PCL.TPLANC = 1 THEN PCL.VLLANC ELSE 0 END), 0), " +
        "COALESCE(SUM(CASE WHEN PCL.TPLANC = 2 THEN PCL.VLLANC ELSE 0 END), 0) " +
        "FROM planoconta_lanc AS PCL " +
        "INNER JOIN planoconta AS PC ON PCL.IDCONTA = PC.IDCONTA " +
        "WHERE PC.IDEMPRESA = @companyId " +
        "AND (PC.CDCONTA = @code OR PC.CDCONTA LIKE @codePattern) " +
        "AND PCL.STLANC = 1 " +
        "AND (@from IS NULL OR PCL.DTREF >= @from) " +
        "AND (@to IS NULL OR PCL.DTREF <= @to)";

    internal const string SelectMovimentsSql =
        "SELECT PCL.IDLANC, PCL.IDCONTA, PC.CDCONTA, PC.DSCONTA, PCL.DTCAD, PCL.DTREF, " +
        "PCL.NUANOMESREF, PCL.DSLANC, PCL.VLLANC, PCL.TPLANC, PCL.STLANC " +
        "FROM planoconta_lanc AS PCL " +
        "INNER JOIN planoconta AS PC ON PCL.IDCONTA = PC.IDCONTA " +
        "WHERE PC.IDEMPRESA = @companyId " +
        "AND (PC.CDCONTA = @code OR PC.CDCONTA LIKE @codePattern) " +
        "AND PCL.STLANC = 1 " +
        "AND (@from IS NULL OR PCL.DTREF >= @from) " +
        "AND (@to IS NULL OR PCL.DTREF <= @to) " +
        "ORDER BY PCL.DTREF, PCL.IDLANC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string SelectSubtreeAccountsSql =
        "SELECT IDCONTA, CDCONTA FROM planoconta " +
        "WHERE IDEMPRESA = @companyId AND (CDCONTA = @code OR CDCONTA LIKE @codePattern)";

    internal const string SelectBalanceSql =
        "SELECT COALESCE(SUM(CASE WHEN PC.TPCONTA = PCL.TPLANC THEN PCL.VLLANC " +
        "ELSE (PCL.VLLANC * -1) END), 0) " +
        "FROM planoconta_lanc AS PCL " +
        "INNER JOIN planoconta AS PC ON PCL.IDCONTA = PC.IDCONTA " +
        "WHERE PC.IDEMPRESA = @companyId " +
        "AND (PC.CDCONTA = @code OR PC.CDCONTA LIKE @codePattern)";

    internal const string BalanceExistsSql =
        "SELECT COUNT(*) FROM planoconta_saldo WHERE IDCONTA = @accountId";

    internal const string UpdateBalanceSql =
        "UPDATE planoconta_saldo SET VLSALDO = @balance, NUANOMESREF = @yearMonth, DTHRATU = NOW() " +
        "WHERE IDCONTA = @accountId";

    internal const string InsertBalanceSql =
        "INSERT INTO planoconta_saldo (IDSALDO, IDCONTA, DTHRATU, NUANOMESREF, VLSALDO) " +
        "VALUES (@saldoId, @accountId, NOW(), @yearMonth, @balance)";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int ActiveStatus = 1;
    internal const int DebitType = 1;
    internal const int CreditType = 2;
    internal const int MaximumCodeLength = 20;

    private readonly string _connectionString;

    public MySqlPlanAccountRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<PlanAccountPage> GetPageAsync(
        long companyId,
        PlanAccountQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = MySqlFinancialCategoryRepository.BuildSearchPattern(query.Search);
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

        var items = new List<PlanAccountItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader, depth: 0));
        }

        return new PlanAccountPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<IReadOnlyList<PlanAccountItem>> GetTreeAsync(
        long companyId,
        int? status,
        bool selectableOnly,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectTreeSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            status is null ? DBNull.Value : status.Value;

        var rows = new List<TreeRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var item = ReadItem(reader, depth: 0);
            rows.Add(new TreeRow(item));
        }

        if (selectableOnly)
        {
            return rows
                .Where(row => row.Item.Selectable)
                .OrderBy(row => row.Item.Code, StringComparer.Ordinal)
                .Select(row => row.Item with { Depth = 0 })
                .ToArray();
        }

        return BuildTree(rows);
    }

    public async Task<PlanAccountItem?> GetByIdAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@accountId", MySqlDbType.Int64).Value = accountId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadItem(reader, depth: 0) : null;
    }

    public async Task<PlanAccountMovementsPage?> GetMovementsAsync(
        long companyId,
        long accountId,
        PlanAccountMovementsQuery query,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var account = await ReadCoreAsync(connection, null, companyId, accountId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        var codePattern = EscapeLike(account.Code) + ".%";
        await using (var totalsCommand = connection.CreateCommand())
        {
            totalsCommand.CommandText = MovimentoTotalsSql;
            AddMovementParameters(totalsCommand, companyId, account.Code, codePattern, query);
            await using var totalsReader = await totalsCommand.ExecuteReaderAsync(cancellationToken);
            if (!await totalsReader.ReadAsync(cancellationToken))
            {
                return new PlanAccountMovementsPage(
                    [],
                    query.Page,
                    query.PageSize,
                    0,
                    0,
                    0,
                    0);
            }

            var totalCount = Convert.ToInt64(totalsReader.GetValue(0), CultureInfo.InvariantCulture);
            var totalDebit = ReadMoney(totalsReader, 1);
            var totalCredit = ReadMoney(totalsReader, 2);
            var balance = account.Type == DebitType
                ? totalDebit - totalCredit
                : totalCredit - totalDebit;
            await totalsReader.CloseAsync();

            await using var pageCommand = connection.CreateCommand();
            pageCommand.CommandText = SelectMovimentsSql;
            AddMovementParameters(pageCommand, companyId, account.Code, codePattern, query);
            pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
            pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value =
                ((long)query.Page - 1) * query.PageSize;

            var items = new List<PlanAccountMovement>(query.PageSize);
            await using var pageReader = await pageCommand.ExecuteReaderAsync(cancellationToken);
            while (await pageReader.ReadAsync(cancellationToken))
            {
                items.Add(ReadMovement(pageReader));
            }

            return new PlanAccountMovementsPage(
                items,
                query.Page,
                query.PageSize,
                totalCount,
                totalDebit,
                totalCredit,
                balance);
        }
    }

    public async Task<PlanAccountWriteResult> CreateAsync(
        long companyId,
        PlanAccountWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long? parentId = null;
        string? parentCode = null;
        int type;
        string code;

        if (input.ParentId is not null)
        {
            if (!long.TryParse(
                    input.ParentId,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedParentId)
                || parsedParentId <= 0)
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.InvalidParent);
            }

            var parent = await ReadCoreAsync(
                connection,
                transaction,
                companyId,
                parsedParentId,
                cancellationToken);
            if (parent is null)
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.ParentNotFound);
            }

            if (parent.Status != ActiveStatus)
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.ParentNotActive);
            }

            if (input.Type is not null && input.Type != parent.Type)
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.InvalidType);
            }

            parentId = parent.Id;
            parentCode = parent.Code;
            type = parent.Type;
            code = !string.IsNullOrWhiteSpace(input.Code)
                ? NormalizeCode(input.Code)
                : await GenerateChildCodeAsync(
                    connection,
                    transaction,
                    companyId,
                    parent.Code,
                    cancellationToken);
        }
        else
        {
            if (!TryValidateRootCode(input.Code, out var normalizedCode))
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.InvalidCode);
            }

            if (input.Type is not (DebitType or CreditType))
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.InvalidType);
            }

            type = input.Type.Value;
            code = normalizedCode;
        }

        if (!IsValidCode(code))
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.InvalidCode);
        }

        if (parentCode is not null && !code.StartsWith(parentCode + ".", StringComparison.Ordinal))
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.InvalidCode);
        }

        await using (var existsCommand = connection.CreateCommand())
        {
            existsCommand.Transaction = transaction;
            existsCommand.CommandText = CodeExistsSql;
            existsCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            existsCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            existsCommand.Parameters.Add("@ignoreId", MySqlDbType.Int64).Value = DBNull.Value;
            var exists = Convert.ToInt64(
                await existsCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (exists > 0)
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.CodeInUse);
            }
        }

        var id = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            insertCommand.Parameters.Add("@parentId", MySqlDbType.Int64).Value =
                parentId is null ? DBNull.Value : parentId.Value;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            insertCommand.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            insertCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = type;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? ActiveStatus;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PlanAccountWriteResult(
            PlanAccountOutcome.Success,
            Number(id),
            code);
    }

    public async Task<PlanAccountWriteResult> UpdateAsync(
        long companyId,
        long accountId,
        PlanAccountWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadCoreAsync(
            connection,
            transaction,
            companyId,
            accountId,
            cancellationToken);
        if (current is null)
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.NotFound);
        }

        var type = input.Type ?? current.Type;
        if (type != current.Type)
        {
            if (current.ParentId is not null || current.HasChildren || input.Type is not (DebitType or CreditType))
            {
                return new PlanAccountWriteResult(PlanAccountOutcome.InvalidType);
            }
        }
        else if (type is not (DebitType or CreditType))
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.InvalidType);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            command.Parameters.Add("@accountId", MySqlDbType.Int64).Value = accountId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@type", MySqlDbType.Int32).Value = type;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status ?? current.Status;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PlanAccountWriteResult(
            PlanAccountOutcome.Success,
            Number(accountId),
            current.Code);
    }

    public async Task<PlanAccountWriteResult> DeleteAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var current = await ReadCoreAsync(
            connection,
            transaction,
            companyId,
            accountId,
            cancellationToken);
        if (current is null)
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.NotFound);
        }

        var children = await ScalarCountAsync(
            connection,
            transaction,
            CountChildrenSql,
            accountId,
            cancellationToken);
        if (children > 0)
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.HasChildren);
        }

        var inUse = await ScalarCountAsync(
            connection,
            transaction,
            InUseSql,
            accountId,
            cancellationToken);
        if (inUse > 0)
        {
            return new PlanAccountWriteResult(PlanAccountOutcome.InUse);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSql;
            command.Parameters.Add("@accountId", MySqlDbType.Int64).Value = accountId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PlanAccountWriteResult(PlanAccountOutcome.Success);
    }

    public async Task<PlanAccountRefreshResult> RefreshBalanceAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var account = await ReadCoreAsync(
            connection,
            transaction,
            companyId,
            accountId,
            cancellationToken);
        if (account is null)
        {
            return new PlanAccountRefreshResult(PlanAccountOutcome.NotFound);
        }

        var subtree = new List<(long Id, string Code)>();
        await using (var subtreeCommand = connection.CreateCommand())
        {
            subtreeCommand.Transaction = transaction;
            subtreeCommand.CommandText = SelectSubtreeAccountsSql;
            subtreeCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            subtreeCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = account.Code;
            subtreeCommand.Parameters.Add("@codePattern", MySqlDbType.VarChar).Value =
                EscapeLike(account.Code) + ".%";
            await using var reader = await subtreeCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                subtree.Add((
                    Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
                    reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
            }
        }

        var yearMonth = (DateTime.Now.Year * 100) + DateTime.Now.Month;
        foreach (var item in subtree)
        {
            decimal balance;
            await using (var balanceCommand = connection.CreateCommand())
            {
                balanceCommand.Transaction = transaction;
                balanceCommand.CommandText = SelectBalanceSql;
                balanceCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
                balanceCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = item.Code;
                balanceCommand.Parameters.Add("@codePattern", MySqlDbType.VarChar).Value =
                    EscapeLike(item.Code) + ".%";
                var scalar = await balanceCommand.ExecuteScalarAsync(cancellationToken);
                balance = scalar is null or DBNull
                    ? 0
                    : Convert.ToDecimal(scalar, CultureInfo.InvariantCulture);
            }

            var exists = await ScalarCountAsync(
                connection,
                transaction,
                BalanceExistsSql,
                item.Id,
                cancellationToken);
            await using var writeCommand = connection.CreateCommand();
            writeCommand.Transaction = transaction;
            if (exists > 0)
            {
                writeCommand.CommandText = UpdateBalanceSql;
                writeCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = item.Id;
                writeCommand.Parameters.Add("@balance", MySqlDbType.Double).Value = (double)balance;
                writeCommand.Parameters.Add("@yearMonth", MySqlDbType.Int32).Value = yearMonth;
            }
            else
            {
                var saldoId = await NextUuidAsync(connection, transaction, cancellationToken);
                writeCommand.CommandText = InsertBalanceSql;
                writeCommand.Parameters.Add("@saldoId", MySqlDbType.Int64).Value = saldoId;
                writeCommand.Parameters.Add("@accountId", MySqlDbType.Int64).Value = item.Id;
                writeCommand.Parameters.Add("@balance", MySqlDbType.Double).Value = (double)balance;
                writeCommand.Parameters.Add("@yearMonth", MySqlDbType.Int32).Value = yearMonth;
            }

            await writeCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PlanAccountRefreshResult(PlanAccountOutcome.Success, subtree.Count);
    }

    internal static string NextChildSuffix(string parentCode, string? maxChildCode)
    {
        if (string.IsNullOrWhiteSpace(maxChildCode))
        {
            return "01";
        }

        var suffix = maxChildCode.Trim();
        if (suffix.StartsWith(parentCode, StringComparison.OrdinalIgnoreCase))
        {
            suffix = suffix[parentCode.Length..];
        }

        suffix = suffix.TrimStart('.');
        var dotIndex = suffix.IndexOf('.', StringComparison.Ordinal);
        if (dotIndex >= 0)
        {
            suffix = suffix[..dotIndex];
        }

        suffix = suffix.Trim();
        if (suffix.Length == 0
            || !int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            return "01";
        }

        var next = (value + 1).ToString(CultureInfo.InvariantCulture);
        return next.Length < suffix.Length ? next.PadLeft(suffix.Length, '0') : next;
    }

    internal static string BuildChildCode(string parentCode, string? maxChildCode) =>
        parentCode + "." + NextChildSuffix(parentCode, maxChildCode);

    internal static bool IsValidCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > MaximumCodeLength)
        {
            return false;
        }

        foreach (var segment in code.Split('.'))
        {
            if (segment.Length == 0)
            {
                return false;
            }

            foreach (var character in segment)
            {
                if (character is < '0' or > '9')
                {
                    return false;
                }
            }
        }

        return true;
    }

    internal static string NormalizeCode(string code) => code.Trim();

    private static bool TryValidateRootCode(string? code, out string normalized)
    {
        normalized = NormalizeCode(code ?? string.Empty);
        return IsValidCode(normalized);
    }

    private async Task<string> GenerateChildCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        string parentCode,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectMaxChildCodeSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@parentCode", MySqlDbType.VarChar).Value = parentCode;
        command.Parameters.Add("@childPattern", MySqlDbType.VarChar).Value =
            EscapeLike(parentCode) + ".%";
        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        var maxCode = scalar is null or DBNull ? null : Convert.ToString(scalar, CultureInfo.InvariantCulture);
        return BuildChildCode(parentCode, maxCode);
    }

    private static async Task<CoreRow?> ReadCoreAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        long companyId,
        long accountId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCoreByIdSql;
        command.Parameters.Add("@accountId", MySqlDbType.Int64).Value = accountId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new CoreRow(
            Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture),
            reader.IsDBNull(1)
                ? null
                : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture),
            reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
            reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
            reader.IsDBNull(4)
                ? 0
                : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture),
            reader.IsDBNull(5)
                ? 0
                : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture),
            !reader.IsDBNull(6)
            && Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture) > 0);
    }

    private static async Task<long> ScalarCountAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        long accountId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add("@accountId", MySqlDbType.Int64).Value = accountId;
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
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

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        PlanAccountQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@type", MySqlDbType.Int32).Value =
            query.Type is null ? DBNull.Value : query.Type.Value;
        command.Parameters.Add("@parentId", MySqlDbType.Int64).Value =
            query.ParentId is null ? DBNull.Value : query.ParentId.Value;
    }

    private static void AddMovementParameters(
        MySqlCommand command,
        long companyId,
        string code,
        string codePattern,
        PlanAccountMovementsQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        command.Parameters.Add("@codePattern", MySqlDbType.VarChar).Value = codePattern;
        command.Parameters.Add("@from", MySqlDbType.Date).Value =
            query.From is null ? DBNull.Value : query.From.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@to", MySqlDbType.Date).Value =
            query.To is null ? DBNull.Value : query.To.Value.ToDateTime(TimeOnly.MinValue);
    }

    private static string EscapeLike(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private static PlanAccountItem ReadItem(MySqlDataReader reader, int depth)
    {
        var id = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
        var parentId = reader.IsDBNull(1)
            ? (long?)null
            : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture);
        var code = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
        var name = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
        var typeValue = reader.IsDBNull(4)
            ? 0
            : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture);
        var status = reader.IsDBNull(5)
            ? 0
            : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture);
        var balance = ReadMoney(reader, 6);
        var hasChildren = !reader.IsDBNull(7)
            && Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture) > 0;
        return new PlanAccountItem(
            Number(id),
            parentId is null ? null : Number(parentId.Value),
            code,
            name,
            MapType(typeValue),
            status,
            balance,
            hasChildren,
            depth,
            status == ActiveStatus && !hasChildren);
    }

    private static PlanAccountMovement ReadMovement(MySqlDataReader reader) =>
        new(
            Number(Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture)),
            Number(Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture)),
            reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
            reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
            reader.IsDBNull(4)
                ? null
                : reader.GetDateTime(4).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            reader.IsDBNull(5) ? null : DateOnly.FromDateTime(reader.GetDateTime(5)),
            reader.IsDBNull(6)
                ? null
                : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture),
            reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
            ReadMoney(reader, 8),
            MapType(reader.IsDBNull(9)
                ? 0
                : Convert.ToInt32(reader.GetValue(9), CultureInfo.InvariantCulture)),
            reader.IsDBNull(10)
                ? 0
                : Convert.ToInt32(reader.GetValue(10), CultureInfo.InvariantCulture));

    private static IReadOnlyList<PlanAccountItem> BuildTree(List<TreeRow> rows)
    {
        var byId = rows.ToDictionary(row => row.Item.Id, StringComparer.Ordinal);
        var children = rows
            .GroupBy(row => row.Item.ParentId is not null && byId.ContainsKey(row.Item.ParentId)
                ? row.Item.ParentId
                : null, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key ?? string.Empty,
                group => group
                    .OrderBy(row => row.Item.Code, StringComparer.Ordinal)
                    .ThenBy(row => row.Item.Id, StringComparer.Ordinal)
                    .ToList(),
                StringComparer.Ordinal);

        var ordered = new List<PlanAccountItem>(rows.Count);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        void Append(string? parentId, int depth)
        {
            var key = parentId ?? string.Empty;
            if (!children.TryGetValue(key, out var list))
            {
                return;
            }

            foreach (var row in list)
            {
                if (!visited.Add(row.Item.Id))
                {
                    continue;
                }

                ordered.Add(row.Item with { Depth = depth });
                Append(row.Item.Id, depth + 1);
            }
        }

        Append(null, 0);
        return ordered;
    }

    private static string MapType(int value) => value switch
    {
        DebitType => "debit",
        CreditType => "credit",
        _ => "unknown"
    };

    private static decimal ReadMoney(MySqlDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return 0;
        }

        return Convert.ToDecimal(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed record TreeRow(PlanAccountItem Item);

    private sealed record CoreRow(
        long Id,
        long? ParentId,
        string Code,
        string Name,
        int Type,
        int Status,
        bool HasChildren);
}
