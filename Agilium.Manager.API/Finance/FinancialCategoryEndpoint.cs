using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Finance;
using MySqlConnector;

namespace Agilium.Manager.API.Finance;

public sealed record FinancialCategoryWriteRequest(
    string? Name,
    int? Status);

public static class FinancialCategoryEndpoint
{
    public const string CreatePolicy = "CanCreateFinancialCategories";
    public const string CreateTag = "TAG:2096";
    public const string DeletePolicy = "CanDeleteFinancialCategories";
    public const string DeleteTag = "TAG:2097";
    public const string ViewTag = "TAG:2098";
    public const string UpdatePolicy = "CanUpdateFinancialCategories";
    public const string UpdateTag = "TAG:2099";
    public const string ExportTag = "TAG:2100";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumNameLength = 20;

    public static IEndpointRouteBuilder MapFinancialCategoryEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/finance/categories", GetCategoriesAsync)
            .WithName("GetFinancialCategories")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/finance/categories/{categoryId}", GetCategoryByIdAsync)
            .WithName("GetFinancialCategoryById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/finance/categories", CreateCategoryAsync)
            .WithName("CreateFinancialCategory")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/finance/categories/{categoryId}", UpdateCategoryAsync)
            .WithName("UpdateFinancialCategory")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/finance/categories/{categoryId}", DeleteCategoryAsync)
            .WithName("DeleteFinancialCategory")
            .RequireAuthorization(DeletePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetCategoriesAsync(
        HttpContext httpContext,
        IFinancialCategoryRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        var validationErrors = new Dictionary<string, string[]>();
        if (page < 1 || page > MaximumPage)
        {
            validationErrors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validationErrors["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        int? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (int.TryParse(
                    status.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedStatus)
                && parsedStatus is 0 or 1)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be 0 or 1."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new FinancialCategoryQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "list");
        }
    }

    private static async Task<IResult> GetCategoryByIdAsync(
        string categoryId,
        HttpContext httpContext,
        IFinancialCategoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(categoryId, out var parsedCategoryId))
        {
            return InvalidIdentifier("categoryId");
        }

        try
        {
            var detail = await repository.GetByIdAsync(parsedCategoryId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "FINANCIAL_CATEGORY_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreateCategoryAsync(
        FinancialCategoryWriteRequest request,
        HttpContext httpContext,
        IFinancialCategoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateAsync(input, cancellationToken);
            return MapWriteResult(result, created: true, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateCategoryAsync(
        string categoryId,
        FinancialCategoryWriteRequest request,
        HttpContext httpContext,
        IFinancialCategoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(categoryId, out var parsedCategoryId))
        {
            return InvalidIdentifier("categoryId");
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(parsedCategoryId, input, cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteCategoryAsync(
        string categoryId,
        HttpContext httpContext,
        IFinancialCategoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(categoryId, out var parsedCategoryId))
        {
            return InvalidIdentifier("categoryId");
        }

        try
        {
            var result = await repository.DeleteAsync(parsedCategoryId, cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static FinancialCategoryWriteInput? TryBuildInput(
        FinancialCategoryWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            validation["name"] = ["Name is required."];
        }
        else if (name.Length > MaximumNameLength)
        {
            validation["name"] = [$"Name must not exceed {MaximumNameLength} characters."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new FinancialCategoryWriteInput(name, request.Status);
    }

    private static IResult MapWriteResult(
        FinancialCategoryWriteResult result,
        bool created,
        bool deleted) =>
        result.Outcome switch
        {
            FinancialCategoryOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(new { id = result.Id }, statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id }),
            FinancialCategoryOutcome.NotFound => Results.NotFound(
                new { error = "FINANCIAL_CATEGORY_NOT_FOUND" }),
            FinancialCategoryOutcome.InUse => Results.Conflict(
                new { error = "FINANCIAL_CATEGORY_IN_USE" }),
            FinancialCategoryOutcome.Conflict => Results.Conflict(
                new { error = "FINANCIAL_CATEGORY_WRITE_CONFLICT" }),
            _ => Unavailable()
        };

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0;
    }

    private static bool TryReadActor(
        ClaimsPrincipal principal,
        out long userId,
        out long companyId)
    {
        userId = 0;
        companyId = 0;
        var userClaim = principal.FindFirst("sub") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        var companyClaim = principal.FindFirst("company_id");
        return TryParsePositiveId(userClaim?.Value, out userId)
            && TryParsePositiveId(companyClaim?.Value, out companyId);
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidIdentifier(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = ["Identifier must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "FINANCIAL_CATEGORY_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("FinancialCategory").LogError(
            "Financial category {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "FINANCIAL_CATEGORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("FinancialCategory").LogError(
            "Financial category {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "FINANCIAL_CATEGORY_WRITE_CONFLICT" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["value"] = ["Value is too long."]
            });
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "FINANCIAL_CATEGORY_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "FINANCIAL_CATEGORY_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
