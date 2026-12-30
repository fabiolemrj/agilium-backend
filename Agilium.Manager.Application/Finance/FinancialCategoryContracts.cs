namespace Agilium.Manager.Application.Finance;

public sealed record FinancialCategoryItem(
    string Id,
    string Name,
    int Status);

public sealed record FinancialCategoryPage(
    FinancialCategoryItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record FinancialCategoryQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record FinancialCategoryWriteInput(
    string Name,
    int? Status);

public enum FinancialCategoryOutcome
{
    Success,
    NotFound,
    InUse,
    Conflict,
    Unavailable
}

public sealed record FinancialCategoryWriteResult(
    FinancialCategoryOutcome Outcome,
    string? Id = null);

public interface IFinancialCategoryRepository
{
    Task<FinancialCategoryPage> GetPageAsync(
        FinancialCategoryQuery query,
        CancellationToken cancellationToken);

    Task<FinancialCategoryItem?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken);

    Task<FinancialCategoryWriteResult> CreateAsync(
        FinancialCategoryWriteInput input,
        CancellationToken cancellationToken);

    Task<FinancialCategoryWriteResult> UpdateAsync(
        long categoryId,
        FinancialCategoryWriteInput input,
        CancellationToken cancellationToken);

    Task<FinancialCategoryWriteResult> DeleteAsync(
        long categoryId,
        CancellationToken cancellationToken);
}
