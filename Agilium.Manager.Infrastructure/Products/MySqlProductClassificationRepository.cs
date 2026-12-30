using System.Globalization;
using Agilium.Manager.Application.Products;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Products;

public sealed class MySqlProductClassificationRepository : IProductClassificationRepository
{
    internal const string SelectGroupPageSql =
        "SELECT G.IDGRUPO, G.CDGRUPO, G.NMGRUPO, G.STATIVO, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDGRUPO = G.IDGRUPO) " +
        "FROM prod_grupo AS G " +
        "WHERE G.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR G.STATIVO = @status) " +
        "AND (@pattern IS NULL OR G.NMGRUPO LIKE @pattern OR G.CDGRUPO LIKE @pattern) " +
        "ORDER BY G.NMGRUPO " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountGroupSql =
        "SELECT COUNT(*) FROM prod_grupo AS G " +
        "WHERE G.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR G.STATIVO = @status) " +
        "AND (@pattern IS NULL OR G.NMGRUPO LIKE @pattern OR G.CDGRUPO LIKE @pattern)";

    internal const string SelectGroupByIdSql =
        "SELECT G.IDGRUPO, G.CDGRUPO, G.NMGRUPO, G.STATIVO, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDGRUPO = G.IDGRUPO), " +
        "(SELECT COUNT(*) FROM prod_subgrupo AS SG WHERE SG.IDGRUPO = G.IDGRUPO) " +
        "FROM prod_grupo AS G " +
        "WHERE G.IDGRUPO = @groupId AND G.IDEMPRESA = @companyId LIMIT 1";

    internal const string GroupExistsSql =
        "SELECT COUNT(*) FROM prod_grupo WHERE IDGRUPO = @groupId AND IDEMPRESA = @companyId";

    internal const string GroupInUseSql =
        "SELECT (SELECT COUNT(*) FROM produto WHERE IDGRUPO = @groupId), " +
        "(SELECT COUNT(*) FROM prod_subgrupo WHERE IDGRUPO = @groupId)";

    internal const string NextGroupCodeSql =
        "SELECT COALESCE(MAX(CAST(CDGRUPO AS UNSIGNED)), 0) FROM prod_grupo " +
        "WHERE IDEMPRESA = @companyId";

    internal const string InsertGroupSql =
        "INSERT INTO prod_grupo (IDGRUPO, IDEMPRESA, CDGRUPO, NMGRUPO, STATIVO) " +
        "VALUES (@id, @companyId, @code, @name, @status)";

    internal const string UpdateGroupSql =
        "UPDATE prod_grupo SET NMGRUPO = @name, STATIVO = @status " +
        "WHERE IDGRUPO = @groupId AND IDEMPRESA = @companyId";

    internal const string DeleteGroupSql =
        "DELETE FROM prod_grupo WHERE IDGRUPO = @groupId AND IDEMPRESA = @companyId";

    internal const string SelectSubGroupsSql =
        "SELECT SG.IDSUBGRUPO, SG.IDGRUPO, SG.NMSUBGRUPO, SG.STATIVO, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDSUBGRUPO = SG.IDSUBGRUPO) " +
        "FROM prod_subgrupo AS SG " +
        "INNER JOIN prod_grupo AS G ON G.IDGRUPO = SG.IDGRUPO AND G.IDEMPRESA = @companyId " +
        "WHERE SG.IDGRUPO = @groupId " +
        "ORDER BY SG.NMSUBGRUPO";

    internal const string SubGroupExistsSql =
        "SELECT COUNT(*) FROM prod_subgrupo AS SG " +
        "INNER JOIN prod_grupo AS G ON G.IDGRUPO = SG.IDGRUPO AND G.IDEMPRESA = @companyId " +
        "WHERE SG.IDSUBGRUPO = @subGroupId AND SG.IDGRUPO = @groupId";

    internal const string SubGroupInUseSql =
        "SELECT COUNT(*) FROM produto WHERE IDSUBGRUPO = @subGroupId";

    internal const string InsertSubGroupSql =
        "INSERT INTO prod_subgrupo (IDSUBGRUPO, IDGRUPO, NMSUBGRUPO, STATIVO) " +
        "VALUES (@id, @groupId, @name, @status)";

