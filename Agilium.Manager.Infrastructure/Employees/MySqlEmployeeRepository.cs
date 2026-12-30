using System.Globalization;
using Agilium.Manager.Application.Employees;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Employees;

public sealed class MySqlEmployeeRepository : IEmployeeRepository
{
    internal const string SelectPageSql =
        "SELECT F.IDFUNC, F.CDFUNC, F.NMFUNC, F.STFUNC, F.NUTURNO, F.NUCPF, F.DSRFID, " +
        "U.usuario, P.descricao, EMP.NMFANTASIA " +
        "FROM funcionario AS F " +
        "LEFT JOIN ca_usuarios AS U ON U.id_usuario = F.IDUSUARIO " +
        "LEFT JOIN ca_perfis AS P ON P.id_perfil = U.id_perfil " +
        "LEFT JOIN empresa AS EMP ON EMP.IDEMPRESA = F.IDEMPRESA " +
        "WHERE F.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR F.STFUNC = @status) " +
        "AND (@pattern IS NULL OR F.NMFUNC LIKE @pattern OR F.CDFUNC LIKE @pattern " +
        "OR F.NUCPF LIKE @pattern OR F.DSRFID LIKE @pattern) " +
        "ORDER BY F.CDFUNC " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountPageSql =
        "SELECT COUNT(*) FROM funcionario AS F " +
        "WHERE F.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR F.STFUNC = @status) " +
        "AND (@pattern IS NULL OR F.NMFUNC LIKE @pattern OR F.CDFUNC LIKE @pattern " +
        "OR F.NUCPF LIKE @pattern OR F.DSRFID LIKE @pattern)";

    internal const string SelectByIdSql =
        "SELECT F.IDFUNC, F.CDFUNC, F.NMFUNC, F.STFUNC, F.NUTURNO, F.STNOTURNO, F.TPFUNCAO, " +
        "F.NUCPF, F.NURG, F.DTADM, F.DTDEM, F.DSRFID, F.IDUSUARIO, U.usuario, P.descricao, " +
        "F.IDENDERECO " +
        "FROM funcionario AS F " +
        "LEFT JOIN ca_usuarios AS U ON U.id_usuario = F.IDUSUARIO " +
        "LEFT JOIN ca_perfis AS P ON P.id_perfil = U.id_perfil " +
        "WHERE F.IDFUNC = @employeeId AND F.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectExistingSql =
        "SELECT CDFUNC, IDENDERECO FROM funcionario " +
        "WHERE IDFUNC = @employeeId AND IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectAvailableUsersSql =
        "SELECT U.id_usuario, U.usuario, U.nome FROM ca_usuarios AS U " +
        "WHERE NOT EXISTS (" +
        "SELECT 1 FROM funcionario AS F " +
        "WHERE F.IDEMPRESA = @companyId AND F.IDUSUARIO = U.id_usuario " +
        "AND F.IDFUNC <> @excludeId) " +
        "ORDER BY U.usuario";

    internal const string SelectAddressSql =
        "SELECT IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, IBGE, DSPTREF " +
        "FROM endereco WHERE IDENDERECO = @addressId LIMIT 1";

    internal const string ExistsSql =
        "SELECT COUNT(*) FROM funcionario WHERE IDFUNC = @employeeId AND IDEMPRESA = @companyId";

    internal const string CodeInUseSql =
        "SELECT COUNT(*) FROM funcionario " +
        "WHERE IDEMPRESA = @companyId AND CDFUNC = @code AND IDFUNC <> @excludeId";

    internal const string UserExistsSql =
        "SELECT COUNT(*) FROM ca_usuarios WHERE id_usuario = @userId";

    internal const string UserInUseSql =
        "SELECT COUNT(*) FROM funcionario " +
        "WHERE IDEMPRESA = @companyId AND IDUSUARIO = @userId AND IDFUNC <> @excludeId";

