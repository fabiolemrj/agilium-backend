using System.Globalization;
using Agilium.Manager.Application.Profiles;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Profiles;

public sealed class MySqlProfileDirectoryRepository : IProfileDirectoryRepository
{
    internal const string ListSql =
        "SELECT p.id_perfil, p.descricao, COUNT(u.id_usuario) " +
        "FROM ca_perfis AS p " +
        "LEFT JOIN ca_usuarios AS u ON u.id_perfil = p.id_perfil " +
        "GROUP BY p.id_perfil, p.descricao " +
        "ORDER BY p.descricao, p.id_perfil";

    internal const string SelectProfileSql =
        "SELECT id_perfil, descricao FROM ca_perfis WHERE id_perfil = @profileId LIMIT 1";

    internal const string SelectPermissionsSql =
        "SELECT a.id_area, a.titulo, a.hierarquia, a.ordem, a.subitem, a.idtag, " +
        "CASE WHEN perm.id_area IS NULL THEN 0 ELSE 1 END " +
        "FROM ca_areas AS a " +
        "LEFT JOIN ca_permissoes AS perm " +
        "ON perm.id_area = a.id_area AND perm.id_perfil = @profileId " +
        "ORDER BY a.hierarquia, a.ordem, a.id_area";

    internal const string SelectProfileForUpdateSql =
        "SELECT id_perfil, descricao FROM ca_perfis WHERE id_perfil = @profileId LIMIT 1 FOR UPDATE";

    internal const string DescriptionExistsSql =
        "SELECT COUNT(*) FROM ca_perfis WHERE descricao = @description";

    internal const string DescriptionInUseSql =
        "SELECT COUNT(*) FROM ca_perfis WHERE descricao = @description AND id_perfil <> @profileId";

    internal const string InsertProfileSql =
        "INSERT INTO ca_perfis (descricao) VALUES (@description)";

    internal const string LastInsertIdSql = "SELECT LAST_INSERT_ID()";

    internal const string RenameProfileSql =
        "UPDATE ca_perfis SET descricao = @description WHERE id_perfil = @profileId";

    internal const string ProfileUserCountSql =
        "SELECT COUNT(*) FROM ca_usuarios WHERE id_perfil = @profileId";

    internal const string DeleteProfilePermissionsSql =
        "DELETE FROM ca_permissoes WHERE id_perfil = @profileId";

    internal const string DeleteProfileSql =
        "DELETE FROM ca_perfis WHERE id_perfil = @profileId";

    internal const string SelectAllAreaIdsSql =
        "SELECT id_area FROM ca_areas ORDER BY id_area";

    internal const string InsertPermissionSql =
        "INSERT INTO ca_permissoes (id_perfil, id_area) VALUES (@profileId, @areaId)";

    private readonly string _connectionString;

    public MySqlProfileDirectoryRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<IReadOnlyList<ProfileSummary>> ListAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = ListSql;

        var items = new List<ProfileSummary>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var profileId = Convert.ToInt64(
                reader.GetValue(0),
                CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            var description = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var userCount = Convert.ToInt64(
                reader.GetValue(2),
                CultureInfo.InvariantCulture);

            items.Add(new ProfileSummary(profileId, description, userCount));
        }

