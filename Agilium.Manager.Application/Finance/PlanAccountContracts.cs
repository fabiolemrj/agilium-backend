namespace Agilium.Manager.Application.Finance;

public sealed record PlanAccountItem(
    string Id,
    string? ParentId,
    string Code,
    string Name,
    string Type,
    int Status,
    decimal Balance,
    bool HasChildren,
    int Depth,
    bool Selectable);

public sealed record PlanAccountPage(
    IReadOnlyList<PlanAccountItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record PlanAccountQuery(
    string? Search,
    int? Status,
    int? Type,
    long? ParentId,
    int Page,
    int PageSize);

public sealed record PlanAccountMovement(
    string Id,
    string AccountId,
    string AccountCode,
    string AccountName,
    string? CreatedAt,
    DateOnly? ReferenceDate,
    int? YearMonth,
    string Description,
    decimal Amount,
    string Type,
    int Status);

public sealed record PlanAccountMovementsPage(
    IReadOnlyList<PlanAccountMovement> Items,
    int Page,
    int PageSize,
    long TotalCount,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal Balance);

public sealed record PlanAccountMovementsQuery(
    DateOnly? From,
    DateOnly? To,
    int Page,
    int PageSize);

public sealed record PlanAccountWriteInput(
    string? ParentId,
    string? Code,
    string Name,
    int? Type,
    int? Status);

public enum PlanAccountOutcome
{
    Success,
    NotFound,
    ParentNotFound,
    ParentNotActive,
    InvalidParent,
    InvalidType,
    InvalidCode,
    CodeInUse,
    HasChildren,
    InUse
}

public sealed record PlanAccountWriteResult(
    PlanAccountOutcome Outcome,
    string? Id = null,
    string? Code = null);

public sealed record PlanAccountRefreshResult(
    PlanAccountOutcome Outcome,
    int UpdatedAccounts = 0);

public interface IPlanAccountRepository
{
    Task<PlanAccountPage> GetPageAsync(
        long companyId,
        PlanAccountQuery query,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PlanAccountItem>> GetTreeAsync(
        long companyId,
        int? status,
        bool selectableOnly,
        CancellationToken cancellationToken);

    Task<PlanAccountItem?> GetByIdAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken);

    Task<PlanAccountMovementsPage?> GetMovementsAsync(
        long companyId,
        long accountId,
        PlanAccountMovementsQuery query,
        CancellationToken cancellationToken);

    Task<PlanAccountWriteResult> CreateAsync(
        long companyId,
        PlanAccountWriteInput input,
        CancellationToken cancellationToken);

    Task<PlanAccountWriteResult> UpdateAsync(
        long companyId,
        long accountId,
        PlanAccountWriteInput input,
        CancellationToken cancellationToken);

    Task<PlanAccountWriteResult> DeleteAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken);

    Task<PlanAccountRefreshResult> RefreshBalanceAsync(
        long companyId,
        long accountId,
        CancellationToken cancellationToken);
}
