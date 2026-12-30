namespace Agilium.Manager.Application.Finance;

public enum FinanceKind
{
    Payable,
    Receivable
}

public sealed record FinanceEntryDetails(
    string Id,
    string? ParentId,
    string PartyId,
    string Description,
    decimal BaseAmount,
    decimal DiscountAmount,
    decimal AdditionAmount,
    decimal TotalAmount,
    string? AccountPlanId,
    string? CategoryId,
    string? Notes,
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    DateOnly? PaymentDate,
    int Installment,
    string Status,
    string Kind,
    string? CompanyId);

public sealed record FinanceEntryInput(
    long PartyId,
    string Description,
    decimal BaseAmount,
    decimal DiscountAmount,
    decimal AdditionAmount,
    long CategoryId,
    long? AccountPlanId,
    DateOnly DueDate,
    string? Notes,
    string? InvoiceNumber,
    DateOnly? InvoiceDate,
    int Kind);

public sealed record FinanceLookupItem(string Id, string Name);

public sealed record FinanceLookups(
    IReadOnlyList<FinanceLookupItem> Parties,
    IReadOnlyList<FinanceLookupItem> Categories,
    IReadOnlyList<FinanceLookupItem> Accounts);

public enum FinanceWriteOutcome
{
    Success,
    NotFound,
    Consolidated,
    InvalidParty,
    InvalidCategory,
    InvalidAccountPlan,
    AlreadyConsolidated,
    NotConsolidated,
    InstallmentNotRoot,
    InstallmentLocked
}

public sealed record FinanceWriteResult(
    FinanceWriteOutcome Outcome,
    string? Id,
    DateOnly? PaymentDate = null,
    string? AccountingEntryId = null);

public sealed record FinanceInstallmentResult(
    FinanceWriteOutcome Outcome,
    string? Id,
    int Created,
    int TotalInstallments);
