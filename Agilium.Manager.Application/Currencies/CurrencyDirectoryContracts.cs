namespace Agilium.Manager.Application.Currencies;

public sealed record CurrencyItem(
    string CurrencyId,
    string Code,
    string Name,
    int Status,
    int DocumentType,
    int Type,
    double? Rate,
    int ChangeStatus,
    string? ShortcutKey,
    string ButtonColor,
    string FontColor);

public sealed record CurrencyPage(
    CurrencyItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record CurrencyQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record CurrencyWriteInput(
    string? Code,
    string Name,
    int Status,
    int DocumentType,
    int Type,
    double? Rate,
    int ChangeStatus,
    string? ShortcutKey,
    string ButtonColor,
    string FontColor);

public enum CurrencyOutcome
{
    Success,
    NotFound,
    InUse,
    CodeInUse,
    ShortcutInUse,
    Conflict
}

public sealed record CurrencyWriteResult(
    CurrencyOutcome Outcome,
    string? Id = null,
    string? ConflictName = null);

public interface ICurrencyRepository
{
    Task<CurrencyPage> GetPageAsync(
        long companyId,
        CurrencyQuery query,
        CancellationToken cancellationToken);

    Task<CurrencyItem?> GetByIdAsync(
        long companyId,
        long currencyId,
        CancellationToken cancellationToken);

    Task<CurrencyWriteResult> CreateAsync(
        long companyId,
        CurrencyWriteInput input,
        CancellationToken cancellationToken);

    Task<CurrencyWriteResult> UpdateAsync(
        long companyId,
        long currencyId,
        CurrencyWriteInput input,
        CancellationToken cancellationToken);

    Task<CurrencyWriteResult> DeleteAsync(
        long companyId,
        long currencyId,
        CancellationToken cancellationToken);
}
