namespace Agilium.Manager.Application.Cash;

public sealed record CashRegisterItem(
    string Id,
    int Number,
    string Status,
    string OperatorName,
    int? ShiftNumber,
    string PointOfSaleName,
    DateTime? OpenedAt,
    decimal OpeningAmount,
    DateTime? ClosedAt,
    decimal ClosingAmount);

public sealed record CashRegisterPage(
    CashRegisterItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record CashRegisterQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record CashSaleItem(
    string Id,
    int Number,
    DateTime? SoldAt,
    decimal Amount,
    decimal AdditionAmount,
    decimal DiscountAmount,
    decimal TotalAmount,
    string Status,
    string? CustomerName,
    string? CustomerDocument);

public sealed record CashSalePage(
    CashSaleItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record CashMovementItem(
    string Id,
    string Type,
    string Description,
    decimal Amount,
    string Status);

public sealed record CashMovementPage(
    CashMovementItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record CashCoinItem(
    string Id,
    string CurrencyName,
    decimal OriginalAmount,
    decimal? CorrectedAmount,
    string? CorrectionUserName,
    DateTime? CorrectedAt);

public enum CashCoinCorrectionOutcome
{
    Success,
    CashRegisterNotFound,
    CoinNotFound,
    Conflict,
    Unavailable
}

public sealed record CashCoinCorrectionResult(
    CashCoinCorrectionOutcome Outcome,
    CashCoinItem? Coin = null);

public sealed record CashCoinPage(
    CashCoinItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ShiftItem(
    string Id,
    int? Number,
    DateOnly? Date,
    DateTime? OpenedAt,
    DateTime? ClosedAt,
    string CompanyName,
    string? OpenedBy,
    string? ClosedBy,
    string? Notes);

public sealed record ShiftPage(
    ShiftItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ShiftQuery(
    string? Search,
    DateOnly? DateFrom,
    DateOnly? DateTo,
    int Page,
    int PageSize);

public enum ShiftWriteOutcome
{
    Success,
    AlreadyOpen,
    NotFound,
    AlreadyClosed,
    HasOpenCash,
    Conflict,
    ReferenceMissing,
    Unavailable
}

public sealed record ShiftWriteResult(
    ShiftWriteOutcome Outcome,
    string? Id = null,
    int? Number = null);

public interface ICashRepository
{
    Task<CashRegisterPage> GetCashRegistersAsync(
        long companyId,
        CashRegisterQuery query,
        CancellationToken cancellationToken);

    Task<CashRegisterItem?> GetCashRegisterAsync(
        long companyId,
        long cashRegisterId,
        CancellationToken cancellationToken);

    Task<CashSalePage?> GetSalesAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<CashMovementPage?> GetMovementsAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<CashCoinPage?> GetCoinsAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<CashCoinCorrectionResult> CorrectCoinAsync(
        long companyId,
        long userId,
        long cashRegisterId,
        long coinId,
        decimal correctedAmount,
        CancellationToken cancellationToken);

    Task<ShiftPage> GetShiftsAsync(
        long companyId,
        ShiftQuery query,
        CancellationToken cancellationToken);

    Task<ShiftItem?> GetOpenShiftAsync(
        long companyId,
        CancellationToken cancellationToken);

    Task<ShiftWriteResult> OpenShiftAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken);

    Task<ShiftWriteResult> CloseShiftAsync(
        long companyId,
        long userId,
        long shiftId,
        string? observations,
        CancellationToken cancellationToken);
}
