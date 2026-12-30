using System.Globalization;
using Agilium.Manager.Application.Units;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Units;

public sealed class MySqlUnitRepository : IUnitRepository
{
    internal const string SelectPageSql =
        "SELECT u.IDUNIDADE, u.NMSIGLA, u.DSSIGLA, u.STATIVO FROM unidade AS u " +
        "WHERE (@pattern IS NULL OR u.NMSIGLA LIKE @pattern OR u.DSSIGLA LIKE @pattern) " +
        "AND (@status IS NULL OR u.STATIVO = @status) " +
        "ORDER BY u.NMSIGLA " +
        "LIMIT @pageSize OFFSET @offset";

    internal const string CountSql =
        "SELECT COUNT(*) FROM unidade AS u " +
        "WHERE (@pattern IS NULL OR u.NMSIGLA LIKE @pattern OR u.DSSIGLA LIKE @pattern) " +
        "AND (@status IS NULL OR u.STATIVO = @status)";

    internal const string SelectByIdSql =
        "SELECT IDUNIDADE, NMSIGLA, DSSIGLA, STATIVO FROM unidade " +
        "WHERE IDUNIDADE = @unitId LIMIT 1";

    internal const string SelectStatusForUpdateSql =
        "SELECT STATIVO FROM unidade WHERE IDUNIDADE = @unitId LIMIT 1 FOR UPDATE";

    internal const string SelectSiglaForUpdateSql =
        "SELECT NMSIGLA FROM unidade WHERE IDUNIDADE = @unitId LIMIT 1 FOR UPDATE";

    internal const string SiglaInUseSql =
        "SELECT COUNT(*) FROM unidade WHERE UPPER(NMSIGLA) = @sigla AND IDUNIDADE <> @unitId";

    internal const string UnitInUseSql =
        "SELECT COUNT(*) FROM produto WHERE UNCOMPRA = @sigla OR UNVENDA = @sigla";

    internal const string InsertSql =
        "INSERT INTO unidade (IDUNIDADE, NMSIGLA, DSSIGLA, STATIVO) " +
        "VALUES (@id, @sigla, @description, @status)";

    internal const string UpdateSql =
        "UPDATE unidade SET NMSIGLA = @sigla, DSSIGLA = @description, STATIVO = @status " +
        "WHERE IDUNIDADE = @unitId";

    internal const string DeleteSql = "DELETE FROM unidade WHERE IDUNIDADE = @unitId";

    internal const string SelectUuidShortSql = "SELECT UUID_SHORT()";

    internal const int DefaultActiveStatus = 1;

    private readonly string _connectionString;

    public MySqlUnitRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<UnitPage> GetPageAsync(UnitQuery query, CancellationToken cancellationToken)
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

