using System.Globalization;
using Agilium.Manager.Application.Suppliers;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Suppliers;

public sealed class MySqlSupplierRepository : ISupplierRepository
{
    internal const string SelectPageSql =
        "SELECT f.IDFORN, f.CDFORN, f.NMRZSOCIAL, f.NMFANTASIA, f.TPPESSOA, f.NUCPFCNPJ, " +
        "f.TPFISCAL, f.STFORNEC, e.CIDADE, e.UF " +
        "FROM fornecedor AS f " +
        "LEFT JOIN endereco AS e ON e.IDENDERECO = f.IDENDERECO " +
        "WHERE (@pattern IS NULL OR f.NMRZSOCIAL LIKE @pattern OR f.NMFANTASIA LIKE @pattern " +
        "OR f.CDFORN LIKE @pattern OR e.ENDER LIKE @pattern OR e.BAIRRO LIKE @pattern " +
        "OR e.CIDADE LIKE @pattern) " +
        "AND (@status IS NULL OR f.STFORNEC = @status) " +
        "AND (@type IS NULL OR f.TPPESSOA = @type) " +
        "ORDER BY f.CDFORN, f.IDFORN " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM fornecedor AS f " +
        "LEFT JOIN endereco AS e ON e.IDENDERECO = f.IDENDERECO " +
        "WHERE (@pattern IS NULL OR f.NMRZSOCIAL LIKE @pattern OR f.NMFANTASIA LIKE @pattern " +
        "OR f.CDFORN LIKE @pattern OR e.ENDER LIKE @pattern OR e.BAIRRO LIKE @pattern " +
        "OR e.CIDADE LIKE @pattern) " +
        "AND (@status IS NULL OR f.STFORNEC = @status) " +
        "AND (@type IS NULL OR f.TPPESSOA = @type)";

    internal const string SelectByIdSql =
        "SELECT f.IDFORN, f.CDFORN, f.NMRZSOCIAL, f.NMFANTASIA, f.TPPESSOA, f.NUCPFCNPJ, " +
        "f.DSINSCR, f.TPFISCAL, f.STFORNEC, f.IDENDERECO " +
        "FROM fornecedor AS f WHERE f.IDFORN = @supplierId LIMIT 1";

    internal const string SelectAddressSql =
        "SELECT IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, IBGE, DSPTREF " +
        "FROM endereco WHERE IDENDERECO = @addressId LIMIT 1";