    internal const string UpdateSubGroupSql =
        "UPDATE prod_subgrupo SET NMSUBGRUPO = @name, STATIVO = @status " +
        "WHERE IDSUBGRUPO = @subGroupId AND IDGRUPO = @groupId";

    internal const string DeleteSubGroupSql =
        "DELETE FROM prod_subgrupo WHERE IDSUBGRUPO = @subGroupId AND IDGRUPO = @groupId";

    internal const string SelectDepartmentPageSql =
        "SELECT D.IDDEP, D.CDDEP, D.NMDEP, D.STDEP, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDDEP = D.IDDEP) " +
        "FROM prod_departamento AS D " +
        "WHERE D.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR D.STDEP = @status) " +
        "AND (@pattern IS NULL OR D.NMDEP LIKE @pattern OR D.CDDEP LIKE @pattern) " +
        "ORDER BY D.CDDEP " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountDepartmentSql =
        "SELECT COUNT(*) FROM prod_departamento AS D " +
        "WHERE D.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR D.STDEP = @status) " +
        "AND (@pattern IS NULL OR D.NMDEP LIKE @pattern OR D.CDDEP LIKE @pattern)";

    internal const string SelectDepartmentByIdSql =
        "SELECT D.IDDEP, D.CDDEP, D.NMDEP, D.STDEP, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDDEP = D.IDDEP) " +
        "FROM prod_departamento AS D " +
        "WHERE D.IDDEP = @departmentId AND D.IDEMPRESA = @companyId LIMIT 1";

    internal const string DepartmentExistsSql =
        "SELECT COUNT(*) FROM prod_departamento " +
        "WHERE IDDEP = @departmentId AND IDEMPRESA = @companyId";

    internal const string DepartmentInUseSql =
        "SELECT COUNT(*) FROM produto WHERE IDDEP = @departmentId";

    internal const string NextDepartmentCodeSql =
        "SELECT COALESCE(MAX(CAST(CDDEP AS UNSIGNED)), 0) FROM prod_departamento " +
        "WHERE IDEMPRESA = @companyId";

    internal const string InsertDepartmentSql =
        "INSERT INTO prod_departamento (IDDEP, IDEMPRESA, CDDEP, NMDEP, STDEP) " +
        "VALUES (@id, @companyId, @code, @name, @status)";

    internal const string UpdateDepartmentSql =
        "UPDATE prod_departamento SET NMDEP = @name, STDEP = @status " +
        "WHERE IDDEP = @departmentId AND IDEMPRESA = @companyId";

    internal const string DeleteDepartmentSql =
        "DELETE FROM prod_departamento WHERE IDDEP = @departmentId AND IDEMPRESA = @companyId";

    internal const string SelectBrandPageSql =
        "SELECT M.IDMARCA, M.CDMARCA, M.NMMARCA, M.STMARCA, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDMARCA = M.IDMARCA) " +
        "FROM prod_marca AS M " +
        "WHERE M.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR M.STMARCA = @status) " +
        "AND (@pattern IS NULL OR M.NMMARCA LIKE @pattern OR M.CDMARCA LIKE @pattern) " +
        "ORDER BY M.CDMARCA " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountBrandSql =
        "SELECT COUNT(*) FROM prod_marca AS M " +
        "WHERE M.IDEMPRESA = @companyId " +
        "AND (@status IS NULL OR M.STMARCA = @status) " +
        "AND (@pattern IS NULL OR M.NMMARCA LIKE @pattern OR M.CDMARCA LIKE @pattern)";

    internal const string SelectBrandByIdSql =
        "SELECT M.IDMARCA, M.CDMARCA, M.NMMARCA, M.STMARCA, " +
        "(SELECT COUNT(*) FROM produto AS P WHERE P.IDMARCA = M.IDMARCA) " +
        "FROM prod_marca AS M " +
        "WHERE M.IDMARCA = @brandId AND M.IDEMPRESA = @companyId LIMIT 1";

