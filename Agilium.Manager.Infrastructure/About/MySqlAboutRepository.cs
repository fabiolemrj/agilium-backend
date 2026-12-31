using Agilium.Manager.Application.About;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.About;

public sealed class MySqlAboutRepository : IAboutRepository
{
    internal const string SelectCompanyNameSql =
        "SELECT COALESCE(NULLIF(NMFANTASIA, ''), NMRZSOCIAL) FROM empresa WHERE IDEMPRESA = @companyId";

    internal const string SelectLicenseCountSql =
        "SELECT COUNT(*) FROM licenca WHERE IDEMPRESA = @companyId";

    internal const string SelectPdvCountSql =
        "SELECT COUNT(*) FROM pdv WHERE IDEMPRESA = @companyId";

    private readonly string _connectionString;

    public MySqlAboutRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<AboutRepositoryData> GetAsync(long companyId, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var companyName = await SelectScalarStringAsync(
            connection,
            SelectCompanyNameSql,
            companyId,
            cancellationToken);
        var licenseCount = await SelectCountAsync(
            connection,
            SelectLicenseCountSql,
            companyId,
            cancellationToken);
        var pdvCount = await SelectCountAsync(
            connection,
            SelectPdvCountSql,
            companyId,
            cancellationToken);

        return new AboutRepositoryData(licenseCount > 0, pdvCount, companyName);
    }

    private static async Task<string?> SelectScalarStringAsync(
        MySqlConnection connection,
        string sql,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull ? null : Convert.ToString(result);
    }

    private static async Task<int> SelectCountAsync(
        MySqlConnection connection,
        string sql,
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add("@companyId", MySqlDbType.Int64).Value = companyId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }
}
