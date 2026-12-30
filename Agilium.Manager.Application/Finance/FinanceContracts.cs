namespace Agilium.Manager.Application.Finance;

public sealed record FinanceEntry(
    string Id,
    DateOnly? DueDate,
    DateOnly? PaymentDate,
    string PartyName,
    string Description,
    int Installment,
    int TotalInstallments,
    decimal BaseAmount,
    decimal DiscountAmount,
    decimal AdditionAmount,
    decimal TotalAmount,
    string? AccountPlanName,
    string? CategoryName,
    string Status,
    string Kind,
    DateOnly? CreatedDate,
    string? ParentId);

public sealed record FinanceSummary(
    decimal TotalAmount,
    decimal OverdueAmount,
    decimal DueTodayAmount,
    decimal ConsolidatedAmount);

public sealed record FinancePage(
    IReadOnlyList<FinanceEntry> Items,
    int Page,
    int PageSize,
    long TotalCount,
    FinanceSummary Summary);

public sealed record FinanceQuery(
    string? Search,
    int? Status,
    DateOnly? DueFrom,
    DateOnly? DueTo,
    DateOnly? PaymentFrom,
    DateOnly? PaymentTo,
    int Page,
    int PageSize);

public interface IFinanceRepository
{
    Task<FinancePage> GetPayablesAsync(
        long companyId,
        FinanceQuery query,
        CancellationToken cancellationToken);

    Task<FinancePage> GetReceivablesAsync(
        long companyId,
        FinanceQuery query,
        CancellationToken cancellationToken);

    Task<FinanceEntryDetails?> GetDetailsAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken);

    Task<FinanceLookups> GetLookupsAsync(
        FinanceKind kind,
        CancellationToken cancellationToken);

    Task<FinanceWriteResult> CreateAsync(
        FinanceKind kind,
        FinanceEntryInput input,
        long companyId,
        long userId,
        CancellationToken cancellationToken);

    Task<FinanceWriteResult> UpdateAsync(
        FinanceKind kind,
        long companyId,
        long id,
        FinanceEntryInput input,
        CancellationToken cancellationToken);

    Task<FinanceWriteResult> DeleteAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken);

    Task<FinanceWriteResult> ConsolidateAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken);

    Task<FinanceWriteResult> ReopenAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken);

    Task<FinanceInstallmentResult> CreateInstallmentsAsync(
        FinanceKind kind,
        long companyId,
        long id,
        int installments,
        long userId,
        CancellationToken cancellationToken);
}
