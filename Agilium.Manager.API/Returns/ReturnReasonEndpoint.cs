using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Returns;
using MySqlConnector;

namespace Agilium.Manager.API.Returns;

public sealed record ReturnReasonWriteRequest(
    string? Name,
    int? Status);

public static class ReturnReasonEndpoint
{
    public const string CreatePolicy = "CanCreateReturnReasons";
    public const string CreateTag = "TAG:2151";
    public const string UpdatePolicy = "CanUpdateReturnReasons";
    public const string UpdateTag = "TAG:2154";
    public const string DeletePolicy = "CanDeleteReturnReasons";
    public const string DeleteTag = "TAG:2152";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumNameLength = 50;

    public static IEndpointRouteBuilder MapReturnReasonEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/returns/reasons", GetReasonsAsync)
            .WithName("GetReturnReasons")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/reasons/{reasonId}", GetReasonByIdAsync)
            .WithName("GetReturnReasonById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/returns/reasons", CreateReasonAsync)
            .WithName("CreateReturnReason")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/returns/reasons/{reasonId}", UpdateReasonAsync)
            .WithName("UpdateReturnReason")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/returns/reasons/{reasonId}", DeleteReasonAsync)
            .WithName("DeleteReturnReason")
            .RequireAuthorization(DeletePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetReasonsAsync(
        HttpContext httpContext,
        IReturnReasonRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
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
            var query = new ReturnReasonQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "list");
        }
    }

    private static async Task<IResult> GetReasonByIdAsync(
        string reasonId,
        HttpContext httpContext,
        IReturnReasonRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(reasonId, out var parsedReasonId))
        {
            return InvalidIdentifier("reasonId");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedReasonId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "RETURN_REASON_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreateReasonAsync(
        ReturnReasonWriteRequest request,
        HttpContext httpContext,
        IReturnReasonRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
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
            var result = await repository.CreateAsync(companyId, input, cancellationToken);
            return MapWriteResult(result, created: true, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateReasonAsync(
        string reasonId,
        ReturnReasonWriteRequest request,
        HttpContext httpContext,
        IReturnReasonRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(reasonId, out var parsedReasonId))
        {
            return InvalidIdentifier("reasonId");
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(
                companyId,
                parsedReasonId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteReasonAsync(
        string reasonId,
        HttpContext httpContext,
        IReturnReasonRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(reasonId, out var parsedReasonId))
        {
            return InvalidIdentifier("reasonId");
        }

        try
        {
            var result = await repository.DeleteAsync(
                companyId,
                parsedReasonId,
                cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static ReturnReasonWriteInput? TryBuildInput(
        ReturnReasonWriteRequest request,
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

        return new ReturnReasonWriteInput(name, request.Status);
    }

    private static IResult MapWriteResult(
        ReturnReasonWriteResult result,
        bool created,
        bool deleted) =>
        result.Outcome switch
        {
            ReturnReasonOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(new { id = result.Id }, statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id }),
            ReturnReasonOutcome.NotFound => Results.NotFound(
                new { error = "RETURN_REASON_NOT_FOUND" }),
            ReturnReasonOutcome.InUse => Results.Conflict(new { error = "RETURN_REASON_IN_USE" }),
            ReturnReasonOutcome.Conflict => Results.Conflict(
                new { error = "RETURN_REASON_WRITE_CONFLICT" }),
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
            new { error = "RETURN_REASON_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ReturnReason").LogError(
            "Return reason {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "RETURN_REASON_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ReturnReason").LogError(
            "Return reason {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "RETURN_REASON_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "RETURN_REASON_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "RETURN_REASON_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
