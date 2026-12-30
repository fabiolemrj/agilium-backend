namespace Agilium.Manager.Application.Returns;

public sealed record ReturnReasonItem(
    string Id,
    string Name,
    int Status,
    long ReturnCount);

public sealed record ReturnReasonPage(
    ReturnReasonItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ReturnReasonQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record ReturnReasonWriteInput(
    string Name,
    int? Status);

public enum ReturnReasonOutcome
{
    Success,
    NotFound,
    InUse,
    Conflict,
    Unavailable
}

public sealed record ReturnReasonWriteResult(
    ReturnReasonOutcome Outcome,
    string? Id = null);

public interface IReturnReasonRepository
{
    Task<ReturnReasonPage> GetPageAsync(
        long companyId,
        ReturnReasonQuery query,
        CancellationToken cancellationToken);

    Task<ReturnReasonItem?> GetByIdAsync(
        long companyId,
        long reasonId,
        CancellationToken cancellationToken);

    Task<ReturnReasonWriteResult> CreateAsync(
        long companyId,
        ReturnReasonWriteInput input,
        CancellationToken cancellationToken);

    Task<ReturnReasonWriteResult> UpdateAsync(
        long companyId,
        long reasonId,
        ReturnReasonWriteInput input,
        CancellationToken cancellationToken);

    Task<ReturnReasonWriteResult> DeleteAsync(
        long companyId,
        long reasonId,
        CancellationToken cancellationToken);
}
