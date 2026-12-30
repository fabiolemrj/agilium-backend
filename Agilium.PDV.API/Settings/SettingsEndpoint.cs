using Agilium.PDV.API.Operator;
using Agilium.PDV.Application.Settings;
using MySqlConnector;

namespace Agilium.PDV.API.Settings;

public static class SettingsEndpoint
{
    public const string ViewPolicy = "CanViewPdvSettings";
    public const string SettingsTag = "TAG:1015";

    public static IEndpointRouteBuilder MapSettingsEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/pdv/configuracoes", GetSettingsAsync)
            .WithName("GetPdvSettings")
            .RequireAuthorization(ViewPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetSettingsAsync(
        string? machine,
        HttpContext httpContext,
        IPdvSettingsRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out _))
        {
            return Results.Json(
                new { error = "ACTOR_NOT_IDENTIFIED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        var machineName = machine?.Trim();
        if (machineName is { Length: > PdvSettingsRules.MaximumMachineNameLength })
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["machine"] =
                [
                    $"The machine name must not exceed {PdvSettingsRules.MaximumMachineNameLength} characters."
                ]
            });
        }

        try
        {
            var settings = await repository.GetAsync(
                companyId,
                string.IsNullOrEmpty(machineName) ? null : machineName,
                cancellationToken);
            return Results.Ok(settings);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("PdvSettings").LogError(
                "PDV settings query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PDV_SETTINGS_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