    internal const string BrandExistsSql =
        "SELECT COUNT(*) FROM prod_marca WHERE IDMARCA = @brandId AND IDEMPRESA = @companyId";

    internal const string BrandInUseSql =
        "SELECT COUNT(*) FROM produto WHERE IDMARCA = @brandId";

    internal const string NextBrandCodeSql =
        "SELECT COALESCE(MAX(CAST(CDMARCA AS UNSIGNED)), 0) FROM prod_marca " +
        "WHERE IDEMPRESA = @companyId";

    internal const string InsertBrandSql =
        "INSERT INTO prod_marca (IDMARCA, IDEMPRESA, CDMARCA, NMMARCA, STMARCA) " +
        "VALUES (@id, @companyId, @code, @name, @status)";

    internal const string UpdateBrandSql =
        "UPDATE prod_marca SET NMMARCA = @name, STMARCA = @status " +
        "WHERE IDMARCA = @brandId AND IDEMPRESA = @companyId";

    internal const string DeleteBrandSql =
        "DELETE FROM prod_marca WHERE IDMARCA = @brandId AND IDEMPRESA = @companyId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int ActiveStatus = 1;

    private readonly string _connectionString;

    public MySqlProductClassificationRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public Task<ProductClassificationPage> GetGroupPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken) =>
        GetPageAsync(
            companyId,
            query,
            SelectGroupPageSql,
            CountGroupSql,
            cancellationToken);

    public async Task<ProductGroupDetail?> GetGroupByIdAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectGroupByIdSql;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ProductGroupDetail(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
            Convert.ToInt64(reader.GetValue(4), CultureInfo.InvariantCulture),
            Convert.ToInt64(reader.GetValue(5), CultureInfo.InvariantCulture));
    }

    public Task<ProductClassificationWriteResult> CreateGroupAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        CreateAsync(companyId, input, NextGroupCodeSql, InsertGroupSql, cancellationToken);

    public Task<ProductClassificationWriteResult> UpdateGroupAsync(
        long companyId,
        long groupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        UpdateAsync(
            companyId,
            input,
            groupId,
            GroupExistsSql,
            UpdateGroupSql,
            "@groupId",
            cancellationToken);

    public async Task<ProductClassificationWriteResult> DeleteGroupAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(
                connection,
                transaction,
                GroupExistsSql,
                "@groupId",
                groupId,
                "@companyId",
                companyId,
                cancellationToken))
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        await using (var inUseCommand = connection.CreateCommand())
        {
            inUseCommand.Transaction = transaction;
            inUseCommand.CommandText = GroupInUseSql;
            inUseCommand.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
            await using var reader = await inUseCommand.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                var products = reader.IsDBNull(0)
                    ? 0L
                    : Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
                var subGroups = reader.IsDBNull(1)
                    ? 0L
                    : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture);
                if (products + subGroups > 0)
                {
                    return new ProductClassificationWriteResult(
                        ProductClassificationOutcome.InUse);
                }
            }
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteGroupSql;
            deleteCommand.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
            deleteCommand.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(ProductClassificationOutcome.Success);
    }

    public async Task<ProductSubGroupItem[]?> GetSubGroupsAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await ExistsAsync(
                connection,
                null,
                GroupExistsSql,
                "@groupId",
                groupId,
                "@companyId",
                companyId,
                cancellationToken))
        {
            return null;
        }

        var items = new List<ProductSubGroupItem>();
        await using var command = connection.CreateCommand();
        command.CommandText = SelectSubGroupsSql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new ProductSubGroupItem(
                ReadInt64AsString(reader, 0),
                ReadInt64AsString(reader, 1),
                ReadString(reader, 2) ?? string.Empty,
                reader.IsDBNull(3)
                    ? 0
                    : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
                Convert.ToInt64(reader.GetValue(4), CultureInfo.InvariantCulture)));
        }

        return [.. items];
    }

    public async Task<ProductClassificationWriteResult> CreateSubGroupAsync(
        long companyId,
        long groupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(
                connection,
                transaction,
                GroupExistsSql,
                "@groupId",
                groupId,
                "@companyId",
                companyId,
                cancellationToken))
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        var subGroupId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = InsertSubGroupSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = subGroupId;
            command.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(
            ProductClassificationOutcome.Success,
            subGroupId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductClassificationWriteResult> UpdateSubGroupAsync(
        long companyId,
        long groupId,
        long subGroupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await SubGroupExistsAsync(
                connection,
                transaction,
                companyId,
                groupId,
                subGroupId,
                cancellationToken))
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = UpdateSubGroupSql;
            command.Parameters.Add("@subGroupId", MySqlDbType.Int64).Value = subGroupId;
            command.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(
            ProductClassificationOutcome.Success,
            subGroupId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProductClassificationWriteResult> DeleteSubGroupAsync(
        long companyId,
        long groupId,
        long subGroupId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await SubGroupExistsAsync(
                connection,
                transaction,
                companyId,
                groupId,
                subGroupId,
                cancellationToken))
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        if (await CountAsync(
                connection,
                transaction,
                SubGroupInUseSql,
                "@subGroupId",
                subGroupId,
                cancellationToken) > 0)
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.InUse);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = DeleteSubGroupSql;
            command.Parameters.Add("@subGroupId", MySqlDbType.Int64).Value = subGroupId;
            command.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(ProductClassificationOutcome.Success);
    }

    public Task<ProductClassificationPage> GetDepartmentPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken) =>
        GetPageAsync(
            companyId,
            query,
            SelectDepartmentPageSql,
            CountDepartmentSql,
            cancellationToken);

    public async Task<ProductClassificationItem?> GetDepartmentByIdAsync(
        long companyId,
        long departmentId,
        CancellationToken cancellationToken) =>
        await GetItemByIdAsync(
            SelectDepartmentByIdSql,
            "@departmentId",
            companyId,
            departmentId,
            cancellationToken);

    public Task<ProductClassificationWriteResult> CreateDepartmentAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        CreateAsync(companyId, input, NextDepartmentCodeSql, InsertDepartmentSql, cancellationToken);

    public Task<ProductClassificationWriteResult> UpdateDepartmentAsync(
        long companyId,
        long departmentId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        UpdateAsync(
            companyId,
            input,
            departmentId,
            DepartmentExistsSql,
            UpdateDepartmentSql,
            "@departmentId",
            cancellationToken);

    public Task<ProductClassificationWriteResult> DeleteDepartmentAsync(
        long companyId,
        long departmentId,
        CancellationToken cancellationToken) =>
        DeleteAsync(
            companyId,
            departmentId,
            DepartmentExistsSql,
            DepartmentInUseSql,
            DeleteDepartmentSql,
            "@departmentId",
            cancellationToken);

    public Task<ProductClassificationPage> GetBrandPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken) =>
        GetPageAsync(
            companyId,
            query,
            SelectBrandPageSql,
            CountBrandSql,
            cancellationToken);

    public async Task<ProductClassificationItem?> GetBrandByIdAsync(
        long companyId,
        long brandId,
        CancellationToken cancellationToken) =>
        await GetItemByIdAsync(
            SelectBrandByIdSql,
            "@brandId",
            companyId,
            brandId,
            cancellationToken);

    public Task<ProductClassificationWriteResult> CreateBrandAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        CreateAsync(companyId, input, NextBrandCodeSql, InsertBrandSql, cancellationToken);

    public Task<ProductClassificationWriteResult> UpdateBrandAsync(
        long companyId,
        long brandId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken) =>
        UpdateAsync(
            companyId,
            input,
            brandId,
            BrandExistsSql,
            UpdateBrandSql,
            "@brandId",
            cancellationToken);

    public Task<ProductClassificationWriteResult> DeleteBrandAsync(
        long companyId,
        long brandId,
        CancellationToken cancellationToken) =>
        DeleteAsync(
            companyId,
            brandId,
            BrandExistsSql,
            BrandInUseSql,
            DeleteBrandSql,
            "@brandId",
            cancellationToken);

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

    private async Task<ProductClassificationPage> GetPageAsync(
        long companyId,
        ProductClassificationQuery query,
        string selectSql,
        string countSql,
        CancellationToken cancellationToken)
    {
        var pattern = BuildSearchPattern(query.Search);
        var offset = ((long)query.Page - 1) * query.PageSize;
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var countCommand = connection.CreateCommand();
        countCommand.CommandText = countSql;
        AddListParameters(countCommand, companyId, pattern, query);
        var totalCount = Convert.ToInt64(
            await countCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);

        await using var pageCommand = connection.CreateCommand();
        pageCommand.CommandText = selectSql;
        AddListParameters(pageCommand, companyId, pattern, query);
        pageCommand.Parameters.Add("@pageSize", MySqlDbType.Int32).Value = query.PageSize;
        pageCommand.Parameters.Add("@offset", MySqlDbType.Int64).Value = offset;

        var items = new List<ProductClassificationItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadItem(reader));
        }

        return new ProductClassificationPage(items, query.Page, query.PageSize, totalCount);
    }

    private async Task<ProductClassificationItem?> GetItemByIdAsync(
        string selectSql,
        string idParameter,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = selectSql;
        command.Parameters.Add(idParameter, MySqlDbType.Int64).Value = id;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadItem(reader) : null;
    }

    private async Task<ProductClassificationWriteResult> CreateAsync(
        long companyId,
        ProductClassificationWriteInput input,
        string nextCodeSql,
        string insertSql,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var id = await NextUuidAsync(connection, transaction, cancellationToken);
        var code = FormatCode(
            await NextCodeAsync(connection, transaction, nextCodeSql, companyId, cancellationToken)
            + 1);
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = insertSql;
            command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@code", MySqlDbType.VarChar).Value = code;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(
            ProductClassificationOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    private async Task<ProductClassificationWriteResult> UpdateAsync(
        long companyId,
        ProductClassificationWriteInput input,
        long id,
        string existsSql,
        string updateSql,
        string idParameter,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(
                connection,
                transaction,
                existsSql,
                idParameter,
                id,
                "@companyId",
                companyId,
                cancellationToken))
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = updateSql;
            command.Parameters.Add(idParameter, MySqlDbType.Int64).Value = id;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            command.Parameters.Add("@name", MySqlDbType.VarChar).Value = input.Name;
            command.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? ActiveStatus;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(
            ProductClassificationOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    private async Task<ProductClassificationWriteResult> DeleteAsync(
        long companyId,
        long id,
        string existsSql,
        string inUseSql,
        string deleteSql,
        string idParameter,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        if (!await ExistsAsync(
                connection,
                transaction,
                existsSql,
                idParameter,
                id,
                "@companyId",
                companyId,
                cancellationToken))
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.NotFound);
        }

        if (await CountAsync(
                connection,
                transaction,
                inUseSql,
                idParameter,
                id,
                cancellationToken) > 0)
        {
            return new ProductClassificationWriteResult(ProductClassificationOutcome.InUse);
        }

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = deleteSql;
            command.Parameters.Add(idParameter, MySqlDbType.Int64).Value = id;
            command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProductClassificationWriteResult(ProductClassificationOutcome.Success);
    }

    private static async Task<bool> SubGroupExistsAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long companyId,
        long groupId,
        long subGroupId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SubGroupExistsSql;
        command.Parameters.Add("@subGroupId", MySqlDbType.Int64).Value = subGroupId;
        command.Parameters.Add("@groupId", MySqlDbType.Int64).Value = groupId;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<bool> ExistsAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        string existsSql,
        string idParameter,
        long id,
        string companyParameter,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = existsSql;
        command.Parameters.Add(idParameter, MySqlDbType.Int64).Value = id;
        command.Parameters.Add(companyParameter, MySqlDbType.Int64).Value = companyId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<long> CountAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        string idParameter,
        long id,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.Parameters.Add(idParameter, MySqlDbType.Int64).Value = id;
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static async Task<long> NextCodeAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sql,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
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

    private static void AddListParameters(
        MySqlCommand command,
        long companyId,
        string? pattern,
        ProductClassificationQuery query)
    {
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static ProductClassificationItem ReadItem(MySqlDataReader reader) =>
        new(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
            Convert.ToInt64(reader.GetValue(4), CultureInfo.InvariantCulture));

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
}
