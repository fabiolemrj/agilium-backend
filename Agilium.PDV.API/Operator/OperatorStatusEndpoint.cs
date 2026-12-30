using System.Globalization;
using Agilium.PDV.Application.Operator;
using MySqlConnector;

namespace Agilium.PDV.API.Operator;

public static class OperatorStatusEndpoint
{
    public const string PermissionPolicy = "CanViewPdvTurnAndCash";
    public const string TurnPermissionParentTag = "TAG:2134";
    public const string OpenTurnTag = "TAG:2135";
    public const string CloseTurnTag = "TAG:2136";
    public const string CashPermissionParentTag = "TAG:2137";
    public const string OpenCashTag = "TAG:2138";
    public const string CloseCashTag = "TAG:2139";

    public static readonly string[] TurnAndCashTags =
    [
        TurnPermissionParentTag,
        OpenTurnTag,
        CloseTurnTag,
        CashPermissionParentTag,
        OpenCashTag,
        CloseCashTag
    ];

    public static IEndpointRouteBuilder MapOperatorStatusEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/pdv/operator/status", GetStatusAsync)
            .WithName("GetPdvOperatorStatus")
            .RequireAuthorization(PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetStatusAsync(
        HttpContext httpContext,
        IOperatorStatusRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return Results.Json(
                new { error = "ACTOR_NOT_IDENTIFIED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        try
        {
            var status = await repository.GetAsync(companyId, userId, cancellationToken);
            return Results.Ok(status);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("PdvOperatorStatus").LogError(
                "PDV operator status query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PDV_STATUS_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

}
