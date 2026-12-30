using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.Application.Settings;
using MySqlConnector;

namespace Agilium.Manager.API.Settings;

public static class SettingsEndpoint
{
    public const string ViewPolicy = "CanViewManagerSettings";
    public const string SettingsTag = "TAG:1015";

    public static IEndpointRouteBuilder MapSettingsEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/settings", GetSettingsAsync)
            .WithName("GetManagerSettings")
            .RequireAuthorization(ViewPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetSettingsAsync(
        HttpContext httpContext,
        IManagerSettingsRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return Results.Json(
                new { error = "ACTOR_NOT_IDENTIFIED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        try
        {
            var settings = await repository.GetAsync(companyId, cancellationToken);
            return Results.Ok(settings);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ManagerSettings").LogError(
                "Manager settings query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "MANAGER_SETTINGS_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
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

    private static bool TryParsePositiveId(string? value, out long parsed) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsed)
        && parsed > 0;
}
