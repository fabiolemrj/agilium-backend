using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Reports;
using MySqlConnector;

namespace Agilium.Manager.API.Reports;

public static class StockPositionEndpoint
{
    public const string ViewPolicy = "CanViewStockPositionReport";
    public const string ViewTag = "TAG:2195";

    public static IEndpointRouteBuilder MapStockPositionEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/reports/stock-position", GetReportAsync)
            .WithName("GetStockPositionReport")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/reports/stock-position/lookups", GetLookupsAsync)
            .WithName("GetStockPositionLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetReportAsync(
        HttpContext httpContext,
        IStockPositionRepository repository,
        ILoggerFactory loggerFactory,
        string? stockId,
        string? groupId,
        string? onlyBelowMinimum,
        int page = 1,
        int pageSize = StockPositionRules.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var query = TryBuildQuery(
            stockId,
            groupId,
            onlyBelowMinimum,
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
            return result is null
                ? Results.NotFound(new { error = "STOCK_POSITION_STOCK_NOT_FOUND" })
                : Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("StockPositionReport").LogError(
                "Stock position report query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "STOCK_POSITION_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetLookupsAsync(
        HttpContext httpContext,
        IStockPositionRepository repository,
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
            loggerFactory.CreateLogger("StockPositionReport").LogError(
                "Stock position lookups failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "STOCK_POSITION_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    internal static StockPositionQuery? TryBuildQuery(
        string? stockId,
        string? groupId,
        string? onlyBelowMinimum,
        int page,
        int pageSize,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        long parsedStockId = 0;
        if (string.IsNullOrWhiteSpace(stockId) || !TryParsePositiveId(stockId, out parsedStockId))
        {
            validation["stockId"] = ["É obrigatório selecionar um estoque."];
        }

        long? parsedGroupId = null;
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            if (TryParsePositiveId(groupId, out var group))
            {
                parsedGroupId = group;
            }
            else
            {
                validation["groupId"] = ["Group id must be a positive integer."];
            }
        }

        var belowMinimum = false;
        if (!string.IsNullOrWhiteSpace(onlyBelowMinimum))
        {
            if (bool.TryParse(onlyBelowMinimum.Trim(), out var parsed))
            {
                belowMinimum = parsed;
            }
            else
            {
                validation["onlyBelowMinimum"] = ["onlyBelowMinimum must be true or false."];
            }
        }

        if (page < 1 || page > StockPositionRules.MaximumPage)
        {
            validation["page"] =
                [$"Page must be between 1 and {StockPositionRules.MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > StockPositionRules.MaximumPageSize)
        {
            validation["pageSize"] =
                [$"Page size must be between 1 and {StockPositionRules.MaximumPageSize}."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new StockPositionQuery(
            parsedStockId,
            parsedGroupId,
            belowMinimum,
            page,
            pageSize);
    }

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