    internal const string SelectContactsSql =
        "SELECT ct.IDCONTATO, ct.TPCONTATO, ct.DESCR1, ct.DESCR2 FROM contato AS ct " +
        "INNER JOIN forn_contato AS fc ON fc.IDCONTATO = ct.IDCONTATO " +
        "WHERE fc.IDFORN = @supplierId ORDER BY ct.TPCONTATO, ct.IDCONTATO";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDFORN AS UNSIGNED)), 0) FROM fornecedor";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const string SelectSupplierForUpdateSql =
        "SELECT STFORNEC, TPFISCAL, TPPESSOA, IDENDERECO FROM fornecedor " +
        "WHERE IDFORN = @supplierId LIMIT 1 FOR UPDATE";

    internal const string InsertSupplierSql =
        "INSERT INTO fornecedor (IDFORN, IDENDERECO, CDFORN, NMRZSOCIAL, NMFANTASIA, TPPESSOA, " +
        "NUCPFCNPJ, DSINSCR, TPFISCAL, STFORNEC) " +
        "VALUES (@supplierId, @addressId, @code, @corporateName, @tradeName, @type, @document, " +
        "@stateRegistration, @taxType, @status)";

    internal const string UpdateSupplierSql =
        "UPDATE fornecedor SET NMRZSOCIAL = @corporateName, NMFANTASIA = @tradeName, " +
        "TPPESSOA = @type, NUCPFCNPJ = @document, DSINSCR = @stateRegistration, " +
        "TPFISCAL = @taxType, STFORNEC = @status, IDENDERECO = @addressId " +
        "WHERE IDFORN = @supplierId";

    internal const string InsertAddressSql =
        "INSERT INTO endereco (IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, " +
        "IBGE, DSPTREF, DTHRATU) " +
        "VALUES (@addressId, @street, @number, @complement, @district, @zipCode, @city, " +
        "@state, @country, @ibge, @reference, NOW())";

    internal const string UpdateAddressSql =
        "UPDATE endereco SET ENDER = @street, NUM = @number, COMPL = @complement, " +
        "BAIRRO = @district, CEP = @zipCode, CIDADE = @city, UF = @state, PAIS = @country, " +
        "IBGE = @ibge, DSPTREF = @reference, DTHRATU = NOW() WHERE IDENDERECO = @addressId";

    internal const string InsertContactSql =
        "INSERT INTO contato (IDCONTATO, TPCONTATO, DESCR1, DESCR2, DTHRATU) " +
        "VALUES (@contactId, @type, @description1, @description2, NOW())";

    internal const string InsertSupplierContactSql =
        "INSERT INTO forn_contato (IDCONTATO, IDFORN) VALUES (@contactId, @supplierId)";

    internal const string SelectContactIdsSql =
        "SELECT IDCONTATO FROM forn_contato WHERE IDFORN = @supplierId";

    internal const string DeleteSupplierContactsSql =
        "DELETE FROM forn_contato WHERE IDFORN = @supplierId";

    internal const string DeleteContactSql =
        "DELETE FROM contato WHERE IDCONTATO = @contactId " +
        "AND NOT EXISTS (SELECT 1 FROM empresa_contato WHERE IDCONTATO = @contactId) " +
        "AND NOT EXISTS (SELECT 1 FROM forn_contato WHERE IDCONTATO = @contactId)";

    internal const string DeleteSupplierSql =
        "DELETE FROM fornecedor WHERE IDFORN = @supplierId";

    internal const string DeleteAddressSql =
        "DELETE FROM endereco WHERE IDENDERECO = @addressId " +
        "AND NOT EXISTS (SELECT 1 FROM empresa WHERE IDENDERECO = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM cliente WHERE IDENDERECO = @addressId " +
        "OR IDENDERECOCOB = @addressId OR IDENDERECOFAT = @addressId " +
        "OR IDENDERECOENTREGA = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM funcionario WHERE IDENDERECO = @addressId) " +
        "AND NOT EXISTS (SELECT 1 FROM pedido WHERE IDENDERECO = @addressId)";

    internal const string SupplierInUseSql =
        "SELECT CASE WHEN " +
        "EXISTS (SELECT 1 FROM compra WHERE IDFORN = @supplierId) " +
        "OR EXISTS (SELECT 1 FROM contas_pagar WHERE IDFORNEC = @supplierId) " +
        "OR EXISTS (SELECT 1 FROM forn_prod WHERE IDFORN = @supplierId) " +
        "OR EXISTS (SELECT 1 FROM pedido_item WHERE IDFORN = @supplierId) " +
        "THEN 1 ELSE 0 END";

    internal const int DefaultStatus = 1;
    internal const int DefaultTaxType = 1;
    internal const string DefaultType = "J";

    private readonly string _connectionString;

    public MySqlSupplierRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<SupplierPage> GetPageAsync(
        SupplierQuery query,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = CountSql;
        AddFilterParameters(countCommand, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = SelectPageSql;
        AddFilterParameters(pageCommand, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<SupplierListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new SupplierListItem(
                reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                ReadNullableString(reader, 1) ?? string.Empty,
                ReadNullableString(reader, 2) ?? string.Empty,
                ReadNullableString(reader, 3),
                NormalizeType(ReadNullableString(reader, 4)),
                ReadNullableString(reader, 5),
                ReadNullableString(reader, 8),
                ReadNullableString(reader, 9),
                reader.IsDBNull(7)
                    ? DefaultStatus
                    : Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture),
                reader.IsDBNull(6)
                    ? DefaultTaxType
                    : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture)));
        }

        return new SupplierPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<SupplierDetail?> GetByIdAsync(
        long supplierId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        SupplierDetail detail;
        long? addressId;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectByIdSql;
            command.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            addressId = reader.IsDBNull(9) ? null : reader.GetInt64(9);
            detail = new SupplierDetail(
                reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                ReadNullableString(reader, 1) ?? string.Empty,
                ReadNullableString(reader, 2) ?? string.Empty,
                ReadNullableString(reader, 3),
                NormalizeType(ReadNullableString(reader, 4)),
                ReadNullableString(reader, 5),
                ReadNullableString(reader, 6),
                reader.IsDBNull(7)
                    ? DefaultTaxType
                    : Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture),
                reader.IsDBNull(8)
                    ? DefaultStatus
                    : Convert.ToInt32(reader.GetValue(8), CultureInfo.InvariantCulture),
                null,
                []);
        }

        var address = addressId is long id
            ? await ReadAddressAsync(connection, id, cancellationToken)
            : null;

        var contacts = new List<SupplierContact>();
        await using (var contactCommand = connection.CreateCommand())
        {
            contactCommand.CommandText = SelectContactsSql;
            contactCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await using var reader = await contactCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                contacts.Add(new SupplierContact(
                    reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
                    ReadNullableString(reader, 2),
                    ReadNullableString(reader, 3)));
            }
        }

        return detail with { Address = address, Contacts = [.. contacts] };
    }

    public async Task<SupplierWriteResult> CreateAsync(
        SupplierWriteInput input,
        CancellationToken cancellationToken)
    {
        if (input.Address is null)
        {
            throw new ArgumentException("Supplier address is required.", nameof(input));
        }

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var supplierId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = await NextCodeAsync(connection, transaction, cancellationToken);
        var addressId = await SaveAddressAsync(
            connection, transaction, null, input.Address, cancellationToken);

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSupplierSql;
            insertCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            insertCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            AddSupplierParameters(insertCommand, input, addressId);
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (input.Contacts is { Length: > 0 })
        {
            foreach (var contact in input.Contacts)
            {
                await InsertContactAsync(connection, transaction, supplierId, contact, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new SupplierWriteResult(
            SupplierWriteOutcome.Success,
            supplierId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<SupplierWriteResult> UpdateAsync(
        long supplierId,
        SupplierWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int existingStatus;
        int existingTaxType;
        long? addressId;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectSupplierForUpdateSql;
            existingCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new SupplierWriteResult(SupplierWriteOutcome.NotFound, null);
            }

            existingStatus = reader.IsDBNull(0)
                ? DefaultStatus
                : Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            existingTaxType = reader.IsDBNull(1)
                ? DefaultTaxType
                : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
            addressId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
        }

        addressId = await SaveAddressAsync(
            connection, transaction, addressId, input.Address, cancellationToken);

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSupplierSql;
            updateCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            AddSupplierParameters(
                updateCommand,
                input with
                {
                    Status = input.Status ?? existingStatus,
                    TaxType = input.TaxType ?? existingTaxType
                },
                addressId);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (input.Contacts is not null)
        {
            await ReplaceContactsAsync(
                connection, transaction, supplierId, input.Contacts, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new SupplierWriteResult(
            SupplierWriteOutcome.Success,
            supplierId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<SupplierWriteResult> DeleteAsync(
        long supplierId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long? addressId;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectSupplierForUpdateSql;
            existingCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new SupplierWriteResult(SupplierWriteOutcome.NotFound, null);
            }

            addressId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
        }

        await using (var inUseCommand = connection.CreateCommand())
        {
            inUseCommand.Transaction = transaction;
            inUseCommand.CommandText = SupplierInUseSql;
            inUseCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            var inUse = Convert.ToInt64(
                await inUseCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new SupplierWriteResult(SupplierWriteOutcome.InUse, null);
            }
        }

        await ReplaceContactsAsync(connection, transaction, supplierId, [], cancellationToken);

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteSupplierSql;
            deleteCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (addressId is long id)
        {
            await using var addressCommand = connection.CreateCommand();
            addressCommand.Transaction = transaction;
            addressCommand.CommandText = DeleteAddressSql;
            addressCommand.Parameters.Add("@addressId", MySqlDbType.Int64).Value = id;
            await addressCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new SupplierWriteResult(
            SupplierWriteOutcome.Success,
            supplierId.ToString(CultureInfo.InvariantCulture));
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

    internal static string FormatDocument(string? document, string type)
    {
        if (string.IsNullOrWhiteSpace(document))
        {
            return string.Empty;
        }

        var digits = new string(document.Where(char.IsDigit).ToArray());
        if (string.Equals(type, "J", StringComparison.Ordinal) && digits.Length == 14)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{digits[..2]}.{digits[2..5]}.{digits[5..8]}/{digits[8..12]}-{digits[12..]}");
        }

        if (string.Equals(type, "F", StringComparison.Ordinal) && digits.Length == 11)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}");
        }

        return document.Trim();
    }

    private static void AddFilterParameters(
        MySqlCommand command,
        string? pattern,
        SupplierQuery query)
    {
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@type", MySqlDbType.VarChar).Value =
            query.Type is null ? DBNull.Value : query.Type;
    }

    private static void AddSupplierParameters(
        MySqlCommand command,
        SupplierWriteInput input,
        long? addressId)
    {
        command.Parameters.Add("@corporateName", MySqlDbType.VarChar).Value =
            input.CorporateName;
        command.Parameters.Add("@tradeName", MySqlDbType.VarChar).Value =
            input.TradeName is null ? DBNull.Value : input.TradeName;
        command.Parameters.Add("@type", MySqlDbType.VarChar).Value = input.Type;
        command.Parameters.Add("@document", MySqlDbType.VarChar).Value =
            FormatDocument(input.Document, input.Type);
        command.Parameters.Add("@stateRegistration", MySqlDbType.VarChar).Value =
            input.StateRegistration is null ? DBNull.Value : input.StateRegistration;
        command.Parameters.Add("@taxType", MySqlDbType.Int32).Value =
            input.TaxType ?? DefaultTaxType;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            input.Status ?? DefaultStatus;
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value =
            addressId is null ? DBNull.Value : addressId.Value;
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

    private static async Task<string> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectNextCodeSql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        var current = result is null || result is DBNull
            ? 0L
            : Convert.ToInt64(result, CultureInfo.InvariantCulture);
        return (current + 1).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static async Task<long?> SaveAddressAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long? existingAddressId,
        SupplierAddressInput? input,
        CancellationToken cancellationToken)
    {
        if (input is null)
        {
            return existingAddressId;
        }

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
        SupplierAddressInput input)
    {
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
        command.Parameters.Add("@street", MySqlDbType.VarChar).Value = input.Street;
        command.Parameters.Add("@number", MySqlDbType.VarChar).Value =
            input.Number is null ? DBNull.Value : input.Number;
        command.Parameters.Add("@complement", MySqlDbType.VarChar).Value =
            input.Complement is null ? DBNull.Value : input.Complement;
        command.Parameters.Add("@district", MySqlDbType.VarChar).Value =
            input.District is null ? DBNull.Value : input.District;
        command.Parameters.Add("@zipCode", MySqlDbType.VarChar).Value =
            input.ZipCode is null ? DBNull.Value : input.ZipCode;
        command.Parameters.Add("@city", MySqlDbType.VarChar).Value =
            input.City is null ? DBNull.Value : input.City;
        command.Parameters.Add("@state", MySqlDbType.VarChar).Value =
            input.State is null ? DBNull.Value : input.State;
        command.Parameters.Add("@country", MySqlDbType.VarChar).Value =
            input.Country is null ? DBNull.Value : input.Country;
        command.Parameters.Add("@ibge", MySqlDbType.Int32).Value =
            input.Ibge is null ? DBNull.Value : input.Ibge.Value;
        command.Parameters.Add("@reference", MySqlDbType.VarChar).Value =
            input.Reference is null ? DBNull.Value : input.Reference;
    }

    private static async Task<SupplierAddress?> ReadAddressAsync(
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

        return new SupplierAddress(
            addressId.ToString(CultureInfo.InvariantCulture),
            ReadNullableString(reader, 1) ?? string.Empty,
            ReadNullableString(reader, 2),
            ReadNullableString(reader, 3),
            ReadNullableString(reader, 4),
            ReadNullableString(reader, 5),
            ReadNullableString(reader, 6),
            ReadNullableString(reader, 7),
            ReadNullableString(reader, 8),
            reader.IsDBNull(9)
                ? null
                : Convert.ToInt32(reader.GetValue(9), CultureInfo.InvariantCulture),
            ReadNullableString(reader, 10));
    }

    private static async Task InsertContactAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long supplierId,
        SupplierContactInput contact,
        CancellationToken cancellationToken)
    {
        var contactId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var contactCommand = connection.CreateCommand())
        {
            contactCommand.Transaction = transaction;
            contactCommand.CommandText = InsertContactSql;
            contactCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
            contactCommand.Parameters.Add("@type", MySqlDbType.Int32).Value = contact.Type;
            contactCommand.Parameters.Add("@description1", MySqlDbType.VarChar).Value =
                contact.Description1 is null ? DBNull.Value : contact.Description1;
            contactCommand.Parameters.Add("@description2", MySqlDbType.VarChar).Value =
                contact.Description2 is null ? DBNull.Value : contact.Description2;
            await contactCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var linkCommand = connection.CreateCommand();
        linkCommand.Transaction = transaction;
        linkCommand.CommandText = InsertSupplierContactSql;
        linkCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
        linkCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
        await linkCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ReplaceContactsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long supplierId,
        SupplierContactInput[] contacts,
        CancellationToken cancellationToken)
    {
        var existingIds = new List<long>();
        await using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = SelectContactIdsSql;
            selectCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await using var reader = await selectCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                existingIds.Add(reader.GetInt64(0));
            }
        }

        await using (var unlinkCommand = connection.CreateCommand())
        {
            unlinkCommand.Transaction = transaction;
            unlinkCommand.CommandText = DeleteSupplierContactsSql;
            unlinkCommand.Parameters.Add("@supplierId", MySqlDbType.Int64).Value = supplierId;
            await unlinkCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var contactId in existingIds)
        {
            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteContactSql;
            deleteCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var contact in contacts)
        {
            await InsertContactAsync(connection, transaction, supplierId, contact, cancellationToken);
        }
    }

    private static string NormalizeType(string? type) =>
        string.IsNullOrWhiteSpace(type) ? DefaultType : type.Trim().ToUpperInvariant();

    private static string? ReadNullableString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
