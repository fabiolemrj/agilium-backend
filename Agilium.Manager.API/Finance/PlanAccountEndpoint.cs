using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Finance;
using MySqlConnector;

namespace Agilium.Manager.API.Finance;

public sealed record PlanAccountWriteRequest(
    string? ParentId,
    string? Code,
    string? Name,
    int? Type,
    int? Status);

public static class PlanAccountEndpoint
{
    public const string CreatePolicy = "CanCreatePlanAccounts";
    public const string CreateTag = "TAG:2074";
    public const string DeletePolicy = "CanDeletePlanAccounts";
    public const string DeleteTag = "TAG:2075";
    public const string ViewTag = "TAG:2076";
    public const string UpdatePolicy = "CanUpdatePlanAccounts";
    public const string UpdateTag = "TAG:2077";
    public const string RefreshBalancePolicy = "CanRefreshPlanAccountBalance";
    public const string RefreshBalanceTag = "TAG:2078";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumNameLength = 50;
    public const int MaximumCodeLength = 20;

    public static IEndpointRouteBuilder MapPlanAccountEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/plan-accounts", GetPageAsync)
            .WithName("GetPlanAccounts")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/plan-accounts/tree", GetTreeAsync)
            .WithName("GetPlanAccountTree")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/plan-accounts/{accountId:long}", GetByIdAsync)
            .WithName("GetPlanAccountById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/plan-accounts/{accountId:long}/movements", GetMovementsAsync)
            .WithName("GetPlanAccountMovements")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/plan-accounts", CreateAsync)
            .WithName("CreatePlanAccount")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/plan-accounts/{accountId:long}", UpdateAsync)
            .WithName("UpdatePlanAccount")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/plan-accounts/{accountId:long}", DeleteAsync)
            .WithName("DeletePlanAccount")
            .RequireAuthorization(DeletePolicy);
        endpoints.MapPost("/api/v1/plan-accounts/{accountId:long}/refresh-balance", RefreshBalanceAsync)
            .WithName("RefreshPlanAccountBalance")
            .RequireAuthorization(RefreshBalancePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetPageAsync(
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? type,
        string? parentId,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var validationErrors = ValidatePaging(page, pageSize);
        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        var statusFilter = ParseOptionalInt(status, "status", 0, 1, validationErrors);
        var typeFilter = ParseOptionalInt(type, "type", 1, 2, validationErrors);
        long? parentFilter = null;
        if (!string.IsNullOrWhiteSpace(parentId))
        {
            if (long.TryParse(
                    parentId.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedParentId)
                && parsedParentId > 0)
            {
                parentFilter = parsedParentId;
            }
            else
            {
                validationErrors["parentId"] = ["Parent identifier must be a positive integer."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new PlanAccountQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                typeFilter,
                parentFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "list");
        }
    }

    private static async Task<IResult> GetTreeAsync(
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        string? status,
        bool selectableOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var validationErrors = new Dictionary<string, string[]>();
        var statusFilter = ParseOptionalInt(status, "status", 0, 1, validationErrors);
        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var items = await repository.GetTreeAsync(
                companyId,
                statusFilter,
                selectableOnly,
                cancellationToken);
            return Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "tree");
        }
    }