        var items = new List<UnitListItem>(query.PageSize);
        await using var reader = await pageCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new UnitListItem(
                ReadInt64AsString(reader, 0),
                ReadString(reader, 1) ?? string.Empty,
                ReadString(reader, 2) ?? string.Empty,
                ReadInt32(reader, 3)));
        }

        return new UnitPage(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<UnitDetail?> GetByIdAsync(long unitId, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@unitId", MySqlDbType.Int64).Value = unitId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new UnitDetail(
            ReadInt64AsString(reader, 0),
            ReadString(reader, 1) ?? string.Empty,
            ReadString(reader, 2) ?? string.Empty,
            ReadInt32(reader, 3));
    }

    public async Task<UnitWriteResult> CreateAsync(
        UnitWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (await SiglaInUseAsync(connection, transaction, input.Sigla, 0, cancellationToken))
        {
            return new UnitWriteResult(UnitWriteOutcome.SiglaInUse);
        }

        var unitId = await NextUuidAsync(connection, transaction, cancellationToken);
        await using (var insertCommand = connection.CreateCommand())
        {
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = InsertSql;
            insertCommand.Parameters.Add("@id", MySqlDbType.Int64).Value = unitId;
            insertCommand.Parameters.Add("@sigla", MySqlDbType.VarChar).Value = input.Sigla;
            insertCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                input.Description;
            insertCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? DefaultActiveStatus;
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new UnitWriteResult(
            UnitWriteOutcome.Success,
            unitId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<UnitWriteResult> UpdateAsync(
        long unitId,
        UnitWriteInput input,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int existingStatus;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectStatusForUpdateSql;
            existingCommand.Parameters.Add("@unitId", MySqlDbType.Int64).Value = unitId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new UnitWriteResult(UnitWriteOutcome.NotFound);
            }

            existingStatus = reader.IsDBNull(0)
                ? DefaultActiveStatus
                : Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
        }

        if (await SiglaInUseAsync(connection, transaction, input.Sigla, unitId, cancellationToken))
        {
            return new UnitWriteResult(UnitWriteOutcome.SiglaInUse);
        }

        await using (var updateCommand = connection.CreateCommand())
        {
            updateCommand.Transaction = transaction;
            updateCommand.CommandText = UpdateSql;
            updateCommand.Parameters.Add("@unitId", MySqlDbType.Int64).Value = unitId;
            updateCommand.Parameters.Add("@sigla", MySqlDbType.VarChar).Value = input.Sigla;
            updateCommand.Parameters.Add("@description", MySqlDbType.VarChar).Value =
                input.Description;
            updateCommand.Parameters.Add("@status", MySqlDbType.Int32).Value =
                input.Status ?? existingStatus;
            await updateCommand.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new UnitWriteResult(
            UnitWriteOutcome.Success,
            unitId.ToString(CultureInfo.InvariantCulture));
    }

    public async Task<UnitWriteResult> DeleteAsync(long unitId, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        string? sigla;
        await using (var existingCommand = connection.CreateCommand())
        {
            existingCommand.Transaction = transaction;
            existingCommand.CommandText = SelectSiglaForUpdateSql;
            existingCommand.Parameters.Add("@unitId", MySqlDbType.Int64).Value = unitId;
            await using var reader = await existingCommand.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return new UnitWriteResult(UnitWriteOutcome.NotFound);
            }

            sigla = ReadString(reader, 0);
        }

        if (sigla is not null
            && await UnitInUseAsync(connection, transaction, sigla, cancellationToken))
        {
            return new UnitWriteResult(UnitWriteOutcome.InUse);
        }

        await using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = DeleteSql;
            deleteCommand.Parameters.Add("@unitId", MySqlDbType.Int64).Value = unitId;
            var affected = await deleteCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected == 0)
            {
                return new UnitWriteResult(UnitWriteOutcome.NotFound);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new UnitWriteResult(
            UnitWriteOutcome.Success,
            unitId.ToString(CultureInfo.InvariantCulture));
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

    internal static string NormalizeSigla(string sigla) => sigla.Trim().ToUpperInvariant();

    private static void AddFilterParameters(
        MySqlCommand command,
        string? pattern,
        UnitQuery query)
    {
        command.Parameters.Add("@pattern", MySqlDbType.VarChar).Value =
            pattern is null ? DBNull.Value : pattern;
        command.Parameters.Add("@status", MySqlDbType.Int32).Value =
            query.Status is null ? DBNull.Value : query.Status.Value;
    }

    private static async Task<bool> SiglaInUseAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sigla,
        long unitId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = SiglaInUseSql;
        command.Parameters.Add("@sigla", MySqlDbType.VarChar).Value = sigla;
        command.Parameters.Add("@unitId", MySqlDbType.Int64).Value = unitId;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
    }

    private static async Task<bool> UnitInUseAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        string sigla,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = UnitInUseSql;
        command.Parameters.Add("@sigla", MySqlDbType.VarChar).Value = sigla;
        var count = Convert.ToInt64(
            await command.ExecuteScalarAsync(cancellationToken),
            CultureInfo.InvariantCulture);
        return count > 0;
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

    private static string ReadInt64AsString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture)
                .ToString(CultureInfo.InvariantCulture);

    private static string? ReadString(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static int ReadInt32(MySqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal)
            ? 0
            : Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
}
