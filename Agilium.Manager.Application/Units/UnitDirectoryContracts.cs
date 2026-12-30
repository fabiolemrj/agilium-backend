namespace Agilium.Manager.Application.Units;

public sealed record UnitListItem(
    string UnitId,
    string Sigla,
    string Description,
    int Status);

public sealed record UnitPage(
    IReadOnlyList<UnitListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record UnitQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record UnitDetail(
    string UnitId,
    string Sigla,
    string Description,
    int Status);

public sealed record UnitWriteInput(
    string Sigla,
    string Description,
    int? Status);

public enum UnitWriteOutcome
{
    Success,
    NotFound,
    SiglaInUse,
    InUse,
    Unavailable
}

public sealed record UnitWriteResult(
    UnitWriteOutcome Outcome,
    string? UnitId = null);

public interface IUnitRepository
{
    Task<UnitPage> GetPageAsync(UnitQuery query, CancellationToken cancellationToken);

    Task<UnitDetail?> GetByIdAsync(long unitId, CancellationToken cancellationToken);

    Task<UnitWriteResult> CreateAsync(UnitWriteInput input, CancellationToken cancellationToken);

    Task<UnitWriteResult> UpdateAsync(
        long unitId,
        UnitWriteInput input,
        CancellationToken cancellationToken);

    Task<UnitWriteResult> DeleteAsync(long unitId, CancellationToken cancellationToken);
}
