using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Reports;
using MySqlConnector;

namespace Agilium.Manager.API.Reports;

public static class SalesReportEndpoint
{
    public const string DetailedPolicy = "CanViewDetailedSalesReport";
    public const string DetailedTag = "TAG:2188";
    public const string SimplifiedPolicy = "CanViewSimplifiedSalesReport";
    public const string SimplifiedTag = "TAG:2189";

    public const int DefaultPageSize = 50;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;

    public static IEndpointRouteBuilder MapSalesReportEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/reports/sales/simplified", GetSimplifiedAsync)
            .WithName("GetSimplifiedSalesReport")
            .RequireAuthorization(SimplifiedPolicy);
        endpoints.MapGet("/api/v1/reports/sales/detailed", GetDetailedAsync)
            .WithName("GetDetailedSalesReport")
            .RequireAuthorization(DetailedPolicy);
        endpoints.MapGet("/api/v1/reports/sales/lookups", GetLookupsAsync)
            .WithName("GetSalesReportLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static Task<IResult> GetSimplifiedAsync(
        HttpContext httpContext,
        ISalesReportRepository repository,
        ILoggerFactory loggerFactory,
        string? dateFrom,
        string? dateTo,
        string? employeeId,
        string? turnNumber,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetReportAsync(
            httpContext,
            repository,
            loggerFactory,
            dateFrom,
            dateTo,
            employeeId,
            turnNumber,
            status,
            page,
            pageSize,
            detailed: false,
            cancellationToken);

    private static Task<IResult> GetDetailedAsync(
        HttpContext httpContext,
        ISalesReportRepository repository,
        ILoggerFactory loggerFactory,
        string? dateFrom,
        string? dateTo,
        string? employeeId,
        string? turnNumber,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetReportAsync(
            httpContext,
            repository,
            loggerFactory,
            dateFrom,
            dateTo,
            employeeId,
            turnNumber,
            status,
            page,
            pageSize,
            detailed: true,
            cancellationToken);

    private static async Task<IResult> GetReportAsync(
        HttpContext httpContext,
        ISalesReportRepository repository,
        ILoggerFactory loggerFactory,
        string? dateFrom,
        string? dateTo,
        string? employeeId,
        string? turnNumber,
        string? status,
        int page,
        int pageSize,
        bool detailed,
        CancellationToken cancellationToken)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var query = TryBuildQuery(
            dateFrom,
            dateTo,
            employeeId,
            turnNumber,
            status,
            page,
            pageSize,
            out var validationErrors);
        if (query is null)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.GetAsync(companyId, query, detailed, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("SalesReport").LogError(
                "Sales report query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "SALES_REPORT_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetLookupsAsync(
        HttpContext httpContext,
        ISalesReportRepository repository,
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
            loggerFactory.CreateLogger("SalesReport").LogError(
                "Sales report lookups failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "SALES_REPORT_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    internal static SalesReportQuery? TryBuildQuery(
        string? dateFrom,
        string? dateTo,
        string? employeeId,
        string? turnNumber,
        string? status,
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

        int? parsedTurnNumber = null;
        if (!string.IsNullOrWhiteSpace(turnNumber))
        {
            if (int.TryParse(
                    turnNumber.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var turn)
                && turn is >= 0 and <= SalesReportRules.MaximumTurnNumber)
            {
                parsedTurnNumber = turn > 0 ? turn : null;
            }
            else
            {
                validation["turnNumber"] =
                    [$"Turn number must be between 0 and {SalesReportRules.MaximumTurnNumber}."];
            }
        }

        var statuses = ParseStatuses(status, validation);

        if (page < 1 || page > MaximumPage)
        {
            validation["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validation["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new SalesReportQuery(
            from!.Value,
            to!.Value,
            parsedEmployeeId,
            parsedTurnNumber,
            statuses,
            page,
            pageSize);
    }

    private static int[] ParseStatuses(string? status, Dictionary<string, string[]> validation)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return [];
        }

        var parsed = new SortedSet<int>();
        foreach (var token in status.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = token.Trim();
            if (!int.TryParse(
                    trimmed,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var value)
                || value is not (SalesReportStatus.Active or SalesReportStatus.Cancelled))
            {
                validation["status"] = ["Status must be 0 (Cancelada) or 1 (Ativa)."];
                return [];
            }

            parsed.Add(value);
        }

        return [.. parsed];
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