        return items;
    }

    public async Task<ProfilePermissions?> GetPermissionsAsync(
        long profileId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var profileCommand = connection.CreateCommand();
        profileCommand.CommandText = SelectProfileSql;
        profileCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;

        string profileName;
        await using (var profileReader = await profileCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await profileReader.ReadAsync(cancellationToken))
            {
                return null;
            }

            profileName = profileReader.IsDBNull(1) ? string.Empty : profileReader.GetString(1);
        }

        await using var permissionsCommand = connection.CreateCommand();
        permissionsCommand.CommandText = SelectPermissionsSql;
        permissionsCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;

        var areas = new List<PermissionArea>();
        await using var reader = await permissionsCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var areaId = Convert.ToInt64(
                reader.GetValue(0),
                CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            var title = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var hierarchy = reader.IsDBNull(2)
                ? 0
                : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            var order = reader.IsDBNull(3)
                ? 0
                : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
            var subItem = reader.IsDBNull(4)
                ? 0
                : Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture);
            var tag = reader.IsDBNull(5)
                ? (int?)null
                : Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture);
            var selected = Convert.ToInt32(
                reader.GetValue(6),
                CultureInfo.InvariantCulture) == 1;

            areas.Add(new PermissionArea(
                areaId,
                title,
                hierarchy,
                order,
                subItem,
                tag,
                selected));
        }

        return new ProfilePermissions(
            profileId.ToString(CultureInfo.InvariantCulture),
            profileName,
            areas);
    }

    public async Task<ProfileWriteResult> CreateAsync(
        string description,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var duplicateCommand = connection.CreateCommand())
        {
            duplicateCommand.CommandText = DescriptionExistsSql;
            duplicateCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = description;
            var duplicates = Convert.ToInt64(
                await duplicateCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (duplicates > 0)
            {
                return new ProfileWriteResult(ProfileWriteOutcome.DuplicateDescription);
            }
        }

        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.CommandText = InsertProfileSql;
            insertCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = description;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var idCommand = connection.CreateCommand();
        idCommand.CommandText = LastInsertIdSql;
        var id = Convert.ToInt64(
            await idCommand.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return new ProfileWriteResult(
            ProfileWriteOutcome.Success,
            id.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProfileWriteResult> RenameAsync(
        long profileId,
        string description,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var profile = await SelectProfileAsync(connection, transaction, profileId, cancellationToken);
        if (profile is null)
        {
            return new ProfileWriteResult(ProfileWriteOutcome.NotFound);
        }

        if (IsProtectedProfile(profileId, profile))
        {
            return new ProfileWriteResult(ProfileWriteOutcome.ProtectedProfile);
        }

        await using (var duplicateCommand = connection.CreateCommand())
        {
            duplicateCommand.Transaction = transaction;
            duplicateCommand.CommandText = DescriptionInUseSql;
            duplicateCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = description;
            duplicateCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
            var duplicates = Convert.ToInt64(
                await duplicateCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (duplicates > 0)
            {
                return new ProfileWriteResult(ProfileWriteOutcome.DuplicateDescription);
            }
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = RenameProfileSql;
            updateCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value = description;
            updateCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProfileWriteResult(
            ProfileWriteOutcome.Success,
            profileId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProfileWriteResult> DeleteAsync(
        long profileId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var profile = await SelectProfileAsync(connection, transaction, profileId, cancellationToken);
        if (profile is null)
        {
            return new ProfileWriteResult(ProfileWriteOutcome.NotFound);
        }

        if (IsProtectedProfile(profileId, profile))
        {
            return new ProfileWriteResult(ProfileWriteOutcome.ProtectedProfile);
        }

        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.Transaction = transaction;
            countCommand.CommandText = ProfileUserCountSql;
            countCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
            var users = Convert.ToInt64(
                await countCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (users > 0)
            {
                return new ProfileWriteResult(ProfileWriteOutcome.InUse);
            }
        }

        await using (var permissionsCommand = connection.CreateCommand())
        {
            permissionsCommand.Transaction = transaction;
            permissionsCommand.CommandText = DeleteProfilePermissionsSql;
            permissionsCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
            await permissionsCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteProfileSql;
            deleteCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProfileWriteResult(
            ProfileWriteOutcome.Success,
            profileId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<ProfileWriteResult> ReplacePermissionsAsync(
        long profileId,
        IReadOnlyCollection<long> areaIds,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var profile = await SelectProfileAsync(connection, transaction, profileId, cancellationToken);
        if (profile is null)
        {
            return new ProfileWriteResult(ProfileWriteOutcome.NotFound);
        }

        var protectedProfile = IsProtectedProfile(profileId, profile);
        IReadOnlyList<long> selectedAreaIds;
        if (protectedProfile)
        {
            var allAreas = new List<long>();
            await using var areasCommand = connection.CreateCommand();
            areasCommand.Transaction = transaction;
            areasCommand.CommandText = SelectAllAreaIdsSql;
            await using (var reader = await areasCommand.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    allAreas.Add(Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture));
                }
            }

            selectedAreaIds = allAreas;
        }
        else
        {
            var distinctIds = areaIds.Distinct().OrderBy(id => id).ToArray();
            if (distinctIds.Length > 0)
            {
                await using var countCommand = connection.CreateCommand();
                countCommand.Transaction = transaction;
                var parameterNames = new string[distinctIds.Length];
                for (var index = 0; index < distinctIds.Length; index++)
                {
                    parameterNames[index] = "@area" + index.ToString(CultureInfo.InvariantCulture);
                    countCommand.Parameters.Add(
                        parameterNames[index],
                        MySqlDbType.Int64).Value = distinctIds[index];
                }

                countCommand.CommandText =
                    "SELECT COUNT(*) FROM ca_areas WHERE id_area IN (" +
                    string.Join(", ", parameterNames) +
                    ")";
                var existing = Convert.ToInt64(
                    await countCommand.ExecuteScalarAsync(cancellationToken),
                    CultureInfo.InvariantCulture);
                if (existing != distinctIds.Length)
                {
                    return new ProfileWriteResult(ProfileWriteOutcome.InvalidAreas);
                }
            }

            selectedAreaIds = distinctIds;
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteProfilePermissionsSql;
            deleteCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (selectedAreaIds.Count > 0)
        {
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertPermissionSql;
            var profileParameter = insertCommand.Parameters.Add(
                "@profileId",
                MySqlDbType.Int64);
            profileParameter.Value = profileId;
            var areaParameter = insertCommand.Parameters.Add("@areaId", MySqlDbType.Int64);
            foreach (var areaId in selectedAreaIds)
            {
                areaParameter.Value = areaId;
                await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProfileWriteResult(
            ProfileWriteOutcome.Success,
            profileId.ToString(CultureInfo.InvariantCulture),
            selectedAreaIds.Count,
            protectedProfile);
    }

    internal static bool IsProtectedProfile(long profileId, string description) =>
        profileId == 1
        || string.Equals(description.Trim(), "ADMINISTRADOR", StringComparison.OrdinalIgnoreCase);

    private static async Task<string?> SelectProfileAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        long profileId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SelectProfileForUpdateSql;
        command.Parameters.Add("@profileId", MySqlDbType.Int64).Value = profileId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
    }
}
