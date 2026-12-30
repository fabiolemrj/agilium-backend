using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Cash;
using MySqlConnector;

namespace Agilium.Manager.API.Cash;

public sealed record ShiftCloseRequest(string? Observations);

public sealed record CashCoinCorrectionRequest(decimal? CorrectedAmount);

public static class CashEndpoint
{
    public const string ViewCashRegisterTag = "TAG:2156";
    public const string ExportCashRegisterTag = "TAG:2157";
    public const string CorrectCoinsPolicy = "CanCorrectCashRegisterCoins";
    public const string CorrectCoinsTag = "TAG:2158";
    public const string ViewShiftTag = "TAG:2064";
    public const string ExportShiftTag = "TAG:2065";
    public const string OpenShiftPolicy = "CanOpenShifts";
    public const string OpenShiftTag = "TAG:2135";
    public const string CloseShiftPolicy = "CanCloseShifts";
    public const string CloseShiftTag = "TAG:2136";

    public const int DefaultPageSize = 20;
    public const int DefaultSublistPageSize = 50;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumObservationLength = 255;
    public const decimal MaximumCorrectedAmount = 999_999_999.99m;

    public static IEndpointRouteBuilder MapCashEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/cash-registers", GetCashRegistersAsync)
            .WithName("GetCashRegisters")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/cash-registers/{cashRegisterId}", GetCashRegisterAsync)
            .WithName("GetCashRegister")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/cash-registers/{cashRegisterId}/sales", GetSalesAsync)
            .WithName("GetCashRegisterSales")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/cash-registers/{cashRegisterId}/movements", GetMovementsAsync)
            .WithName("GetCashRegisterMovements")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/cash-registers/{cashRegisterId}/coins", GetCoinsAsync)
            .WithName("GetCashRegisterCoins")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost(
                "/api/v1/cash-registers/{cashRegisterId}/coins/{coinId}/correction",
                CorrectCoinAsync)
            .WithName("CorrectCashRegisterCoin")
            .RequireAuthorization(CorrectCoinsPolicy);
        endpoints.MapGet("/api/v1/shifts", GetShiftsAsync)
            .WithName("GetShifts")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/shifts/open", GetOpenShiftAsync)
            .WithName("GetOpenShift")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/shifts/open", OpenShiftAsync)
            .WithName("OpenShift")
            .RequireAuthorization(OpenShiftPolicy);
        endpoints.MapPost("/api/v1/shifts/{shiftId}/close", CloseShiftAsync)
            .WithName("CloseShift")
            .RequireAuthorization(CloseShiftPolicy);

