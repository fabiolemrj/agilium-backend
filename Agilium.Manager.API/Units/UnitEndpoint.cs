using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Units;
using MySqlConnector;

namespace Agilium.Manager.API.Units;

public sealed record UnitWriteRequest(
    string? Sigla,
    string? Description,
    int? Status);

public static class UnitEndpoint
{
    public const string CreateUnitPolicy = "CanCreateUnits";
    public const string CreateUnitTag = "TAG:2007";
    public const string UpdateUnitPolicy = "CanUpdateUnits";
    public const string UpdateUnitTag = "TAG:2010";
    public const string DeleteUnitPolicy = "CanDeleteUnits";
    public const string DeleteUnitTag = "TAG:2008";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumSiglaLength = 5;
    public const int MaximumDescriptionLength = 30;

    public static IEndpointRouteBuilder MapUnitEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/units", GetUnitsAsync)
            .WithName("GetUnits")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/units/{unitId}", GetUnitByIdAsync)
            .WithName("GetUnitById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/units", CreateUnitAsync)
            .WithName("CreateUnit")
            .RequireAuthorization(CreateUnitPolicy);
        endpoints.MapPut("/api/v1/units/{unitId}", UpdateUnitAsync)
            .WithName("UpdateUnit")
            .RequireAuthorization(UpdateUnitPolicy);
        endpoints.MapDelete("/api/v1/units/{unitId}", DeleteUnitAsync)
            .WithName("DeleteUnit")
            .RequireAuthorization(DeleteUnitPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetUnitsAsync(
        HttpContext httpContext,
        IUnitRepository repository,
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
            var query = new UnitQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("UnitDirectory").LogError(
                "Unit directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "UNIT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetUnitByIdAsync(
        string unitId,
        HttpContext httpContext,
        IUnitRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(unitId, out var parsedUnitId))
        {
            return InvalidUnitId();
        }

        try
        {
            var detail = await repository.GetByIdAsync(parsedUnitId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "UNIT_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("UnitDirectory").LogError(
                "Unit detail query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "UNIT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> CreateUnitAsync(
        UnitWriteRequest request,
        HttpContext httpContext,
        IUnitRepository repository,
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
            return MapWriteResult(result, created: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateUnitAsync(
        string unitId,
        UnitWriteRequest request,
        HttpContext httpContext,
        IUnitRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(unitId, out var parsedUnitId))
        {
            return InvalidUnitId();
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(parsedUnitId, input, cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteUnitAsync(
        string unitId,
        HttpContext httpContext,
        IUnitRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(unitId, out var parsedUnitId))
        {
            return InvalidUnitId();
        }

        try
        {
            var result = await repository.DeleteAsync(parsedUnitId, cancellationToken);
            return MapWriteResult(result, created: false, deletes: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static UnitWriteInput? TryBuildInput(
        UnitWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var sigla = request.Sigla?.Trim().ToUpperInvariant() ?? string.Empty;
        if (sigla.Length == 0)
        {
            validation["sigla"] = ["Sigla is required."];
        }
        else if (sigla.Length > MaximumSiglaLength)
        {
            validation["sigla"] =
                [$"Sigla must not exceed {MaximumSiglaLength} characters."];
        }

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            validation["description"] = ["Description is required."];
        }
        else if (description.Length > MaximumDescriptionLength)
        {
            validation["description"] =
                [$"Description must not exceed {MaximumDescriptionLength} characters."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new UnitWriteInput(sigla, description, request.Status);
    }

    private static IResult MapWriteResult(
        UnitWriteResult result,
        bool created,
        bool deletes = false) =>
        result.Outcome switch
        {
            UnitWriteOutcome.Success => deletes
                ? Results.NoContent()
                : created
                    ? Results.Json(
                        new { id = result.UnitId },
                        statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.UnitId }),
            UnitWriteOutcome.NotFound => Results.NotFound(
                new { error = "UNIT_NOT_FOUND" }),
            UnitWriteOutcome.SiglaInUse => Results.Conflict(
                new { error = "UNIT_SIGLA_IN_USE" }),
            UnitWriteOutcome.InUse => Results.Conflict(
                new { error = "UNIT_IN_USE" }),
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

    private static IResult InvalidUnitId() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["unitId"] = ["Unit id must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "UNIT_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("UnitDirectory").LogError(
            "Unit {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "UNIT_SIGLA_IN_USE" });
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
            return Results.Conflict(new { error = "UNIT_IN_USE" });
        }

        return Unavailable();
    }
}
