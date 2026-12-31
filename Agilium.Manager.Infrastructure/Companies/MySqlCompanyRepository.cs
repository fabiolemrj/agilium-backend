using System.Globalization;
using Agilium.Manager.Application.Companies;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Companies;

public sealed class MySqlCompanyRepository : ICompanyRepository
{
    internal const string SelectDetailSql =
        "SELECT e.IDEMPRESA, e.CDEMPRESA, e.NMRZSOCIAL, e.NMFANTASIA, e.NUCNPJ, " +
        "e.DSINSCREST, e.DSINSCRESTVINC, e.DSINSCRMUN, e.NMDISTRIBUIDORA, e.NUREGJUNTACOM, " +
        "e.NUCAPARM, e.STMICROEMPRESA, e.STLUCROPRESUMIDO, e.TPEMPRESA, e.CRT, e.IDCSC, " +
        "e.CSC, e.NUCNAE, e.IDCSC_HOMOL, e.CSC_HOMOL, e.IDLOJA_SITEMERCADO, " +
        "e.CLIENTID_SITEMERCADO, e.CLIENTSECRET_SITEMERCADO, e.IDENDERECO " +
        "FROM empresa AS e WHERE e.IDEMPRESA = @companyId LIMIT 1";

    internal const string SelectAddressSql =
        "SELECT IDENDERECO, ENDER, NUM, COMPL, BAIRRO, CEP, CIDADE, UF, PAIS, IBGE, DSPTREF " +
        "FROM endereco WHERE IDENDERECO = @addressId LIMIT 1";

    internal const string SelectContactsSql =
        "SELECT ct.IDCONTATO, ct.TPCONTATO, ct.DESCR1, ct.DESCR2 " +
        "FROM contato AS ct " +
        "INNER JOIN empresa_contato AS ec ON ec.IDCONTATO = ct.IDCONTATO " +
        "WHERE ec.IDEMPRESA = @companyId ORDER BY ct.TPCONTATO, ct.IDCONTATO";

    internal const string SelectForUpdateSql =
        "SELECT IDENDERECO, CDEMPRESA FROM empresa WHERE IDEMPRESA = @companyId LIMIT 1 FOR UPDATE";

    internal const string SelectCodeExistsSql =
        "SELECT COUNT(*) FROM empresa WHERE CDEMPRESA = @code AND IDEMPRESA <> @ignoreId";

    internal const string SelectNextCodeSql =
        "SELECT COALESCE(MAX(CAST(CDEMPRESA AS UNSIGNED)), 0) FROM empresa";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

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
        "DELETE FROM endereco WHERE IDENDERECO = @addressId";

    internal const string InsertCompanySql =
        "INSERT INTO empresa (IDEMPRESA, IDENDERECO, CDEMPRESA, NMRZSOCIAL, NMFANTASIA, NUCNPJ, " +
        "DSINSCREST, DSINSCRESTVINC, DSINSCRMUN, NMDISTRIBUIDORA, NUREGJUNTACOM, NUCAPARM, " +
        "STMICROEMPRESA, STLUCROPRESUMIDO, TPEMPRESA, CRT, IDCSC, CSC, NUCNAE, IDCSC_HOMOL, " +
        "CSC_HOMOL, IDLOJA_SITEMERCADO, CLIENTID_SITEMERCADO, CLIENTSECRET_SITEMERCADO) " +
        "VALUES (@companyId, @addressId, @code, @corporateName, @fantasyName, @cnpj, " +
        "@stateRegistration, @stateRegistrationLinked, @municipalRegistration, @distributorName, " +
        "@juntaRegistration, @storageCapacity, @isMicroCompany, @isPresumedProfit, @companyType, " +
        "@crt, @cscId, @csc, @cnae, @cscHomologId, @cscHomolog, @siteMercadoStoreId, " +
        "@siteMercadoClientId, @siteMercadoClientSecret)";

