using System.Globalization;
using Agilium.Manager.Application.Clients;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Clients;

public sealed class MySqlClientRepository : IClientRepository
{
    internal const string SelectPageSql =
        "SELECT c.IDCLIENTE, c.CDCLIENTE, c.NMCLIENTE, c.TPCLIENTE, c.STCLIENTE, " +
        "c.STPUBEMAIL, c.STPUBSMS, c.DTCAD, COALESCE(pf.NUCPF, pj.NUCNPJ), e.CIDADE, e.UF " +
        "FROM cliente AS c " +
        "LEFT JOIN clientepf AS pf ON pf.IDCLIENTE = c.IDCLIENTE " +
        "LEFT JOIN clientepj AS pj ON pj.IDCLIENTE = c.IDCLIENTE " +
        "LEFT JOIN endereco AS e ON e.IDENDERECO = c.IDENDERECO " +
        "WHERE (@pattern IS NULL OR c.NMCLIENTE LIKE @pattern OR c.CDCLIENTE LIKE @pattern " +
        "OR e.ENDER LIKE @pattern OR e.BAIRRO LIKE @pattern OR e.CIDADE LIKE @pattern) " +
        "AND (@status IS NULL OR c.STCLIENTE = @status) " +
        "AND (@type IS NULL OR c.TPCLIENTE = @type) " +
        "ORDER BY c.NMCLIENTE, c.IDCLIENTE " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM cliente AS c " +
        "LEFT JOIN endereco AS e ON e.IDENDERECO = c.IDENDERECO " +
        "WHERE (@pattern IS NULL OR c.NMCLIENTE LIKE @pattern OR c.CDCLIENTE LIKE @pattern " +
        "OR e.ENDER LIKE @pattern OR e.BAIRRO LIKE @pattern OR e.CIDADE LIKE @pattern) " +
        "AND (@status IS NULL OR c.STCLIENTE = @status) " +
        "AND (@type IS NULL OR c.TPCLIENTE = @type)";

    internal const string SelectByIdSql =
        "SELECT c.IDCLIENTE, c.CDCLIENTE, c.NMCLIENTE, c.TPCLIENTE, c.STCLIENTE, " +
        "c.STPUBEMAIL, c.STPUBSMS, c.DTCAD, c.IDENDERECO, c.IDENDERECOCOB, " +
        "c.IDENDERECOFAT, c.IDENDERECOENTREGA, pf.NUCPF, pf.NURG, pf.DTNASC, " +
        "pj.NMRZSOCIAL, pj.NUCNPJ, pj.DSINSCREST " +
        "FROM cliente AS c " +
        "LEFT JOIN clientepf AS pf ON pf.IDCLIENTE = c.IDCLIENTE " +
        "LEFT JOIN clientepj AS pj ON pj.IDCLIENTE = c.IDCLIENTE " +
        "WHERE c.IDCLIENTE = @clientId LIMIT 1";

    internal const string SelectAddressSql =
        "SELECT IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, IBGE, DSPTREF " +
        "FROM endereco WHERE IDENDERECO = @addressId LIMIT 1";

