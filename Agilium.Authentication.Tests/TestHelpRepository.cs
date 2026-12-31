using Agilium.Manager.Application.Help;

namespace Agilium.Authentication.Tests;

internal sealed class TestHelpRepository : IHelpRepository
{
    private sealed record Article(
        long Id,
        string Title,
        string Keywords,
        string Content);

    private readonly List<Article> _articles = [];
    private readonly Lock _gate = new();

    public TestHelpRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _articles.Clear();
            _articles.AddRange(
            [
                new Article(
                    1,
                    "Listagem - Filtros",
                    "listagem;filtrar;filtro;filtros;lista;base;",
                    "Como filtrar as listagens do sistema."),
                new Article(
                    2,
                    "Listagem - Exportar para Excel",
                    "excel;base;exportar;gerar;",
                    "Como exportar a listagem para o Excel."),
                new Article(
                    3,
                    "Usuários - Alterar Senha",
                    "senha;usuário;alterar;reiniciar;esqueci;esqueceu;base;",
                    "Como alterar a senha do usuário."),
                new Article(
                    4,
                    "Perfis - Permissões",
                    "perfis;perfil;base;permissão;permissões;alterar;dados;",
                    "Como configurar as permissões do perfil.")
            ]);
        }
    }

    public Task<IReadOnlyList<HelpArticleSummary>> GetListAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var terms = HelpSearchRules.SplitTerms(search);
            if (!string.IsNullOrWhiteSpace(search) && terms.Length == 0)
            {
                return Task.FromResult<IReadOnlyList<HelpArticleSummary>>([]);
            }

            IEnumerable<Article> query = _articles;
            if (terms.Length > 0)
            {
                query = query.Where(article => terms.Any(term =>
                    article.Keywords.Contains(term + ";", StringComparison.OrdinalIgnoreCase)));
            }

            var items = query
                .OrderBy(article => article.Title, StringComparer.Ordinal)
                .ThenBy(article => article.Id)
                .Select(article => new HelpArticleSummary(article.Id, article.Title, article.Keywords))
                .ToList();
            return Task.FromResult<IReadOnlyList<HelpArticleSummary>>(items);
        }
    }

    public Task<HelpArticle?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var article = _articles.FirstOrDefault(item => item.Id == id);
            return Task.FromResult(article is null
                ? null
                : new HelpArticle(article.Id, article.Title, article.Keywords, article.Content));
        }
    }
}
