using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Help;
using MySqlConnector;

namespace Agilium.Manager.API.Help;

public static class HelpEndpoint
{
    public const int MaximumSearchLength = HelpSearchRules.MaximumSearchLength;

    public static IEndpointRouteBuilder MapHelpEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/help", GetListAsync)
            .WithName("GetHelpArticles")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/help/{articleId:long}", GetByIdAsync)
            .WithName("GetHelpArticle")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetListAsync(
        IHelpRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalizedSearch?.Length > MaximumSearchLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["search"] = [$"Search must not exceed {MaximumSearchLength} characters."]
            });
        }

        try
        {
            var items = await repository.GetListAsync(normalizedSearch, cancellationToken);
            return Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory);
        }
    }

    private static async Task<IResult> GetByIdAsync(
        long articleId,
        IHelpRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (articleId <= 0)
        {
            return Results.NotFound(new { error = "HELP_ARTICLE_NOT_FOUND" });
        }

        try
        {
            var article = await repository.GetByIdAsync(articleId, cancellationToken);
            return article is null
                ? Results.NotFound(new { error = "HELP_ARTICLE_NOT_FOUND" })
                : Results.Ok(article);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory);
        }
    }

    private static IResult Unavailable(MySqlException exception, ILoggerFactory loggerFactory)
    {
        loggerFactory.CreateLogger("Help").LogError(
            "Help query failed with MySQL error {ErrorNumber}.",
            exception.Number);
        return Results.Json(
            new { error = "HELP_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