    internal const string NextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDFUNC AS UNSIGNED)), 0) FROM funcionario " +
        "WHERE IDEMPRESA = @companyId";

    internal const string InUseSql =
        "SELECT (SELECT COUNT(*) FROM caixa WHERE IDFUNC = @employeeId) " +
        "+ (SELECT COUNT(*) FROM pedido WHERE IDFUNC = @employeeId)";

    internal const string InsertSql =
        "INSERT INTO funcionario (IDFUNC, IDUSUARIO, IDENDERECO, IDEMPRESA, CDFUNC, NMFUNC, " +
        "NUTURNO, STFUNC, NUCPF, NURG, DTADM, DTDEM, DSRFID, STNOTURNO, TPFUNCAO) " +
        "VALUES (@id, @userId, @addressId, @companyId, @code, @name, @shift, @status, @cpf, @rg, " +
        "@hiredAt, @dismissedAt, @rfid, @nightShift, @role)";

    internal const string UpdateSql =
        "UPDATE funcionario SET IDUSUARIO = @userId, IDENDERECO = @addressId, CDFUNC = @code, " +
        "NMFUNC = @name, NUTURNO = @shift, STFUNC = @status, NUCPF = @cpf, NURG = @rg, " +
        "DTADM = @hiredAt, DTDEM = @dismissedAt, DSRFID = @rfid, STNOTURNO = @nightShift, " +
        "TPFUNCAO = @role " +
        "WHERE IDFUNC = @employeeId AND IDEMPRESA = @companyId";

    internal const string DeleteSql =
        "DELETE FROM funcionario WHERE IDFUNC = @employeeId AND IDEMPRESA = @companyId";

    internal const string InsertAddressSql =
        "INSERT INTO endereco (IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, " +
        "IBGE, DSPTREF, DTHRATU) " +
        "VALUES (@addressId, @street, @number, @complement, @district, @zipCode, @city, " +
        "@state, @country, @ibge, @reference, NOW())";

    internal const string UpdateAddressSql =
        "UPDATE endereco SET ENDER = @street, NUM = @number, COMPL = @complement, " +
        "BAIRRO = @district, CEP = @zipCode, CIDADE = @city, UF = @state, PAIS = @country, " +
        "IBGE = @ibge, DSPTREF = @reference, DTHRATU = NOW() WHERE IDENDERECO = @addressId";

    internal const string DeleteAddressSql =
        "DELETE FROM endereco WHERE IDENDERECO = @addressId " +
        "AND NOT EXISTS (SELECT 1 FROM empresa WHERE IDENDERECO = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM cliente WHERE IDENDERECO = @addressId " +
        "OR IDENDERECOCOB = @addressId OR IDENDERECOFAT = @addressId " +
        "OR IDENDERECOENTREGA = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM fornecedor WHERE IDENDERECO = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM funcionario WHERE IDENDERECO = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM pedido WHERE IDENDERECO = @addressId)";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    private readonly string _connectionString;

    public MySqlEmployeeRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<EmployeePage> GetPageAsync(
        long companyId,
        EmployeeQuery query,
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

        var items = new List<EmployeeListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new EmployeePage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<EmployeeDetail?> GetByIdAsync(
        long companyId,
        long employeeId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        long? addressId;
        EmployeeDetail detail;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectByIdSql;
            command.Parameters.Add("@employeeId", MySqlDbType.Int64).Value = employeeId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            addressId = ReadNullableInt64(reader, 15);
            detail = new EmployeeDetail(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadInt(reader, 3),
                ReadInt(reader, 4),
                ReadInt(reader, 5),
                ReadInt(reader, 6),
                ReadString(reader, 7),
                ReadString(reader, 8),
                ReadDate(reader, 9),
                ReadDate(reader, 10),
                ReadString(reader, 11),
                ReadNullableInt64AsString(reader, 12),
                ReadString(reader, 13),
                ReadString(reader, 14),
                null);
        }

        var address = addressId is null
            ? null
            : await ReadAddressAsync(connection, addressId.Value, cancellationToken);
        return detail with { Address = address };
    }

    public async Task<EmployeeLookups> GetLookupsAsync(
        long companyId,
        long? employeeId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAvailableUsersSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@excludeId", MySqlDbType.Int64).Value = employeeId ?? 0;

        var users = new List<EmployeeUserReference>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            users.Add(new EmployeeUserReference(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty));
        }

        return new EmployeeLookups([.. users]);
    }

    public async Task<EmployeeWriteResult> CreateAsync(
        long companyId,
        EmployeeWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var code = input.Code;
        if (code is null)
        {
            code = FormatCode(
                await NextCodeAsync(connection, transaction, companyId, cancellationToken) + 1);
        }
        else if (await CodeInUseAsync(connection, transaction, companyId, code, 0, cancellationToken))
        {
            return new EmployeeWriteResult(EmployeeOutcome.CodeInUse);
        }

        if (input.UserId is long userId)
        {
            var userCheck = await ValidateUserAsync(
                connection,
                transaction,
                companyId,
                userId,
                0,
                cancellationToken);
            if (userCheck is not null)
            {
                return new EmployeeWriteResult(userCheck.Value);
            }
        }

        var id = await NextUuidAsync(connection, transaction, cancellationToken);
        long? addressId = null;
        if (input.Address is not null)
        {
            addressId = await SaveAddressAsync(
                connection,
                transaction,
                null,
                input.Address,
                cancellationToken);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            AddWriteParameters(command, input, addressId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new EmployeeWriteResult(
            EmployeeOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<EmployeeWriteResult> UpdateAsync(
        long companyId,
        long employeeId,
        EmployeeWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var existing = await ReadExistingAsync(
            connection,
            transaction,
            companyId,
            employeeId,
            cancellationToken);
        if (existing is null)
        {
            return new EmployeeWriteResult(EmployeeOutcome.NotFound);
        }

        var code = existing.Value.Code;
        if (input.Code is not null)
        {
            if (await CodeInUseAsync(
                    connection,
                    transaction,
                    companyId,
                    input.Code,
                    employeeId,
                    cancellationToken))
            {
                return new EmployeeWriteResult(EmployeeOutcome.CodeInUse);
            }

            code = input.Code;
        }

        if (input.UserId is long userId)
        {
            var userCheck = await ValidateUserAsync(
                connection,
                transaction,
                companyId,
                userId,
                employeeId,
                cancellationToken);
            if (userCheck is not null)
            {
                return new EmployeeWriteResult(userCheck.Value);
            }
        }

        var addressId = existing.Value.AddressId;
        if (input.Address is not null)
        {
            addressId = await SaveAddressAsync(
                connection,
                transaction,
                addressId,
                input.Address,
                cancellationToken);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSql;
            command.Parameters.Add("@employeeId", MySqlDbType.Int64).Value = employeeId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            AddWriteParameters(command, input, addressId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new EmployeeWriteResult(
            EmployeeOutcome.Success,
            employeeId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<EmployeeWriteResult> DeleteAsync(
        long companyId,
        long employeeId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var existing = await ReadExistingAsync(
            connection,
            transaction,
            companyId,
            employeeId,
            cancellationToken);
        if (existing is null)
        {
            return new EmployeeWriteResult(EmployeeOutcome.NotFound);
        }

        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = InUseSql;
            countCommand.Parameters.Add("@employeeId", MySqlDbType.Int64).Value = employeeId;
            var inUse = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new EmployeeWriteResult(EmployeeOutcome.InUse);
            }
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSql;
            command.Parameters.Add("@employeeId", MySqlDbType.Int64).Value = employeeId;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        if (existing.Value.AddressId is long addressId)
        {
            await using var addressCommand = connection.CreateCommand();
            addressCommand.Transaction = transaction;
            addressCommand.CommandText = DeleteAddressSql;
            addressCommand.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
            await addressCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new EmployeeWriteResult(EmployeeOutcome.Success);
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

    private static async Task<EmployeeOutcome?> ValidateUserAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long userId,
        long excludeId,
        CancellationToken cancellationToken)
    {
        await using (var existsCommand = connection.CreateCommand())
        {
            existsCommand.Transaction = transaction;
            existsCommand.CommandText = UserExistsSql;
            existsCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            var exists = Convert.ToInt64(
                await existsCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture) > 0;
            if (!exists)
            {
                return EmployeeOutcome.InvalidUser;
            }
        }

        await using var inUseCommand = connection.CreateCommand();
        inUseCommand.Transaction = transaction;
        inUseCommand.CommandText = UserInUseSql;
        inUseCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        inUseCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
        inUseCommand.Parameters.Add("@excludeId", MySqlDbType.Int64).Value = excludeId;
        var inUse = Convert.ToInt64(
            await inUseCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture) > 0;
        return inUse ? EmployeeOutcome.UserInUse : null;
    }

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        EmployeeQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static void AddWriteParameters(
        MySqlCommand command,
        EmployeeWriteInput input,
        long? addressId)
    {
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value =
            input.UserId is null ? DBNull.Value : input.UserId.Value;
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value =
            addressId is null ? DBNull.Value : addressId.Value;
        command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
        command.Parameters.Add("@shift", MySqlDbType.Int32).Value = input.Shift;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value = input.Status;
        command.Parameters.Add("@cpf", MySqlDbType.VarChar).Value =
            (object?)input.Cpf ?? DBNull.Value;
        command.Parameters.Add("@rg", MySqlDbType.VarChar).Value =
            (object?)input.Rg ?? DBNull.Value;
        command.Parameters.Add("@hiredAt", MySqlDbType.Date).Value =
            input.HiredAt is null
                ? DBNull.Value
                : input.HiredAt.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@dismissedAt", MySqlDbType.Date).Value =
            input.DismissedAt is null
                ? DBNull.Value
                : input.DismissedAt.Value.ToDateTime(TimeOnly.MinValue);
        command.Parameters.Add("@rfid", MySqlDbType.VarChar).Value =
            (object?)input.RfidCode ?? DBNull.Value;
        command.Parameters.Add("@nightShift", MySqlDbType.Int32).Value = input.NightShift;
        command.Parameters.Add("@role", MySqlDbType.Int32).Value = input.Role;
    }

    private static async Task<(string Code, long? AddressId)?> ReadExistingAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long employeeId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectExistingSql;
        command.Parameters.Add("@employeeId", MySqlDbType.Int64).Value = employeeId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return (
            ReadString(reader, 0) ?? string.Empty,
            ReadNullableInt64(reader, 1));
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

    private static async Task<long?> SaveAddressAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long? existingAddressId,
        EmployeeAddressInput input,
        CancellationToken cancellationToken)
    {
        var addressId = existingAddressId
            ?? await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateAddressSql;
            AddAddressParameters(updateCommand, addressId, input);
            var affected = await updateCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected > 0)
            {
                return addressId;
            }
        }

        await using var insertCommand = connection.CreateCommand();
        insertCommand.Transaction = transaction;
        insertCommand.CommandText = InsertAddressSql;
        AddAddressParameters(insertCommand, addressId, input);
        await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        return addressId;
    }

    private static void AddAddressParameters(
        MySqlCommand command,
        long addressId,
        EmployeeAddressInput input)
    {
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
        command.Parameters.Add("@street", MySqlDbType.VarChar).Value = input.Street;
        command.Parameters.Add("@number", MySqlDbType.VarChar).Value =
            (object?)input.Number ?? DBNull.Value;
        command.Parameters.Add("@complement", MySqlDbType.VarChar).Value =
            (object?)input.Complement ?? DBNull.Value;
        command.Parameters.Add("@district", MySqlDbType.VarChar).Value =
            (object?)input.District ?? DBNull.Value;
        command.Parameters.Add("@zipCode", MySqlDbType.VarChar).Value =
            (object?)input.ZipCode ?? DBNull.Value;
        command.Parameters.Add("@city", MySqlDbType.VarChar).Value =
            (object?)input.City ?? DBNull.Value;
        command.Parameters.Add("@state", MySqlDbType.VarChar).Value =
            (object?)input.State ?? DBNull.Value;
        command.Parameters.Add("@country", MySqlDbType.VarChar).Value =
            (object?)input.Country ?? DBNull.Value;
        command.Parameters.Add("@ibge", MySqlDbType.Int32).Value =
            input.Ibge is null ? DBNull.Value : input.Ibge.Value;
        command.Parameters.Add("@reference", MySqlDbType.VarChar).Value =
            (object?)input.Reference ?? DBNull.Value;
    }

    private static async Task<EmployeeAddress?> ReadAddressAsync(
        MySqlConnection connection,
        long addressId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAddressSql;
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new EmployeeAddress(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2),
            ReadString(reader, 3),
            ReadString(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            ReadString(reader, 7),
            ReadString(reader, 8),
            reader.IsDBNull(9) ? null : Convert.ToInt32(reader.GetValue(9), CultureInfo.InvariantCulture),
            ReadString(reader, 10));
    }

    private static EmployeeListItem ReadListItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadInt(reader, 3),
            ReadInt(reader, 4),
            ReadString(reader, 5),
            ReadString(reader, 6),
            ReadString(reader, 7),
            ReadString(reader, 8),
            ReadString(reader, 9));

    private static int ReadInt(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static DateOnly? ReadDate(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : DateOnly.FromDateTime(reader.GetDateTime(ordinal));

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static long? ReadNullableInt64(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? null
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static string? ReadNullableInt64AsString(MySqlDataReader reader, int ordinal) =>
        ReadNullableInt64(reader, ordinal)?.ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
