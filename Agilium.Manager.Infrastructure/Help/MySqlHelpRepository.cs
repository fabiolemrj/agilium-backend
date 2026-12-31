using System.Text;
using Agilium.Manager.Application.Help;
using MySqlConnector;

namespace Agilium.Manager.Infrastructure.Help;

public sealed class MySqlHelpRepository : IHelpRepository
{
    internal const string SelectListSql =
        "SELECT idajuda, titulo, palavras_chave FROM ajuda ORDER BY titulo, idajuda";

    internal const string SelectByIdSql =
        "SELECT idajuda, titulo, palavras_chave, conteudo FROM ajuda WHERE idajuda = @id";

    private readonly string _connectionString;

    public MySqlHelpRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "A configured legacy MySQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<IReadOnlyList<HelpArticleSummary>> GetListAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        var terms = HelpSearchRules.SplitTerms(search);
        if (!string.IsNullOrWhiteSpace(search) && terms.Length == 0)
        {
            return [];
        }

        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        if (terms.Length == 0)
        {
            command.CommandText = SelectListSql;
        }
        else
        {
            var builder = new StringBuilder(
                "SELECT idajuda, titulo, palavras_chave FROM ajuda WHERE ");
            for (var index = 0; index < terms.Length; index++)
            {
                if (index > 0)
                {
                    builder.Append(" OR ");
                }

                builder.Append($"palavras_chave LIKE @term{index}");
                command.Parameters.Add($"@term{index}", MySqlDbType.VarChar).Value =
                    $"%{terms[index]}%;";
            }

            builder.Append(" ORDER BY titulo, idajuda");
            command.CommandText = builder.ToString();
        }

        var items = new List<HelpArticleSummary>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new HelpArticleSummary(
                reader.GetInt64(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2)));
        }

        return items;
    }

    public async Task<HelpArticle?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = SelectByIdSql;
        command.Parameters.Add("@id", MySqlDbType.Int64).Value = id;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var content = reader.IsDBNull(3)
            ? string.Empty
            : RtfTextConverter.Convert(reader.GetFieldValue<byte[]>(3));

        return new HelpArticle(
            reader.GetInt64(0),
            reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            content);
    }
}
