using System.Globalization;
using Agilium.PDV.API.Operator;
using Agilium.PDV.Application.Shift;
using MySqlConnector;

namespace Agilium.PDV.API.Shift;

public sealed record TurnCloseRequest(string? Observations);

public sealed record CashOpenRequest(string? MachineName);

public sealed record CashCloseRequest(
    decimal? FinalWithdrawalAmount,
    string? FinalWithdrawalDescription,
    string? MachineName);

public sealed record CashMovementRequest(
    decimal? Amount,
    string? Description,
    string? MachineName);

public static class ShiftEndpoint
{
    public const string OpenTurnPolicy = "CanOpenPdvTurn";
    public const string OpenTurnTag = "TAG:2135";
    public const string CloseTurnPolicy = "CanClosePdvTurn";
    public const string CloseTurnTag = "TAG:2136";
    public const string OpenCashPolicy = "CanOpenPdvCash";
    public const string OpenCashTag = "TAG:2138";
    public const string CloseCashPolicy = "CanClosePdvCash";
    public const string CloseCashTag = "TAG:2139";
    public const string WithdrawalPolicy = "CanWithdrawPdvCash";
    public const string WithdrawalTag = "TAG:2140";
    public const string SupplyPolicy = "CanSupplyPdvCash";
    public const string SupplyTag = "TAG:2141";

    public const int MaximumObservationLength = 255;
    public const int MaximumMachineNameLength = 100;
    public const int MaximumMovementDescriptionLength = 255;
    public const decimal MaximumAmount = 9_999_999_999.99m;

    public static IEndpointRouteBuilder MapShiftEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/v1/pdv/turno/abrir", OpenTurnAsync)
            .WithName("OpenPdvTurn")
            .RequireAuthorization(OpenTurnPolicy);
        endpoints.MapPost("/api/v1/pdv/turno/fechar", CloseTurnAsync)
            .WithName("ClosePdvTurn")
            .RequireAuthorization(CloseTurnPolicy);
        endpoints.MapPost("/api/v1/pdv/caixa/abrir", OpenCashAsync)
            .WithName("OpenPdvCash")
            .RequireAuthorization(OpenCashPolicy);
        endpoints.MapPost("/api/v1/pdv/caixa/fechar", CloseCashAsync)
            .WithName("ClosePdvCash")
            .RequireAuthorization(CloseCashPolicy);
        endpoints.MapPost("/api/v1/pdv/caixa/sangria", WithdrawCashAsync)
            .WithName("WithdrawPdvCash")
            .RequireAuthorization(WithdrawalPolicy);
        endpoints.MapPost("/api/v1/pdv/caixa/suprimento", SupplyCashAsync)
            .WithName("SupplyPdvCash")
            .RequireAuthorization(SupplyPolicy);