    internal const string SelectContactsSql =
        "SELECT ct.IDCONTATO, ct.TPCONTATO, ct.DESCR1, ct.DESCR2 " +
        "FROM contato AS ct " +
        "INNER JOIN cli_contato AS cc ON cc.IDCONTATO = ct.IDCONTATO " +
        "WHERE cc.IDCLIENTE = @clientId ORDER BY ct.TPCONTATO, ct.IDCONTATO";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDCLIENTE AS UNSIGNED)), 0) FROM cliente";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const string SelectClientForUpdateSql =
        "SELECT TPCLIENTE, STCLIENTE, STPUBEMAIL, STPUBSMS, IDENDERECO, IDENDERECOCOB, " +
        "IDENDERECOFAT, IDENDERECOENTREGA FROM cliente " +
        "WHERE IDCLIENTE = @clientId LIMIT 1 FOR UPDATE";

    internal const string InsertClientSql =
        "INSERT INTO cliente (IDCLIENTE, CDCLIENTE, NMCLIENTE, TPCLIENTE, DTCAD, " +
        "IDENDERECO, IDENDERECOCOB, IDENDERECOFAT, IDENDERECOENTREGA, STCLIENTE, " +
        "STPUBEMAIL, STPUBSMS) " +
        "VALUES (@clientId, @code, @name, @type, NOW(), @addressId, @billingAddressId, " +
        "@invoiceAddressId, @deliveryAddressId, @status, @publicEmail, @publicSms)";

    internal const string UpdateClientSql =
        "UPDATE cliente SET NMCLIENTE = @name, STCLIENTE = @status, STPUBEMAIL = @publicEmail, " +
        "STPUBSMS = @publicSms, IDENDERECO = @addressId, IDENDERECOCOB = @billingAddressId, " +
        "IDENDERECOFAT = @invoiceAddressId, IDENDERECOENTREGA = @deliveryAddressId " +
        "WHERE IDCLIENTE = @clientId";

    internal const string UpsertIndividualSql =
        "INSERT INTO clientepf (IDCLIENTE, NUCPF, NURG, DTNASC) " +
        "VALUES (@clientId, @cpf, @rg, @birthDate) " +
        "ON DUPLICATE KEY UPDATE NUCPF = @cpf, NURG = @rg, DTNASC = @birthDate";

    internal const string UpsertCompanySql =
        "INSERT INTO clientepj (IDCLIENTE, NMRZSOCIAL, NUCNPJ, DSINSCREST) " +
        "VALUES (@clientId, @corporateName, @cnpj, @stateRegistration) " +
        "ON DUPLICATE KEY UPDATE NMRZSOCIAL = @corporateName, NUCNPJ = @cnpj, " +
        "DSINSCREST = @stateRegistration";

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

    internal const string InsertClientContactSql =
        "INSERT INTO cli_contato (IDCLIENTE, IDCONTATO) VALUES (@clientId, @contactId)";

    internal const string SelectContactIdsSql =
        "SELECT IDCONTATO FROM cli_contato WHERE IDCLIENTE = @clientId";

    internal const string DeleteClientContactsSql =
        "DELETE FROM cli_contato WHERE IDCLIENTE = @clientId";

    internal const string DeleteContactSql =
        "DELETE FROM contato WHERE IDCONTATO = @contactId " +
        "AND NOT EXISTS (SELECT 1 FROM empresa_contato WHERE IDCONTATO = @contactId) " +
        "AND NOT EXISTS (SELECT 1 FROM forn_contato WHERE IDCONTATO = @contactId)";

    internal const string DeleteIndividualSql =
        "DELETE FROM clientepf WHERE IDCLIENTE = @clientId";

    internal const string DeleteCompanySql =
        "DELETE FROM clientepj WHERE IDCLIENTE = @clientId";

    internal const string DeleteClientSql =
        "DELETE FROM cliente WHERE IDCLIENTE = @clientId";

    internal const string ClientInUseSql =
        "SELECT CASE WHEN " +
        "EXISTS (SELECT 1 FROM venda WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM tmp_venda WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM pedido WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM pedido_sitemercado WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM devolucao WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM contas_receber WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM vale WHERE IDCLIENTE = @clientId) " +
        "OR EXISTS (SELECT 1 FROM cli_preco WHERE IDCLIENTE = @clientId) " +
        "THEN 1 ELSE 0 END";

    internal const int DefaultStatus = 1;
    internal const int DefaultPublicity = 0;
    internal const string DefaultType = "F";

    private readonly string _connectionString;

    public MySqlClientRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<ClientPage> GetPageAsync(ClientQuery query, CancellationToken cancellationToken)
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

        var items = new List<ClientListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadListItem(reader));
        }

        return new ClientPage([.. items], query.Page, query.PageSize, totalCount);
    }

    public async Task<ClientDetail?> GetByIdAsync(long clientId, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        ClientDetail detail;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectByIdSql;
            command.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            detail = ReadDetail(reader);
        }

        var addressIds = new[]
        {
            ReadOptionalId(detail.Address?.AddressId),
            ReadOptionalId(detail.BillingAddress?.AddressId),
            ReadOptionalId(detail.InvoiceAddress?.AddressId),
            ReadOptionalId(detail.DeliveryAddress?.AddressId)
        };
        var addresses = new ClientAddress?[4];
        for (var index = 0; index < addressIds.Length; index++)
        {
            if (addressIds[index] is not long addressId)
            {
                continue;
            }

            addresses[index] = await ReadAddressAsync(connection, addressId, cancellationToken);
        }

        var contacts = new List<ClientContact>();
        await using (var contactCommand = connection.CreateCommand())
        {
            contactCommand.CommandText = SelectContactsSql;
            contactCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await using var reader = await contactCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                contacts.Add(new ClientContact(
                    reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                    Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
                    ReadNullableString(reader, 2),
                    ReadNullableString(reader, 3)));
            }
        }

        return detail with
        {
            Address = addresses[0],
            BillingAddress = addresses[1],
            InvoiceAddress = addresses[2],
            DeliveryAddress = addresses[3],
            Contacts = [.. contacts]
        };
    }

    public async Task<ClientWriteResult> CreateAsync(
        ClientWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var clientId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = await NextCodeAsync(connection, transaction, cancellationToken);

        var addressId = await SaveAddressAsync(
            connection, transaction, null, input.Address, cancellationToken);
        var billingAddressId = await SaveAddressAsync(
            connection, transaction, null, input.BillingAddress, cancellationToken);
        var invoiceAddressId = await SaveAddressAsync(
            connection, transaction, null, input.InvoiceAddress, cancellationToken);
        var deliveryAddressId = await SaveAddressAsync(
            connection, transaction, null, input.DeliveryAddress, cancellationToken);

        await using (var clientCommand = connection.CreateCommand())
        {
            clientCommand.Transaction = transaction;
            clientCommand.CommandText = InsertClientSql;
            clientCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            clientCommand.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            AddClientParameters(
                clientCommand,
                input,
                addressId,
                billingAddressId,
                invoiceAddressId,
                deliveryAddressId);
            await clientCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await UpsertPersonAsync(connection, transaction, clientId, input.Type, input, cancellationToken);

        if (input.Contacts is { Length: > 0 })
        {
            foreach (var contact in input.Contacts)
            {
                await InsertContactAsync(connection, transaction, clientId, contact, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new ClientWriteResult(
            ClientWriteOutcome.Success,
            clientId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ClientWriteResult> UpdateAsync(
        long clientId,
        ClientWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int existingStatus;
        int existingPublicEmail;
        int existingPublicSms;
        long? addressId;
        long? billingAddressId;
        long? invoiceAddressId;
        long? deliveryAddressId;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectClientForUpdateSql;
            existingCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ClientWriteResult(ClientWriteOutcome.NotFound, null);
            }

            existingStatus = reader.IsDBNull(1)
                ? DefaultStatus
                : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture);
            existingPublicEmail = reader.IsDBNull(2)
                ? DefaultPublicity
                : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            existingPublicSms = reader.IsDBNull(3)
                ? DefaultPublicity
                : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
            addressId = ReadOptionalInt64(reader, 4);
            billingAddressId = ReadOptionalInt64(reader, 5);
            invoiceAddressId = ReadOptionalInt64(reader, 6);
            deliveryAddressId = ReadOptionalInt64(reader, 7);
        }

        addressId = await SaveAddressAsync(
            connection, transaction, addressId, input.Address, cancellationToken);
        billingAddressId = await SaveAddressAsync(
            connection, transaction, billingAddressId, input.BillingAddress, cancellationToken);
        invoiceAddressId = await SaveAddressAsync(
            connection, transaction, invoiceAddressId, input.InvoiceAddress, cancellationToken);
        deliveryAddressId = await SaveAddressAsync(
            connection, transaction, deliveryAddressId, input.DeliveryAddress, cancellationToken);

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateClientSql;
            updateCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            AddClientParameters(
                updateCommand,
                input with
                {
                    Status = input.Status ?? existingStatus,
                    PublicEmail = input.PublicEmail ?? existingPublicEmail,
                    PublicSms = input.PublicSms ?? existingPublicSms
                },
                addressId,
                billingAddressId,
                invoiceAddressId,
                deliveryAddressId);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await UpsertPersonAsync(connection, transaction, clientId, input.Type, input, cancellationToken);

        if (input.Contacts is not null)
        {
            await ReplaceContactsAsync(connection, transaction, clientId, input.Contacts, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ClientWriteResult(
            ClientWriteOutcome.Success,
            clientId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ClientWriteResult> DeleteAsync(long clientId, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectClientForUpdateSql;
            existingCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new ClientWriteResult(ClientWriteOutcome.NotFound, null);
            }
        }

        await using (var inUseCommand = connection.CreateCommand())
        {
            inUseCommand.Transaction = transaction;
            inUseCommand.CommandText = ClientInUseSql;
            inUseCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            var inUse = Convert.ToInt64(
                await inUseCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (inUse > 0)
            {
                return new ClientWriteResult(ClientWriteOutcome.InUse, null);
            }
        }

        await ReplaceContactsAsync(connection, transaction, clientId, [], cancellationToken);

        foreach (var sql in new[] { DeleteIndividualSql, DeleteCompanySql })
        {
            await using var childCommand = connection.CreateCommand();
            childCommand.Transaction = transaction;
            childCommand.CommandText = sql;
            childCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await childCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteClientSql;
            deleteCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ClientWriteResult(
            ClientWriteOutcome.Success,
            clientId.ToString(CultureInfo.InvariantCulture));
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
        string? pattern,
        ClientQuery query)
    {
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
        command.Parameters.Add("@type", MySqlDbType.VarChar).Value =
            query.Type is null ? DBNull.Value : query.Type;
    }

    private static void AddClientParameters(
        MySqlCommand command,
        ClientWriteInput input,
        long? addressId,
        long? billingAddressId,
        long? invoiceAddressId,
        long? deliveryAddressId)
    {
        command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
        if (string.Equals(command.CommandText, InsertClientSql, StringComparison.Ordinal))
        {
            command.Parameters.Add("@type", MySqlDbType.VarChar).Value = input.Type;
        }

        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            input.Status ?? DefaultStatus;
        command.Parameters.Add("@publicEmail", MySqlDbType.Int32).Value =
            input.PublicEmail ?? DefaultPublicity;
        command.Parameters.Add("@publicSms", MySqlDbType.Int32).Value =
            input.PublicSms ?? DefaultPublicity;
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value =
            addressId is null ? DBNull.Value : addressId.Value;
        command.Parameters.Add("@billingAddressId", MySqlDbType.Int64).Value =
            billingAddressId is null ? DBNull.Value : billingAddressId.Value;
        command.Parameters.Add("@invoiceAddressId", MySqlDbType.Int64).Value =
            invoiceAddressId is null ? DBNull.Value : invoiceAddressId.Value;
        command.Parameters.Add("@deliveryAddressId", MySqlDbType.Int64).Value =
            deliveryAddressId is null ? DBNull.Value : deliveryAddressId.Value;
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
        ClientAddressInput? input,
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
        ClientAddressInput input)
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

    private static async Task<ClientAddress?> ReadAddressAsync(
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

        var street = ReadNullableString(reader, 1) ?? string.Empty;
        return new ClientAddress(
            addressId.ToString(CultureInfo.InvariantCulture),
            street,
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

    private static async Task UpsertPersonAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long clientId,
        string type,
        ClientWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
        if (string.Equals(type, "J", StringComparison.Ordinal))
        {
            command.CommandText = UpsertCompanySql;
            command.Parameters.Add("@corporateName", MySqlDbType.VarChar).Value =
                input.CorporateName is null ? DBNull.Value : input.CorporateName;
            command.Parameters.Add("@cnpj", MySqlDbType.VarChar).Value =
                input.Cnpj is null ? DBNull.Value : input.Cnpj;
            command.Parameters.Add("@stateRegistration", MySqlDbType.VarChar).Value =
                input.StateRegistration is null ? DBNull.Value : input.StateRegistration;
        }
        else
        {
            command.CommandText = UpsertIndividualSql;
            command.Parameters.Add("@cpf", MySqlDbType.VarChar).Value =
                input.Cpf is null ? DBNull.Value : input.Cpf;
            command.Parameters.Add("@rg", MySqlDbType.VarChar).Value =
                input.Rg is null ? DBNull.Value : input.Rg;
            command.Parameters.Add("@birthDate", MySqlDbType.Date).Value =
                input.BirthDate is null
                    ? DBNull.Value
                    : input.BirthDate.Value.ToDateTime(TimeOnly.MinValue);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertContactAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long clientId,
        ClientContactInput contact,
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
        linkCommand.CommandText = InsertClientContactSql;
        linkCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
        linkCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
        await linkCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ReplaceContactsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long clientId,
        ClientContactInput[] contacts,
        CancellationToken cancellationToken)
    {
        var existingIds = new List<long>();
        await using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = SelectContactIdsSql;
            selectCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
            await using var reader = await selectCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                existingIds.Add(reader.GetInt64(0));
            }
        }

        await using (var unlinkCommand = connection.CreateCommand())
        {
            unlinkCommand.Transaction = transaction;
            unlinkCommand.CommandText = DeleteClientContactsSql;
            unlinkCommand.Parameters.Add("@clientId", MySqlDbType.Int64).Value = clientId;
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
            await InsertContactAsync(connection, transaction, clientId, contact, cancellationToken);
        }
    }

    private static ClientListItem ReadListItem(MySqlDataReader reader) =>
        new(
            reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
            ReadNullableString(reader, 1) ?? string.Empty,
            ReadNullableString(reader, 2) ?? string.Empty,
            NormalizeType(ReadNullableString(reader, 3)),
            reader.IsDBNull(4)
                ? DefaultStatus
                : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture),
            ReadNullableString(reader, 8),
            ReadNullableString(reader, 9),
            ReadNullableString(reader, 10),
            reader.IsDBNull(5)
                ? DefaultPublicity
                : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture),
            reader.IsDBNull(6)
                ? DefaultPublicity
                : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture),
            reader.IsDBNull(7) ? null : reader.GetDateTime(7));

    private static ClientDetail ReadDetail(MySqlDataReader reader) =>
        new(
            reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
            ReadNullableString(reader, 1) ?? string.Empty,
            ReadNullableString(reader, 2) ?? string.Empty,
            NormalizeType(ReadNullableString(reader, 3)),
            reader.IsDBNull(4)
                ? DefaultStatus
                : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture),
            reader.IsDBNull(5)
                ? DefaultPublicity
                : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture),
            reader.IsDBNull(6)
                ? DefaultPublicity
                : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture),
            reader.IsDBNull(7) ? null : reader.GetDateTime(7),
            ReadNullableString(reader, 12),
            ReadNullableString(reader, 13),
            reader.IsDBNull(14) ? null : DateOnly.FromDateTime(reader.GetDateTime(14)),
            ReadNullableString(reader, 15),
            ReadNullableString(reader, 16),
            ReadNullableString(reader, 17),
            ReadAddressStub(reader, 8),
            ReadAddressStub(reader, 9),
            ReadAddressStub(reader, 10),
            ReadAddressStub(reader, 11),
            []);

    private static ClientAddress? ReadAddressStub(MySqlDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        var id = reader.GetInt64(ordinal).ToString(CultureInfo.InvariantCulture);
        return new ClientAddress(id, string.Empty, null, null, null, null, null, null, null, null, null);
    }

    private static string NormalizeType(string? type) =>
        string.IsNullOrWhiteSpace(type) ? DefaultType : type.Trim().ToUpperInvariant();

    private static string? ReadNullableString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static long? ReadOptionalInt64(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);

    private static long? ReadOptionalId(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
}
