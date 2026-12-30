using System.Globalization;
using Agilium.Manager.Application.Users;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Users;

public sealed class MySqlUserDirectoryRepository : IUserDirectoryRepository
{
    internal const string SelectPageSql =
        "SELECT u.id_usuario, u.nome, u.usuario, u.email, p.descricao, u.ativo, u.id_perfil " +
        "FROM ca_usuarios AS u " +
        "LEFT JOIN ca_perfis AS p ON p.id_perfil = u.id_perfil " +
        "WHERE (@pattern IS NULL OR u.nome LIKE @pattern " +
        "OR u.usuario LIKE @pattern OR u.email LIKE @pattern) " +
        "AND (@active IS NULL OR (@active = 1 AND u.ativo = 'S') " +
        "OR (@active = 0 AND (u.ativo IS NULL OR u.ativo <> 'S'))) " +
        "AND (@profileId IS NULL OR u.id_perfil = @profileId) " +
        "ORDER BY u.nome, u.id_usuario " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM ca_usuarios AS u " +
        "WHERE (@pattern IS NULL OR u.nome LIKE @pattern " +
        "OR u.usuario LIKE @pattern OR u.email LIKE @pattern) " +
        "AND (@active IS NULL OR (@active = 1 AND u.ativo = 'S') " +
        "OR (@active = 0 AND (u.ativo IS NULL OR u.ativo <> 'S'))) " +
        "AND (@profileId IS NULL OR u.id_perfil = @profileId)";

    internal const string SelectByIdSql =
        "SELECT u.id_usuario, u.nome, u.usuario, u.email, p.descricao, u.ativo, u.id_perfil " +
        "FROM ca_usuarios AS u " +
        "LEFT JOIN ca_perfis AS p ON p.id_perfil = u.id_perfil " +
        "WHERE u.id_usuario = @userId " +
        "LIMIT 1";

    internal const string UserExistsSql =
        "SELECT COUNT(*) FROM ca_usuarios WHERE id_usuario = @userId";

    internal const string ProfileExistsSql =
        "SELECT COUNT(*) FROM ca_perfis WHERE id_perfil = @profileId";

    internal const string UserNameInUseSql =
        "SELECT COUNT(*) FROM ca_usuarios WHERE usuario = @userName AND id_usuario <> @userId";

    internal const string UpdateSql =
        "UPDATE ca_usuarios SET nome = @displayName, usuario = @userName, email = @email, " +
        "id_perfil = @profileId WHERE id_usuario = @userId";

    internal const string SetActiveSql =
        "UPDATE ca_usuarios SET ativo = @active WHERE id_usuario = @userId";

    private readonly string _connectionString;

    public MySqlUserDirectoryRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<UserDirectoryPage> GetPageAsync(
        UserDirectoryQuery query,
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

        var items = new List<UserDirectoryEntry>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadEntry(reader));
        }

        return new UserDirectoryPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<UserDirectoryEntry?> GetByIdAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadEntry(reader) : null;
    }

    public async Task<UserWriteResult> UpdateAsync(
        long userId,
        UserUpdateInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        if (await ScalarCountAsync(connection, UserExistsSql, "@userId", userId, cancellationToken) == 0)
        {
            return new UserWriteResult(UserWriteOutcome.NotFound, null);
        }

        if (await ScalarCountAsync(connection, ProfileExistsSql, "@profileId", input.ProfileId, cancellationToken) == 0)
        {
            return new UserWriteResult(UserWriteOutcome.InvalidProfile, null);
        }

        await using (var duplicateCommand = connection.CreateCommand())
        {
            duplicateCommand.CommandText = UserNameInUseSql;
            duplicateCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = input.UserName;
            duplicateCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            var duplicates = Convert.ToInt64(
                await duplicateCommand.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (duplicates > 0)
            {
                return new UserWriteResult(UserWriteOutcome.DuplicateUserName, null);
            }
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.CommandText = UpdateSql;
            updateCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            updateCommand.Parameters.Add("@displayName", MySqlDbType.VarChar).Value = input.DisplayName;
            updateCommand.Parameters.Add("@userName", MySqlDbType.VarChar).Value = input.UserName;
            updateCommand.Parameters.Add("@email", MySqlDbType.VarChar).Value =
                input.Email is null ? DBNull.Value : input.Email;
            updateCommand.Parameters.Add("@profileId", MySqlDbType.Int64).Value = input.ProfileId;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        return new UserWriteResult(
            UserWriteOutcome.Success,
            userId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<UserWriteResult> SetActiveAsync(
        long userId,
        bool active,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        if (await ScalarCountAsync(connection, UserExistsSql, "@userId", userId, cancellationToken) == 0)
        {
            return new UserWriteResult(UserWriteOutcome.NotFound, null);
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.CommandText = SetActiveSql;
            updateCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            updateCommand.Parameters.Add("@active", MySqlDbType.VarChar).Value = active ? "S" : "N";
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        return new UserWriteResult(
            UserWriteOutcome.Success,
            userId.ToString(CultureInfo.InvariantCulture),
            active);
    }

    private static async Task<long> ScalarCountAsync(
        MySqlConnection connection,
        string sql,
        string parameterName,
        long value,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add(parameterName, MySqlDbType.Int64).Value = value;
        return Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
    }

    private static UserDirectoryEntry ReadEntry(MySqlDataReader reader)
    {
        var userId = reader.GetInt64(0).ToString(CultureInfo.InvariantCulture);
        var displayName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
        var userName = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
        var email = reader.IsDBNull(3) ? null : reader.GetString(3);
        var profileName = reader.IsDBNull(4) ? null : reader.GetString(4);
        var active = IsActiveStatus(reader.IsDBNull(5) ? null : reader.GetString(5));
        var profileId = reader.IsDBNull(6)
            ? null
            : Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

        return new UserDirectoryEntry(
            userId,
            displayName,
            userName,
            email,
            profileName,
            active,
            profileId);
    }

    private static void AddFilterParameters(
        MySqlCommand command,
        string? pattern,
        UserDirectoryQuery query)
    {
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@active", MySqlDbType.Int32).Value =
            query.Active is null ? DBNull.Value : (query.Active.Value ? 1 : 0);
        command.Parameters.Add("@profileId", MySqlDbType.Int64).Value =
            query.ProfileId is null ? DBNull.Value : query.ProfileId.Value;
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

    internal static bool IsActiveStatus(string? value) =>
        string.Equals(value, "S", StringComparison.OrdinalIgnoreCase);
}