        return endpoints;
    }

    private static async Task<IResult> OpenTurnAsync(
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var result = await repository.OpenTurnAsync(companyId, userId, cancellationToken);
            return result.Outcome switch
            {
                TurnOpenOutcome.Success => Results.Json(
                    result.Turn,
                    statusCode: StatusCodes.Status201Created),
                TurnOpenOutcome.AlreadyOpen => Results.Conflict(
                    new { error = "TURN_ALREADY_OPEN" }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "open turn");
        }
    }

    private static async Task<IResult> CloseTurnAsync(
        TurnCloseRequest request,
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        var observations = string.IsNullOrWhiteSpace(request.Observations)
            ? null
            : request.Observations.Trim();
        if (observations?.Length > MaximumObservationLength)
        {
            return ValidationError(
                "observations",
                $"Observations must not exceed {MaximumObservationLength} characters.");
        }

        try
        {
            var result = await repository.CloseTurnAsync(
                companyId,
                userId,
                observations,
                cancellationToken);
            return result.Outcome switch
            {
                TurnCloseOutcome.Success => Results.Ok(new
                {
                    turnId = result.TurnId,
                    number = result.Number
                }),
                TurnCloseOutcome.NotFound => Results.Conflict(
                    new { error = "TURN_NOT_OPEN" }),
                TurnCloseOutcome.HasOpenCash => Results.Conflict(
                    new { error = "TURN_HAS_OPEN_CASH" }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "close turn");
        }
    }

    private static async Task<IResult> OpenCashAsync(
        CashOpenRequest request,
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        var machineError = ValidateMachineName(request.MachineName, required: true);
        if (machineError is not null)
        {
            return machineError;
        }

        try
        {
            var result = await repository.OpenCashAsync(
                companyId,
                userId,
                request.MachineName!.Trim(),
                cancellationToken);
            return result.Outcome switch
            {
                CashOpenOutcome.Success => Results.Json(
                    new
                    {
                        cashId = result.CashId,
                        turnId = result.TurnId,
                        pdvId = result.PdvId,
                        funcId = result.FuncId,
                        number = result.Number,
                        openingAmount = result.OpeningAmount,
                        openingSupply = result.OpeningSupply
                    },
                    statusCode: StatusCodes.Status201Created),
                CashOpenOutcome.OperatorWithoutEmployee => Results.Conflict(
                    new { error = "OPERATOR_NOT_LINKED_TO_EMPLOYEE" }),
                CashOpenOutcome.TurnNotOpen => Results.Conflict(
                    new { error = "TURN_NOT_OPEN" }),
                CashOpenOutcome.CashAlreadyOpen => Results.Conflict(
                    new { error = "CASH_ALREADY_OPEN" }),
                CashOpenOutcome.PdvNotFound => Results.Conflict(
                    new { error = "PDV_NOT_ASSOCIATED" }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "open cash");
        }
    }

    private static async Task<IResult> CloseCashAsync(
        CashCloseRequest request,
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        var machineError = ValidateMachineName(request.MachineName, required: false);
        if (machineError is not null)
        {
            return machineError;
        }

        var amountError = ValidateAmount(
            request.FinalWithdrawalAmount,
            "finalWithdrawalAmount",
            allowZero: true);
        if (amountError is not null)
        {
            return amountError;
        }

        try
        {
            var result = await repository.CloseCashAsync(
                companyId,
                userId,
                request.FinalWithdrawalAmount,
                request.FinalWithdrawalDescription,
                string.IsNullOrWhiteSpace(request.MachineName) ? null : request.MachineName.Trim(),
                cancellationToken);
            return result.Outcome switch
            {
                CashCloseOutcome.Success => Results.Ok(new
                {
                    cashId = result.CashId,
                    closingAmount = result.ClosingAmount
                }),
                CashCloseOutcome.NotFound => Results.Conflict(
                    new { error = "CASH_NOT_OPEN" }),
                CashCloseOutcome.PendingOrders => Results.Conflict(new
                {
                    error = "CASH_HAS_PENDING_ORDERS",
                    pendingOrders = result.PendingOrders
                }),
                CashCloseOutcome.MachineMismatch => Results.Conflict(new
                {
                    error = "CASH_OPENED_ON_ANOTHER_MACHINE",
                    openMachineName = result.OpenMachineName
                }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "close cash");
        }
    }

    private static Task<IResult> WithdrawCashAsync(
        CashMovementRequest request,
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        AddCashMovementAsync(
            request,
            httpContext,
            repository,
            loggerFactory,
            CashMovementType.Withdrawal,
            cancellationToken);

    private static Task<IResult> SupplyCashAsync(
        CashMovementRequest request,
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        AddCashMovementAsync(
            request,
            httpContext,
            repository,
            loggerFactory,
            CashMovementType.Supply,
            cancellationToken);

    private static async Task<IResult> AddCashMovementAsync(
        CashMovementRequest request,
        HttpContext httpContext,
        IShiftWriteRepository repository,
        ILoggerFactory loggerFactory,
        CashMovementType type,
        CancellationToken cancellationToken)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        var amountError = ValidateAmount(request.Amount, "amount", allowZero: false);
        if (amountError is not null)
        {
            return amountError;
        }

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            return ValidationError("description", "Description is required.");
        }

        if (description.Length > MaximumMovementDescriptionLength)
        {
            return ValidationError(
                "description",
                $"Description must not exceed {MaximumMovementDescriptionLength} characters.");
        }

        var machineError = ValidateMachineName(request.MachineName, required: false);
        if (machineError is not null)
        {
            return machineError;
        }

        try
        {
            var result = await repository.AddCashMovementAsync(
                companyId,
                userId,
                type,
                request.Amount!.Value,
                description,
                string.IsNullOrWhiteSpace(request.MachineName) ? null : request.MachineName.Trim(),
                cancellationToken);
            return result.Outcome switch
            {
                CashMovementOutcome.Success => Results.Json(
                    new
                    {
                        movementId = result.MovementId,
                        cashId = result.CashId,
                        type = type == CashMovementType.Withdrawal ? "withdrawal" : "supply",
                        amount = result.Amount
                    },
                    statusCode: StatusCodes.Status201Created),
                CashMovementOutcome.NotFound => Results.Conflict(
                    new { error = "CASH_NOT_OPEN" }),
                CashMovementOutcome.MachineMismatch => Results.Conflict(new
                {
                    error = "CASH_OPENED_ON_ANOTHER_MACHINE",
                    openMachineName = result.OpenMachineName
                }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "cash movement");
        }
    }

    internal static IResult? ValidateAmount(decimal? amount, string field, bool allowZero)
    {
        if (amount is null)
        {
            return allowZero ? null : ValidationError(field, "Amount is required.");
        }

        if (amount < 0 || (!allowZero && amount == 0))
        {
            return ValidationError(field, "Amount must be greater than zero.");
        }

        if (amount > MaximumAmount)
        {
            return ValidationError(field, "Amount is too large.");
        }

        return null;
    }

    private static IResult? ValidateMachineName(string? machineName, bool required)
    {
        var trimmed = machineName?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return required
                ? ValidationError("machineName", "Machine name is required.")
                : null;
        }

        return trimmed.Length > MaximumMachineNameLength
            ? ValidationError(
                "machineName",
                $"Machine name must not exceed {MaximumMachineNameLength} characters.")
            : null;
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult WriteUnavailable() =>
        Results.Json(
            new { error = "PDV_SHIFT_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult ValidationError(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [message]
        });

    private static IResult MapMySqlException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("PdvShift").LogError(
            "PDV shift {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PDV_SHIFT_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "PDV_SHIFT_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "PDV_SHIFT_IN_USE" });
        }

        return WriteUnavailable();
    }
}