    private static async Task<IResult> GetByIdAsync(
        long accountId,
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (accountId <= 0)
        {
            return InvalidIdentifier("accountId");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, accountId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "PLAN_ACCOUNT_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetMovementsAsync(
        long accountId,
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        string? from,
        string? to,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (accountId <= 0)
        {
            return InvalidIdentifier("accountId");
        }

        var validationErrors = ValidatePaging(page, pageSize);
        var fromDate = ParseOptionalDate(from, "from", validationErrors);
        var toDate = ParseOptionalDate(to, "to", validationErrors);
        if (fromDate is not null && toDate is not null && fromDate > toDate)
        {
            validationErrors["from"] = ["Start date must not be after end date."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new PlanAccountMovementsQuery(fromDate, toDate, page, pageSize);
            var result = await repository.GetMovementsAsync(
                companyId,
                accountId,
                query,
                cancellationToken);
            return result is null
                ? Results.NotFound(new { error = "PLAN_ACCOUNT_NOT_FOUND" })
                : Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "movements");
        }
    }

    private static async Task<IResult> CreateAsync(
        PlanAccountWriteRequest request,
        HttpContext httpContext,
        IPlanAccountRepository repository,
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

    private static async Task<IResult> UpdateAsync(
        long accountId,
        PlanAccountWriteRequest request,
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (accountId <= 0)
        {
            return InvalidIdentifier("accountId");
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
                accountId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteAsync(
        long accountId,
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (accountId <= 0)
        {
            return InvalidIdentifier("accountId");
        }

        try
        {
            var result = await repository.DeleteAsync(companyId, accountId, cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    private static async Task<IResult> RefreshBalanceAsync(
        long accountId,
        HttpContext httpContext,
        IPlanAccountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (accountId <= 0)
        {
            return InvalidIdentifier("accountId");
        }

        try
        {
            var result = await repository.RefreshBalanceAsync(companyId, accountId, cancellationToken);
            return result.Outcome switch
            {
                PlanAccountOutcome.Success => Results.Ok(
                    new { updatedAccounts = result.UpdatedAccounts }),
                PlanAccountOutcome.NotFound => Results.NotFound(
                    new { error = "PLAN_ACCOUNT_NOT_FOUND" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "refresh-balance");
        }
    }

    internal static PlanAccountWriteInput? TryBuildInput(
        PlanAccountWriteRequest request,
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

        string? parentId = null;
        if (!string.IsNullOrWhiteSpace(request.ParentId))
        {
            if (long.TryParse(
                    request.ParentId.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedParentId)
                && parsedParentId > 0)
            {
                parentId = parsedParentId.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                validation["parentId"] = ["Parent identifier must be a positive integer."];
            }
        }

        string? code = null;
        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            code = request.Code.Trim();
            if (code.Length > MaximumCodeLength)
            {
                validation["code"] = [$"Code must not exceed {MaximumCodeLength} characters."];
            }
        }

        if (request.Type is not (null or 1 or 2))
        {
            validation["type"] = ["Type must be 1 (debit) or 2 (credit)."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new PlanAccountWriteInput(parentId, code, name, request.Type, request.Status);
    }

    internal static Dictionary<string, string[]> ValidatePaging(int page, int pageSize)
    {
        var errors = new Dictionary<string, string[]>();
        if (page < 1 || page > MaximumPage)
        {
            errors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            errors["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        return errors;
    }

    private static int? ParseOptionalInt(
        string? value,
        string field,
        int minimum,
        int maximum,
        Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (int.TryParse(
                value.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsed)
            && parsed >= minimum
            && parsed <= maximum)
        {
            return parsed;
        }

        errors[field] = [$"{field} must be between {minimum} and {maximum}."];
        return null;
    }

    private static DateOnly? ParseOptionalDate(
        string? value,
        string field,
        Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return parsed;
        }

        errors[field] = ["Date must use the yyyy-MM-dd format."];
        return null;
    }

    private static IResult MapWriteResult(
        PlanAccountWriteResult result,
        bool created,
        bool deleted) =>
        result.Outcome switch
        {
            PlanAccountOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(
                        new { id = result.Id, code = result.Code },
                        statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id, code = result.Code }),
            PlanAccountOutcome.NotFound => Results.NotFound(
                new { error = "PLAN_ACCOUNT_NOT_FOUND" }),
            PlanAccountOutcome.ParentNotFound => Results.BadRequest(
                new { error = "PLAN_ACCOUNT_PARENT_NOT_FOUND" }),
            PlanAccountOutcome.ParentNotActive => Results.BadRequest(
                new { error = "PLAN_ACCOUNT_PARENT_INACTIVE" }),
            PlanAccountOutcome.InvalidParent => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["parentId"] = ["Parent account is invalid."]
                }),
            PlanAccountOutcome.InvalidType => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["type"] = ["Type is inherited from the parent account and cannot be changed."]
                }),
            PlanAccountOutcome.InvalidCode => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["code"] = ["Code must contain only digits and dots and match the parent hierarchy."]
                }),
            PlanAccountOutcome.CodeInUse => Results.Conflict(
                new { error = "PLAN_ACCOUNT_CODE_IN_USE" }),
            PlanAccountOutcome.HasChildren => Results.Conflict(
                new { error = "PLAN_ACCOUNT_HAS_CHILDREN" }),
            PlanAccountOutcome.InUse => Results.Conflict(
                new { error = "PLAN_ACCOUNT_IN_USE" }),
            _ => Unavailable()
        };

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

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0;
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
            new { error = "PLAN_ACCOUNT_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult Unavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("PlanAccount").LogError(
            "Plan account {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Unavailable();
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("PlanAccount").LogError(
            "Plan account {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PLAN_ACCOUNT_CODE_IN_USE" });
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
            return Results.Conflict(new { error = "PLAN_ACCOUNT_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.BadRequest(new { error = "PLAN_ACCOUNT_REFERENCE_MISSING" });
        }

        return Unavailable();
    }
}