    internal const string UpdateCompanySql =
        "UPDATE empresa SET IDENDERECO = @addressId, CDEMPRESA = @code, NMRZSOCIAL = @corporateName, " +
        "NMFANTASIA = @fantasyName, NUCNPJ = @cnpj, DSINSCREST = @stateRegistration, " +
        "DSINSCRESTVINC = @stateRegistrationLinked, DSINSCRMUN = @municipalRegistration, " +
        "NMDISTRIBUIDORA = @distributorName, NUREGJUNTACOM = @juntaRegistration, " +
        "NUCAPARM = @storageCapacity, STMICROEMPRESA = @isMicroCompany, " +
        "STLUCROPRESUMIDO = @isPresumedProfit, TPEMPRESA = @companyType, CRT = @crt, " +
        "IDCSC = @cscId, CSC = CASE WHEN @updateCsc = 0 THEN CSC ELSE @csc END, " +
        "NUCNAE = @cnae, IDCSC_HOMOL = @cscHomologId, " +
        "CSC_HOMOL = CASE WHEN @updateCscHomolog = 0 THEN CSC_HOMOL ELSE @cscHomolog END, " +
        "IDLOJA_SITEMERCADO = @siteMercadoStoreId, CLIENTID_SITEMERCADO = @siteMercadoClientId, " +
        "CLIENTSECRET_SITEMERCADO = CASE WHEN @updateClientSecret = 0 THEN CLIENTSECRET_SITEMERCADO " +
        "ELSE @siteMercadoClientSecret END " +
        "WHERE IDEMPRESA = @companyId";

    internal const string DeleteCompanySql =
        "DELETE FROM empresa WHERE IDEMPRESA = @companyId";

    internal const string InsertContactSql =
        "INSERT INTO contato (IDCONTATO, TPCONTATO, DESCR1, DESCR2, DTHRATU) " +
        "VALUES (@contactId, @type, @description1, @description2, NOW())";

    internal const string InsertCompanyContactSql =
        "INSERT INTO empresa_contato (IDEMPRESA, IDCONTATO) VALUES (@companyId, @contactId)";

    internal const string SelectContactIdsSql =
        "SELECT IDCONTATO FROM empresa_contato WHERE IDEMPRESA = @companyId";

    internal const string DeleteCompanyContactsSql =
        "DELETE FROM empresa_contato WHERE IDEMPRESA = @companyId";

    internal const string DeleteContactSql =
        "DELETE FROM contato WHERE IDCONTATO = @contactId " +
        "AND NOT EXISTS (SELECT 1 FROM empresa_contato WHERE IDCONTATO = @contactId) " +
        "AND NOT EXISTS (SELECT 1 FROM cli_contato WHERE IDCONTATO = @contactId) " +
        "AND NOT EXISTS (SELECT 1 FROM forn_contato WHERE IDCONTATO = @contactId)";

    private readonly string _connectionString;

