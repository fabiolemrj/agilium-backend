using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Losses;
using MySqlConnector;

namespace Agilium.Manager.API.Losses;

public sealed record LossWriteRequest(
    string? StockId,
    string? ProductId,
    int? Movement,
    int? Reason,
    double? Quantity,
    string? Observation);

public static class LossEndpoint
{
    public const string CreateLossPolicy = "CanCreateLosses";
    public const string CreateLossTag = "TAG:2102";
    public const string UpdateLossPolicy = "CanUpdateLosses";
    public const string UpdateLossTag = "TAG:2105";
    public const string DeleteLossPolicy = "CanDeleteLosses";
    public const string DeleteLossTag = "TAG:2103";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;

    public static IEndpointRouteBuilder MapLossEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/losses", GetLossesAsync)
            .WithName("GetLosses")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/losses/lookups", GetLookupsAsync)
            .WithName("GetLossLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/losses/product-options", GetProductOptionsAsync)
            .WithName("GetLossProductOptions")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/losses/{lossId}", GetLossAsync)
            .WithName("GetLoss")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/losses", CreateLossAsync)
            .WithName("CreateLoss")
            .RequireAuthorization(CreateLossPolicy);
        endpoints.MapPut("/api/v1/losses/{lossId}", UpdateLossAsync)
            .WithName("UpdateLoss")
            .RequireAuthorization(UpdateLossPolicy);
        endpoints.MapDelete("/api/v1/losses/{lossId}", DeleteLossAsync)
            .WithName("DeleteLoss")
            .RequireAuthorization(DeleteLossPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetLossesAsync(
        HttpContext httpContext,
        ILossRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? movement,
        string? reason,
        string? dateFrom,
        string? dateTo,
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

        int? movementFilter = null;
        if (!string.IsNullOrWhiteSpace(movement))
        {
            if (int.TryParse(
                    movement.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedMovement)
                && parsedMovement is LossMovement.Loss or LossMovement.Surplus)
            {
                movementFilter = parsedMovement;
            }
            else
            {
                validationErrors["movement"] =
                    ["Movimento deve ser 1 (Perda) ou 2 (Sobra)."];
            }
        }

        int? reasonFilter = null;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            if (int.TryParse(
                    reason.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedReason)
                && parsedReason is >= LossReasonType.Breakage and <= LossReasonType.Other)
            {
                reasonFilter = parsedReason;
            }
            else
            {
                validationErrors["reason"] = ["Motivo deve estar entre 1 e 6."];
            }
        }

        DateTime? from = null;
        if (!string.IsNullOrWhiteSpace(dateFrom))
        {
            if (TryParseDate(dateFrom, out var parsedFrom))
            {
                from = parsedFrom;
            }
            else
            {
                validationErrors["dateFrom"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        DateTime? to = null;
        if (!string.IsNullOrWhiteSpace(dateTo))
        {
            if (TryParseDate(dateTo, out var parsedTo))
            {
                to = parsedTo;
            }
            else
            {
                validationErrors["dateTo"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        if (from is not null && to is not null && from > to)
        {
            validationErrors["dateTo"] = ["Data final deve ser maior ou igual à data inicial."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new LossQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                movementFilter,
                reasonFilter,
                from,
                to,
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

    private static async Task<IResult> GetLookupsAsync(
        HttpContext httpContext,
        ILossRepository repository,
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
            return DirectoryUnavailable(exception, loggerFactory, "lookups");
        }
    }

    private static async Task<IResult> GetProductOptionsAsync(
        HttpContext httpContext,
        ILossRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["search"] = [$"Search must not exceed {MaximumSearchLength} characters."]
            });
        }

        try
        {
            var options = await repository.SearchProductsAsync(
                companyId,
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                cancellationToken);
            return Results.Ok(options);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "product options");
        }
    }

    private static async Task<IResult> GetLossAsync(
        string lossId,
        HttpContext httpContext,
        ILossRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(lossId, out var parsedLossId))
        {
            return InvalidIdentifier("lossId", "Loss id must be a positive integer.");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedLossId, cancellationToken);
            return detail is null ? LossNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreateLossAsync(
        LossWriteRequest request,
        HttpContext httpContext,
        ILossRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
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
            var result = await repository.CreateAsync(
                companyId,
                userId,
                ReadUserName(httpContext.User),
                input,
                cancellationToken);
            return MapWriteResult(result, created: true, deletes: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateLossAsync(
        string lossId,
        LossWriteRequest request,
        HttpContext httpContext,
        ILossRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(lossId, out var parsedLossId))
        {
            return InvalidIdentifier("lossId", "Loss id must be a positive integer.");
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
                parsedLossId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false, deletes: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteLossAsync(
        string lossId,
        HttpContext httpContext,
        ILossRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(lossId, out var parsedLossId))
        {
            return InvalidIdentifier("lossId", "Loss id must be a positive integer.");
        }

        try
        {
            var result = await repository.DeleteAsync(
                companyId,
                parsedLossId,
                cancellationToken);
            return MapWriteResult(result, created: false, deletes: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static LossWriteInput? TryBuildInput(
        LossWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        long stockId = 0;
        if (!TryParsePositiveId(request.StockId, out stockId))
        {
            validation["stockId"] = ["Informe o estoque do lançamento."];
        }

        long productId = 0;
        if (!TryParsePositiveId(request.ProductId, out productId))
        {
            validation["productId"] = ["Informe o produto do lançamento."];
        }

        if (request.Movement is not (LossMovement.Loss or LossMovement.Surplus))
        {
            validation["movement"] = ["Movimento deve ser 1 (Perda) ou 2 (Sobra)."];
        }

        if (request.Reason is null
            || request.Reason < LossReasonType.Breakage
            || request.Reason > LossReasonType.Other)
        {
            validation["reason"] = ["Motivo deve estar entre 1 e 6."];
        }

        var quantity = 0d;
        if (request.Quantity is null || !double.IsFinite(request.Quantity.Value))
        {
            validation["quantity"] = ["Informe a quantidade do lançamento."];
        }
        else
        {
            quantity = Math.Round(
                request.Quantity.Value,
                LossRules.MaximumQuantityDecimals,
                MidpointRounding.AwayFromZero);
            if (quantity <= 0)
            {
                validation["quantity"] = ["Quantidade deve ser maior que zero."];
            }
            else if (quantity > LossRules.MaximumQuantityValue)
            {
                validation["quantity"] = ["Quantidade deve ser no máximo 9.999.999,999."];
            }
        }

        var observation = request.Observation?.Trim();
        if (observation?.Length > LossRules.MaximumObservationLength)
        {
            validation["observation"] =
                [$"Observação deve ter no máximo {LossRules.MaximumObservationLength} caracteres."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new LossWriteInput(
            stockId,
            productId,
            request.Movement!.Value,
            request.Reason!.Value,
            quantity,
            string.IsNullOrEmpty(observation) ? null : observation);
    }

    private static IResult MapWriteResult(
        LossWriteResult result,
        bool created,
        bool deletes) =>
        result.Outcome switch
        {
            LossWriteOutcome.Success => deletes
                ? Results.NoContent()
                : created
                    ? Results.Json(
                        new { id = result.LossId, code = result.Code },
                        statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.LossId, code = result.Code }),
            LossWriteOutcome.NotFound => LossNotFound(),
            LossWriteOutcome.StockNotFound => Results.Json(
                new { error = "LOSS_STOCK_NOT_FOUND" },
                statusCode: StatusCodes.Status400BadRequest),
            LossWriteOutcome.ProductNotFound => Results.Json(
                new { error = "LOSS_PRODUCT_NOT_FOUND" },
                statusCode: StatusCodes.Status400BadRequest),
            LossWriteOutcome.BlockedProduct => Results.Conflict(
                new { error = "LOSS_BLOCKED_PRODUCT" }),
            LossWriteOutcome.NotEditable => Results.Conflict(
                new { error = "LOSS_NOT_EDITABLE" }),
            LossWriteOutcome.Conflict => Results.Conflict(
                new { error = "LOSS_WRITE_CONFLICT" }),
            _ => Unavailable()
        };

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

    private static string ReadUserName(ClaimsPrincipal principal)
    {
        var name = principal.FindFirst("unique_name")?.Value
            ?? principal.FindFirst(ClaimTypes.Name)?.Value
            ?? principal.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(name))
        {
            return "api";
        }

        return name.Length <= 50 ? name : name[..50];
    }

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("LossDirectory").LogError(
            "Loss {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "LOSS_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult LossNotFound() =>
        Results.NotFound(new { error = "LOSS_NOT_FOUND" });

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidIdentifier(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [message]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "LOSS_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("LossDirectory").LogError(
            "Loss {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "LOSS_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "LOSS_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "LOSS_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
