using Agilium.PDV.Application.Operator;

namespace Agilium.PDV.Application.Shift;

public enum TurnOpenOutcome
{
    Success,
    AlreadyOpen
}

public sealed record TurnOpenResult(
    TurnOpenOutcome Outcome,
    OpenTurnStatus? Turn = null);

public enum TurnCloseOutcome
{
    Success,
    NotFound,
    HasOpenCash
}

public sealed record TurnCloseResult(
    TurnCloseOutcome Outcome,
    string? TurnId = null,
    int? Number = null);

public enum CashOpenOutcome
{
    Success,
    OperatorWithoutEmployee,
    TurnNotOpen,
    CashAlreadyOpen,
    PdvNotFound
}

public sealed record CashOpenResult(
    CashOpenOutcome Outcome,
    string? CashId = null,
    string? TurnId = null,
    string? PdvId = null,
    string? FuncId = null,
    int? Number = null,
    decimal? OpeningAmount = null,
    decimal? OpeningSupply = null);

public enum CashCloseOutcome
{
    Success,
    NotFound,
    PendingOrders,
    MachineMismatch
}

public sealed record CashCloseResult(
    CashCloseOutcome Outcome,
    string? CashId = null,
    decimal? ClosingAmount = null,
    int? PendingOrders = null,
    string? OpenMachineName = null);

public enum CashMovementType
{
    Withdrawal = 1,
    Supply = 2
}

public enum CashMovementOutcome
{
    Success,
    NotFound,
    MachineMismatch
}

public sealed record CashMovementResult(
    CashMovementOutcome Outcome,
    string? MovementId = null,
    string? CashId = null,
    int? Type = null,
    decimal? Amount = null,
    string? OpenMachineName = null);

public interface IShiftWriteRepository
{
    Task<TurnOpenResult> OpenTurnAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken);

    Task<TurnCloseResult> CloseTurnAsync(
        long companyId,
        long userId,
        string? observations,
        CancellationToken cancellationToken);

    Task<CashOpenResult> OpenCashAsync(
        long companyId,
        long userId,
        string machineName,
        CancellationToken cancellationToken);

    Task<CashCloseResult> CloseCashAsync(
        long companyId,
        long userId,
        decimal? finalWithdrawalAmount,
        string? finalWithdrawalDescription,
        string? machineName,
        CancellationToken cancellationToken);

    Task<CashMovementResult> AddCashMovementAsync(
        long companyId,
        long userId,
        CashMovementType type,
        decimal amount,
        string description,
        string? machineName,
        CancellationToken cancellationToken);
}