    public MySqlCompanyRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<CompanyDetail?> GetDetailAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        CompanyRow? row;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = SelectDetailSql;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            row = await reader.ReadAsync(cancellationToken) ? ReadCompanyRow(reader) : null;
        }

        if (row is null)
        {
            return null;
        }

        var address = row.AddressId is > 0
            ? await ReadAddressAsync(connection, row.AddressId.Value, cancellationToken)
            : null;
        var contacts = await ReadContactsAsync(connection, companyId, cancellationToken);

        return new CompanyDetail(
            row.CompanyId.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.CorporateName,
            row.FantasyName,
            row.Cnpj,
            row.StateRegistration,
            row.StateRegistrationLinked,
            row.MunicipalRegistration,
            row.DistributorName,
            row.JuntaRegistration,
            row.StorageCapacity,
            row.IsMicroCompany,
            row.IsPresumedProfit,
            row.CompanyType,
            row.Crt,
            row.CscId,
            !string.IsNullOrEmpty(row.Csc),
            row.Cnae,
            row.CscHomologId,
            !string.IsNullOrEmpty(row.CscHomolog),
            row.SiteMercadoStoreId,
            row.SiteMercadoClientId,
            !string.IsNullOrEmpty(row.SiteMercadoClientSecret),
            address,
            contacts);
    }

    public async Task<CompanyWriteResult> CreateAsync(
        CompanyWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var companyId = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = string.IsNullOrWhiteSpace(input.Code)
            ? await NextCodeAsync(connection, transaction, cancellationToken)
            : input.Code;
        if (await CodeExistsAsync(connection, transaction, code, 0, cancellationToken))
        {
            return new CompanyWriteResult(CompanyWriteOutcome.DuplicateCode);
        }

        var addressId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var addressCommand = connection.CreateCommand())
        {
            addressCommand.Transaction = transaction;
            addressCommand.CommandText = InsertAddressSql;
            AddAddressParameters(addressCommand, addressId, input.Address!);
            await addressCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var companyCommand = connection.CreateCommand())
        {
            companyCommand.Transaction = transaction;
            companyCommand.CommandText = InsertCompanySql;
            AddCompanyParameters(companyCommand, input, companyId, code, addressId);
            await companyCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (input.Contacts is { Length: > 0 })
        {
            foreach (var contact in input.Contacts)
            {
                await InsertContactAsync(
                    connection,
                    transaction,
                    companyId,
                    contact,
                    cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new CompanyWriteResult(
            CompanyWriteOutcome.Success,
            companyId.ToString(CultureInfo.InvariantCulture),
            code);
    }

    public async Task<CompanyWriteResult> UpdateAsync(
        long companyId,
        CompanyWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long? existingAddressId;
        string? existingCode;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectForUpdateSql;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new CompanyWriteResult(CompanyWriteOutcome.NotFound);
            }

            existingAddressId = reader.IsDBNull(0)
                ? null
                : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
            existingCode = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        var code = string.IsNullOrWhiteSpace(input.Code) ? existingCode : input.Code;
        if (await CodeExistsAsync(connection, transaction, code, companyId, cancellationToken))
        {
            return new CompanyWriteResult(CompanyWriteOutcome.DuplicateCode);
        }

        var addressId = await SaveAddressAsync(
            connection,
            transaction,
            existingAddressId,
            input.Address,
            cancellationToken)
            ?? existingAddressId;

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateCompanySql;
            AddCompanyParameters(updateCommand, input, companyId, code, addressId);
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (input.Contacts is not null)
        {
            await ReplaceContactsAsync(
                connection,
                transaction,
                companyId,
                input.Contacts,
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CompanyWriteResult(
            CompanyWriteOutcome.Success,
            companyId.ToString(CultureInfo.InvariantCulture),
            code);
    }

    public async Task<CompanyWriteResult> DeleteAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        long? addressId;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectForUpdateSql;
            existingCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new CompanyWriteResult(CompanyWriteOutcome.NotFound);
            }

            addressId = reader.IsDBNull(0)
                ? null
                : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
        }

        await ReplaceContactsAsync(connection, transaction, companyId, [], cancellationToken);

        try
        {
            await using var deleteCommand = connection.CreateCommand();
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteCompanySql;
            deleteCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (MySqlException exception) when (exception.Number == 1451)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new CompanyWriteResult(CompanyWriteOutcome.InUse);
        }

        if (addressId is > 0)
        {
            await using var addressCommand = connection.CreateCommand();
            addressCommand.Transaction = transaction;
            addressCommand.CommandText = DeleteAddressSql;
            addressCommand.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId.Value;
            await addressCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new CompanyWriteResult(
            CompanyWriteOutcome.Success,
            companyId.ToString(CultureInfo.InvariantCulture));
    }

    private static void AddCompanyParameters(
        MySqlCommand command,
        CompanyWriteInput input,
        long companyId,
        string? code,
        long? addressId)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value =
            addressId is null ? DBNull.Value : addressId.Value;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value =
            code is null ? DBNull.Value : code;
        command.Parameters.Add("@corporateName", MySqlDbType.VarChar).Value = input.CorporateName;
        command.Parameters.Add("@fantasyName", MySqlDbType.VarChar).Value = input.FantasyName;
        command.Parameters.Add("@cnpj", MySqlDbType.VarChar).Value = input.Cnpj;
        command.Parameters.Add("@stateRegistration", MySqlDbType.VarChar).Value =
            input.StateRegistration ?? (object)DBNull.Value;
        command.Parameters.Add("@stateRegistrationLinked", MySqlDbType.VarChar).Value =
            input.StateRegistrationLinked ?? (object)DBNull.Value;
        command.Parameters.Add("@municipalRegistration", MySqlDbType.VarChar).Value =
            input.MunicipalRegistration ?? (object)DBNull.Value;
        command.Parameters.Add("@distributorName", MySqlDbType.VarChar).Value =
            input.DistributorName ?? (object)DBNull.Value;
        command.Parameters.Add("@juntaRegistration", MySqlDbType.VarChar).Value =
            input.JuntaRegistration ?? (object)DBNull.Value;
        command.Parameters.Add("@storageCapacity", MySqlDbType.Double).Value =
            input.StorageCapacity is null
                ? DBNull.Value
                : (double)input.StorageCapacity.Value;
        command.Parameters.Add("@isMicroCompany", MySqlDbType.Int32).Value = input.IsMicroCompany;
        command.Parameters.Add("@isPresumedProfit", MySqlDbType.Int32).Value = input.IsPresumedProfit;
        command.Parameters.Add("@companyType", MySqlDbType.Int32).Value = input.CompanyType;
        command.Parameters.Add("@crt", MySqlDbType.Int32).Value = input.Crt;
        command.Parameters.Add("@cscId", MySqlDbType.VarChar).Value =
            input.CscId ?? (object)DBNull.Value;
        command.Parameters.Add("@csc", MySqlDbType.VarChar).Value =
            string.IsNullOrEmpty(input.Csc) ? DBNull.Value : input.Csc;
        command.Parameters.Add("@updateCsc", MySqlDbType.Int32).Value =
            input.Csc is null ? 0 : 1;
        command.Parameters.Add("@cnae", MySqlDbType.VarChar).Value =
            input.Cnae ?? (object)DBNull.Value;
        command.Parameters.Add("@cscHomologId", MySqlDbType.VarChar).Value =
            input.CscHomologId ?? (object)DBNull.Value;
        command.Parameters.Add("@cscHomolog", MySqlDbType.VarChar).Value =
            string.IsNullOrEmpty(input.CscHomolog) ? DBNull.Value : input.CscHomolog;
        command.Parameters.Add("@updateCscHomolog", MySqlDbType.Int32).Value =
            input.CscHomolog is null ? 0 : 1;
        command.Parameters.Add("@siteMercadoStoreId", MySqlDbType.VarChar).Value =
            input.SiteMercadoStoreId ?? (object)DBNull.Value;
        command.Parameters.Add("@siteMercadoClientId", MySqlDbType.VarChar).Value =
            input.SiteMercadoClientId ?? (object)DBNull.Value;
        command.Parameters.Add("@siteMercadoClientSecret", MySqlDbType.VarChar).Value =
            string.IsNullOrEmpty(input.SiteMercadoClientSecret)
                ? DBNull.Value
                : input.SiteMercadoClientSecret;
        command.Parameters.Add("@updateClientSecret", MySqlDbType.Int32).Value =
            input.SiteMercadoClientSecret is null ? 0 : 1;
    }

    private static async Task<CompanyAddress?> ReadAddressAsync(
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

        return new CompanyAddress(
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

    private static async Task<CompanyContact[]> ReadContactsAsync(
        MySqlConnection connection,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = SelectContactsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var contacts = new List<CompanyContact>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            contacts.Add(new CompanyContact(
                reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                reader.IsDBNull(1)
                    ? 0
                    : Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture),
                ReadNullableString(reader, 2),
                ReadNullableString(reader, 3)));
        }

        return [.. contacts];
    }

    private static async Task<long?> SaveAddressAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long? existingAddressId,
        CompanyAddressInput? input,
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
        CompanyAddressInput input)
    {
        command.Parameters.Add("@addressId", MySqlDbType.Int64).Value = addressId;
        command.Parameters.Add("@street", MySqlDbType.VarChar).Value = input.Street;
        command.Parameters.Add("@number", MySqlDbType.VarChar).Value =
            input.Number ?? (object)DBNull.Value;
        command.Parameters.Add("@complement", MySqlDbType.VarChar).Value =
            input.Complement ?? (object)DBNull.Value;
        command.Parameters.Add("@district", MySqlDbType.VarChar).Value =
            input.District ?? (object)DBNull.Value;
        command.Parameters.Add("@zipCode", MySqlDbType.VarChar).Value =
            input.ZipCode ?? (object)DBNull.Value;
        command.Parameters.Add("@city", MySqlDbType.VarChar).Value =
            input.City ?? (object)DBNull.Value;
        command.Parameters.Add("@state", MySqlDbType.VarChar).Value =
            input.State ?? (object)DBNull.Value;
        command.Parameters.Add("@country", MySqlDbType.VarChar).Value =
            input.Country ?? (object)DBNull.Value;
        command.Parameters.Add("@ibge", MySqlDbType.Int32).Value =
            input.Ibge is null ? DBNull.Value : input.Ibge.Value;
        command.Parameters.Add("@reference", MySqlDbType.VarChar).Value =
            input.Reference ?? (object)DBNull.Value;
    }

    private static async Task InsertContactAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CompanyContactInput contact,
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
                contact.Description1 ?? (object)DBNull.Value;
            contactCommand.Parameters.Add("@description2", MySqlDbType.VarChar).Value =
                contact.Description2 ?? (object)DBNull.Value;
            await contactCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var linkCommand = connection.CreateCommand();
        linkCommand.Transaction = transaction;
        linkCommand.CommandText = InsertCompanyContactSql;
        linkCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        linkCommand.Parameters.Add("@contactId", MySqlDbType.Int64).Value = contactId;
        await linkCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ReplaceContactsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        CompanyContactInput[] contacts,
        CancellationToken cancellationToken)
    {
        var existingIds = new List<long>();
        await using (var selectCommand = connection.CreateCommand())
        {
            selectCommand.Transaction = transaction;
            selectCommand.CommandText = SelectContactIdsSql;
            selectCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await using var reader = await selectCommand.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                existingIds.Add(reader.GetInt64(0));
            }
        }

        await using (var unlinkCommand = connection.CreateCommand())
        {
            unlinkCommand.Transaction = transaction;
            unlinkCommand.CommandText = DeleteCompanyContactsSql;
            unlinkCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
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
            await InsertContactAsync(connection, transaction, companyId, contact, cancellationToken);
        }
    }

    private static async Task<bool> CodeExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string? code,
        long ignoreId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectCodeExistsSql;
        command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
        command.Parameters.Add("@ignoreId", MySqlDbType.Int64).Value = ignoreId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<string> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectNextCodeSql;
        var max = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return (max + 1).ToString("D6", CultureInfo.InvariantCulture);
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

    private static CompanyRow ReadCompanyRow(MySqlDataReader reader) =>
        new(
            reader.GetInt64(0),
            ReadNullableString(reader, 1),
            ReadNullableString(reader, 2),
            ReadNullableString(reader, 3),
            ReadNullableString(reader, 4),
            ReadNullableString(reader, 5),
            ReadNullableString(reader, 6),
            ReadNullableString(reader, 7),
            ReadNullableString(reader, 8),
            ReadNullableString(reader, 9),
            reader.IsDBNull(10)
                ? null
                : Convert.ToDecimal(reader.GetValue(10), CultureInfo.InvariantCulture),
            ReadInt32(reader, 11),
            ReadInt32(reader, 12),
            reader.IsDBNull(13)
                ? null
                : Convert.ToInt32(reader.GetValue(13), CultureInfo.InvariantCulture),
            reader.IsDBNull(14)
                ? null
                : Convert.ToInt32(reader.GetValue(14), CultureInfo.InvariantCulture),
            ReadNullableString(reader, 15),
            ReadNullableString(reader, 16),
            ReadNullableString(reader, 17),
            ReadNullableString(reader, 18),
            ReadNullableString(reader, 19),
            ReadNullableString(reader, 20),
            ReadNullableString(reader, 21),
            ReadNullableString(reader, 22),
            reader.IsDBNull(23)
                ? null
                : Convert.ToInt64(reader.GetValue(23), CultureInfo.InvariantCulture));

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private static string? ReadNullableString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private sealed record CompanyRow(
        long CompanyId,
        string? Code,
        string? CorporateName,
        string? FantasyName,
        string? Cnpj,
        string? StateRegistration,
        string? StateRegistrationLinked,
        string? MunicipalRegistration,
        string? DistributorName,
        string? JuntaRegistration,
        decimal? StorageCapacity,
        int IsMicroCompany,
        int IsPresumedProfit,
        int? CompanyType,
        int? Crt,
        string? CscId,
        string? Csc,
        string? Cnae,
        string? CscHomologId,
        string? CscHomolog,
        string? SiteMercadoStoreId,
        string? SiteMercadoClientId,
        string? SiteMercadoClientSecret,
        long? AddressId);
}
