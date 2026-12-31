namespace Agilium.Manager.Application.Help;

public static class HelpSearchRules
{
    public const int MaximumSearchLength = 100;

    public static readonly string[] StopWords = ["de", "do", "dos", "da", "das"];

    public static string[] SplitTerms(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return [];
        }

        return search
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(term => !StopWords.Contains(term, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}

public sealed record HelpArticleSummary(long Id, string Title, string? Keywords);

public sealed record HelpArticle(long Id, string Title, string? Keywords, string Content);

public interface IHelpRepository
{
    Task<IReadOnlyList<HelpArticleSummary>> GetListAsync(
        string? search,
        CancellationToken cancellationToken);

    Task<HelpArticle?> GetByIdAsync(long id, CancellationToken cancellationToken);
}
