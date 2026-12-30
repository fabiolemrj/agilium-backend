using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Reports;
using MySqlConnector;

namespace Agilium.Manager.API.Reports;

public static class CashDifferenceEndpoint
{
    public const string ViewPolicy = "CanViewCashDifferenceReport";
    public const string ViewTag = "TAG:2190";

    public static IEndpointRouteBuilder MapCashDifferenceEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/reports/cash-difference", GetReportAsync)
            .WithName("GetCashDifferenceReport")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/reports/cash-difference/lookups", GetLookupsAsync)
            .WithName("GetCashDifferenceLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetReportAsync(
        HttpContext httpContext,
        ICashDifferenceRepository repository,
        ILoggerFactory loggerFactory,
        string? dateFrom,
        string? dateTo,
        string? employeeId,
        int page = 1,
        int pageSize = CashDifferenceRules.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var query = TryBuildQuery(
            dateFrom,
            dateTo,
            employeeId,
            page,
            pageSize,
            out var validationErrors);
        if (query is null)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.GetAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("CashDifferenceReport").LogError(
                "Cash difference report query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "CASH_DIFFERENCE_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetLookupsAsync(
        HttpContext httpContext,
        ICashDifferenceRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var lookups = await repository.GetLookupsAsync(companyId, cancellationToken);
            return Results.Ok(lookups);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("CashDifferenceReport").LogError(
                "Cash difference lookups failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "CASH_DIFFERENCE_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    internal static CashDifferenceQuery? TryBuildQuery(
        string? dateFrom,
        string? dateTo,
        string? employeeId,
        int page,
        int pageSize,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        DateTime? from = null;
        if (string.IsNullOrWhiteSpace(dateFrom) || !TryParseDate(dateFrom, out var parsedFrom))
        {
            validation["dateFrom"] = ["Informe a data inicial no formato yyyy-MM-dd."];
        }
        else
        {
            from = parsedFrom;
        }

        DateTime? to = null;
        if (string.IsNullOrWhiteSpace(dateTo) || !TryParseDate(dateTo, out var parsedTo))
        {
            validation["dateTo"] = ["Informe a data final no formato yyyy-MM-dd."];
        }
        else
        {
            to = parsedTo;
        }

        if (from is not null && to is not null && from > to)
        {
            validation["dateTo"] = ["Data final deve ser maior ou igual à data inicial."];
        }

        long? parsedEmployeeId = null;
        if (!string.IsNullOrWhiteSpace(employeeId))
        {
            if (TryParsePositiveId(employeeId, out var employee))
            {
                parsedEmployeeId = employee;
            }
            else
            {
                validation["employeeId"] = ["Employee id must be a positive integer."];
            }
        }

        if (page < 1 || page > CashDifferenceRules.MaximumPage)
        {
            validation["page"] =
                [$"Page must be between 1 and {CashDifferenceRules.MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > CashDifferenceRules.MaximumPageSize)
        {
            validation["pageSize"] =
                [$"Page size must be between 1 and {CashDifferenceRules.MaximumPageSize}."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new CashDifferenceQuery(
            from!.Value,
            to!.Value,
            parsedEmployeeId,
            page,
            pageSize);
    }

    private static bool TryParseDate(string? value, out DateTime parsed) =>
        DateTime.TryParseExact(
            value?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(
                value.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out id)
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
}