        return endpoints;
    }

    internal static CashRegisterQuery? TryBuildCashRegisterQuery(
        string? search,
        string? status,
        int page,
        int pageSize,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        ValidatePaging(page, pageSize, validation);
        if (search?.Trim().Length > MaximumSearchLength)
        {
            validation["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        int? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (string.Equals(status.Trim(), "open", StringComparison.OrdinalIgnoreCase))
            {
                statusFilter = 1;
            }
            else if (string.Equals(status.Trim(), "closed", StringComparison.OrdinalIgnoreCase))
            {
                statusFilter = 0;
            }
            else if (!string.Equals(status.Trim(), "all", StringComparison.OrdinalIgnoreCase))
            {
                validation["status"] = ["Status must be 'open', 'closed' or 'all'."];
            }
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new CashRegisterQuery(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            statusFilter,
            page,
            pageSize);
    }

    internal static ShiftQuery? TryBuildShiftQuery(
        string? search,
        string? dateFrom,
        string? dateTo,
        int page,
        int pageSize,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        ValidatePaging(page, pageSize, validation);
        if (search?.Trim().Length > MaximumSearchLength)
        {
            validation["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        var fromFilter = ParseFilterDate(dateFrom, "dateFrom", "Date", validation);
        var toFilter = ParseFilterDate(dateTo, "dateTo", "Date", validation);
        if (fromFilter is not null && toFilter is not null && fromFilter > toFilter)
        {
            validation["dateTo"] = ["Date end must not be earlier than start."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new ShiftQuery(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            fromFilter,
            toFilter,
            page,
            pageSize);
    }

    private static async Task<IResult> GetCashRegistersAsync(
        HttpContext httpContext,
        ICashRepository repository,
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

        var query = TryBuildCashRegisterQuery(search, status, page, pageSize, out var errors);
        if (query is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.GetCashRegistersAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "caixa list");
        }
    }

    private static async Task<IResult> GetCashRegisterAsync(
        string cashRegisterId,
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(cashRegisterId, out var parsedId))
        {
            return InvalidIdentifier("cashRegisterId");
        }

        try
        {
            var item = await repository.GetCashRegisterAsync(companyId, parsedId, cancellationToken);
            return item is null
                ? Results.NotFound(new { error = "CASH_REGISTER_NOT_FOUND" })
                : Results.Ok(item);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "caixa detail");
        }
    }

    private static async Task<IResult> GetSalesAsync(
        string cashRegisterId,
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        int page = 1,
        int pageSize = DefaultSublistPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadSublistRequest(
                cashRegisterId,
                httpContext,
                page,
                pageSize,
                out var companyId,
                out var parsedId,
                out var failure))
        {
            return failure!;
        }

        try
        {
            var result = await repository.GetSalesAsync(
                companyId,
                parsedId,
                page,
                pageSize,
                cancellationToken);
            return result is null
                ? CashRegisterNotFound()
                : Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "caixa sales");
        }
    }

    private static async Task<IResult> GetMovementsAsync(
        string cashRegisterId,
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        int page = 1,
        int pageSize = DefaultSublistPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadSublistRequest(
                cashRegisterId,
                httpContext,
                page,
                pageSize,
                out var companyId,
                out var parsedId,
                out var failure))
        {
            return failure!;
        }

        try
        {
            var result = await repository.GetMovementsAsync(
                companyId,
                parsedId,
                page,
                pageSize,
                cancellationToken);
            return result is null
                ? CashRegisterNotFound()
                : Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "caixa movements");
        }
    }

    private static async Task<IResult> GetCoinsAsync(
        string cashRegisterId,
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        int page = 1,
        int pageSize = DefaultSublistPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadSublistRequest(
                cashRegisterId,
                httpContext,
                page,
                pageSize,
                out var companyId,
                out var parsedId,
                out var failure))
        {
            return failure!;
        }

        try
        {
            var result = await repository.GetCoinsAsync(
                companyId,
                parsedId,
                page,
                pageSize,
                cancellationToken);
            return result is null
                ? CashRegisterNotFound()
                : Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "caixa coins");
        }
    }

    private static async Task<IResult> CorrectCoinAsync(
        string cashRegisterId,
        string coinId,
        CashCoinCorrectionRequest? request,
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(cashRegisterId, out var parsedCashRegisterId))
        {
            return InvalidIdentifier("cashRegisterId");
        }

        if (!TryParsePositiveId(coinId, out var parsedCoinId))
        {
            return InvalidIdentifier("coinId");
        }

        var validation = new Dictionary<string, string[]>();
        var amount = request?.CorrectedAmount;
        if (amount is null)
        {
            validation["correctedAmount"] = ["Corrected amount is required."];
        }
        else if (amount < 0m)
        {
            validation["correctedAmount"] = ["Corrected amount must not be negative."];
        }
        else if (amount > MaximumCorrectedAmount)
        {
            validation["correctedAmount"] =
                [$"Corrected amount must not exceed {MaximumCorrectedAmount}."];
        }

        if (validation.Count > 0)
        {
            return Results.ValidationProblem(validation);
        }

        var correctedAmount = Math.Round(
            amount!.Value,
            2,
            MidpointRounding.AwayFromZero);
        try
        {
            var result = await repository.CorrectCoinAsync(
                companyId,
                userId,
                parsedCashRegisterId,
                parsedCoinId,
                correctedAmount,
                cancellationToken);
            return result.Outcome == CashCoinCorrectionOutcome.Success
                ? Results.Ok(result.Coin)
                : MapCoinCorrectionResult(result);
        }
        catch (MySqlException exception)
        {
            return MapCoinCorrectionMySqlException(exception, loggerFactory);
        }
    }

    internal static IResult MapCoinCorrectionResult(CashCoinCorrectionResult result) =>
        result.Outcome switch
        {
            CashCoinCorrectionOutcome.CashRegisterNotFound => CashRegisterNotFound(),
            CashCoinCorrectionOutcome.CoinNotFound => Results.NotFound(
                new { error = "CASH_COIN_NOT_FOUND" }),
            CashCoinCorrectionOutcome.Conflict => Results.Conflict(
                new { error = "CASH_WRITE_CONFLICT" }),
            _ => Results.Json(
                new { error = "CASH_WRITE_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable)
        };

    internal static IResult MapCoinCorrectionMySqlException(
        MySqlException exception,
        ILoggerFactory loggerFactory)
    {
        loggerFactory.CreateLogger("Cash").LogError(
            "Coin correction failed with MySQL error {ErrorNumber}.",
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "CASH_WRITE_CONFLICT" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["correctedAmount"] = ["Corrected amount is out of range."]
            });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "CASH_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Json(
            new { error = "CASH_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> GetShiftsAsync(
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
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

        var query = TryBuildShiftQuery(search, dateFrom, dateTo, page, pageSize, out var errors);
        if (query is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.GetShiftsAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "turno list");
        }
    }

    private static async Task<IResult> GetOpenShiftAsync(
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var shift = await repository.GetOpenShiftAsync(companyId, cancellationToken);
            return shift is null
                ? Results.NotFound(new { error = "SHIFT_NOT_OPEN" })
                : Results.Ok(shift);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "turno aberto");
        }
    }

    private static async Task<IResult> OpenShiftAsync(
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var result = await repository.OpenShiftAsync(companyId, userId, cancellationToken);
            return result.Outcome == ShiftWriteOutcome.Success
                ? Results.Json(
                    new { id = result.Id, number = result.Number },
                    statusCode: StatusCodes.Status201Created)
                : MapShiftWriteResult(result);
        }
        catch (MySqlException exception)
        {
            return MapShiftMySqlException(exception, loggerFactory, "open shift");
        }
    }

    private static async Task<IResult> CloseShiftAsync(
        string shiftId,
        ShiftCloseRequest request,
        HttpContext httpContext,
        ICashRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(shiftId, out var parsedShiftId))
        {
            return InvalidIdentifier("shiftId");
        }

        var observations = string.IsNullOrWhiteSpace(request.Observations)
            ? null
            : request.Observations.Trim();
        if (observations?.Length > MaximumObservationLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["observations"] =
                    [$"Observations must not exceed {MaximumObservationLength} characters."]
            });
        }

        try
        {
            var result = await repository.CloseShiftAsync(
                companyId,
                userId,
                parsedShiftId,
                observations,
                cancellationToken);
            return result.Outcome == ShiftWriteOutcome.Success
                ? Results.Ok(new { id = result.Id, number = result.Number })
                : MapShiftWriteResult(result);
        }
        catch (MySqlException exception)
        {
            return MapShiftMySqlException(exception, loggerFactory, "close shift");
        }
    }

    internal static IResult MapShiftWriteResult(ShiftWriteResult result) =>
        result.Outcome switch
        {
            ShiftWriteOutcome.AlreadyOpen => Results.Conflict(
                new { error = "SHIFT_ALREADY_OPEN" }),
            ShiftWriteOutcome.NotFound => Results.NotFound(
                new { error = "SHIFT_NOT_FOUND" }),
            ShiftWriteOutcome.AlreadyClosed => Results.Conflict(
                new { error = "SHIFT_ALREADY_CLOSED" }),
            ShiftWriteOutcome.HasOpenCash => Results.Conflict(
                new { error = "SHIFT_HAS_OPEN_CASH" }),
            ShiftWriteOutcome.Conflict => Results.Conflict(
                new { error = "SHIFT_WRITE_CONFLICT" }),
            ShiftWriteOutcome.ReferenceMissing => Results.Json(
                new { error = "SHIFT_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest),
            _ => Results.Json(
                new { error = "SHIFT_WRITE_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable)
        };

    internal static IResult MapShiftMySqlException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Cash").LogError(
            "Shift {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "SHIFT_WRITE_CONFLICT" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["value"] = ["Value is too long."]
            });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "SHIFT_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "SHIFT_IN_USE" });
        }

        return Results.Json(
            new { error = "SHIFT_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static bool TryReadSublistRequest(
        string cashRegisterId,
        HttpContext httpContext,
        int page,
        int pageSize,
        out long companyId,
        out long parsedId,
        out IResult? failure)
    {
        parsedId = 0;
        failure = null;
        if (!TryReadActor(httpContext.User, out _, out companyId))
        {
            failure = ActorNotIdentified();
            return false;
        }

        if (!TryParsePositiveId(cashRegisterId, out parsedId))
        {
            failure = InvalidIdentifier("cashRegisterId");
            return false;
        }

        var validation = new Dictionary<string, string[]>();
        ValidatePaging(page, pageSize, validation);
        if (validation.Count > 0)
        {
            failure = Results.ValidationProblem(validation);
            return false;
        }

        return true;
    }

    private static IResult CashRegisterNotFound() =>
        Results.NotFound(new { error = "CASH_REGISTER_NOT_FOUND" });

    private static void ValidatePaging(
        int page,
        int pageSize,
        Dictionary<string, string[]> validation)
    {
        if (page < 1 || page > MaximumPage)
        {
            validation["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validation["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }
    }

    private static DateOnly? ParseFilterDate(
        string? value,
        string field,
        string label,
        Dictionary<string, string[]> validation)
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

        validation[field] = [$"{label} must use yyyy-MM-dd format."];
        return null;
    }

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

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Cash").LogError(
            "Cash {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "CASH_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
