using System.Globalization;
using Agilium.Manager.Application.Users;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Users;

public sealed class MySqlUserCompanyAccessRepository : IUserCompanyAccessRepository
{
    internal const string SelectUserSql =
        "SELECT id_usuario, nome FROM ca_usuarios WHERE id_usuario = @userId LIMIT 1";

    internal const string SelectCompaniesSql =
        "SELECT e.IDEMPRESA, e.NMFANTASIA, " +
        "CASE WHEN EXISTS (SELECT 1 FROM emp_auth AS a " +
        "WHERE a.IDEMPRESA = e.IDEMPRESA AND a.IDUSUARIO = @userId) " +
        "THEN 1 ELSE 0 END " +
        "FROM empresa AS e ORDER BY e.NMFANTASIA, e.IDEMPRESA";

    internal const string SelectUserForUpdateSql =
        "SELECT id_usuario, usuario FROM ca_usuarios WHERE id_usuario = @userId LIMIT 1 FOR UPDATE";

    internal const string SelectAllCompanyIdsSql =
        "SELECT IDEMPRESA FROM empresa ORDER BY IDEMPRESA";

    internal const string DeleteUserCompaniesSql =
        "DELETE FROM emp_auth WHERE IDUSUARIO = @userId";

    internal const string InsertUserCompanySql =
        "INSERT INTO emp_auth (IDUSUARIO, IDEMPRESA) VALUES (@userId, @companyId)";

    internal const string CompanyCountSqlPrefix =
        "SELECT COUNT(*) FROM empresa WHERE IDEMPRESA IN (";

    private readonly string _connectionString;

    public MySqlUserCompanyAccessRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<UserCompanyAccess?> GetAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var userCommand = connection.CreateCommand();
        userCommand.CommandText = SelectUserSql;
        userCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;

        string displayName;
        await using (var userReader = await userCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await userReader.ReadAsync(cancellationToken))
            {
                return null;
            }

            displayName = userReader.IsDBNull(1) ? string.Empty : userReader.GetString(1);
        }

        await using var companiesCommand = connection.CreateCommand();
        companiesCommand.CommandText = SelectCompaniesSql;
        companiesCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;

        var companies = new List<CompanyAccessEntry>();
        await using var reader = await companiesCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var companyId = Convert.ToInt64(
                reader.GetValue(0),
                CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            var authorized = Convert.ToInt32(
                reader.GetValue(2),
                CultureInfo.InvariantCulture) == 1;

            companies.Add(new CompanyAccessEntry(companyId, name, authorized));
        }

        return new UserCompanyAccess(
            userId.ToString(CultureInfo.InvariantCulture),
            displayName,
            companies);
    }

    public async Task<UserCompanyWriteResult> ReplaceCompaniesAsync(
        long userId,
        IReadOnlyCollection<long> companyIds,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        string? userName;
        await using (var userCommand = connection.CreateCommand())
        {
            userCommand.Transaction = transaction;
            userCommand.CommandText = SelectUserForUpdateSql;
            userCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            await using var reader = await userCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new UserCompanyWriteResult(UserCompanyWriteOutcome.NotFound);
            }

            userName = reader.IsDBNull(1) ? null : reader.GetString(1);
        }

        var allCompanies = IsAdministratorLogin(userName);
        IReadOnlyList<long> selectedIds;
        if (allCompanies)
        {
            var ids = new List<long>();
            await using (var companiesCommand = connection.CreateCommand())
            {
                companiesCommand.Transaction = transaction;
                companiesCommand.CommandText = SelectAllCompanyIdsSql;
                await using var reader = await companiesCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    ids.Add(Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture));
                }
            }

            selectedIds = ids;
        }
        else
        {
            var distinctIds = companyIds.Distinct().OrderBy(id => id).ToArray();
            if (distinctIds.Length > 0)
            {
                await using var countCommand = connection.CreateCommand();
                countCommand.Transaction = transaction;
                var parameterNames = new string[distinctIds.Length];
                for (var index = 0; index < distinctIds.Length; index++)
                {
                    parameterNames[index] = "@company" + index.ToString(CultureInfo.InvariantCulture);
                    countCommand.Parameters.Add(
                        parameterNames[index],
                        MySqlDbType.Int64).Value = distinctIds[index];
                }

                countCommand.CommandText =
                    CompanyCountSqlPrefix + string.Join(", ", parameterNames) + ")";
                var existing = Convert.ToInt64(
                    await countCommand.ExecuteScalarAsync(cancellationToken),
                    CultureInfo.InvariantCulture);
                if (existing != distinctIds.Length)
                {
                    return new UserCompanyWriteResult(UserCompanyWriteOutcome.InvalidCompanies);
                }
            }

            selectedIds = distinctIds;
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteUserCompaniesSql;
            deleteCommand.Parameters.Add("@userId", MySqlDbType.Int64).Value = userId;
            await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        if (selectedIds.Count > 0)
        {
            await using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertUserCompanySql;
            var userParameter = insertCommand.Parameters.Add("@userId", MySqlDbType.Int64);
            userParameter.Value = userId;
            var companyParameter = insertCommand.Parameters.Add("@companyId", MySqlDbType.Int64);
            foreach (var companyId in selectedIds)
            {
                companyParameter.Value = companyId;
                await insertCommand.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new UserCompanyWriteResult(
            UserCompanyWriteOutcome.Success,
            userId.ToString(CultureInfo.InvariantCulture),
            selectedIds.Count,
            allCompanies);
    }

    internal static bool IsAdministratorLogin(string? userName) =>
        string.Equals(userName?.Trim(), "ADMIN", StringComparison.OrdinalIgnoreCase);
}
