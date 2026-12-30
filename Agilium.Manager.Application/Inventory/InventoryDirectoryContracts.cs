namespace Agilium.Manager.Application.Inventory;

public sealed record InventoryListItem(
    string StockId,
    string Description,
    int Type,
    double Capacity,
    int Status,
    long ProductCount);

public sealed record InventoryPage(
    IReadOnlyList<InventoryListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record InventoryQuery(
    string? Search,
    int? Status,
    int? Type,
    int Page,
    int PageSize);

public sealed record InventoryDetail(
    string StockId,
    string Description,
    int Type,
    double Capacity,
    int Status,
    long ProductCount);

public sealed record InventoryWriteInput(
    string Description,
    int? Type,
    double? Capacity,
    int? Status);

public sealed record InventoryProduct(
    string ProductId,
    string Code,
    string Name,
    double Quantity,
    double AverageCost,
    double LastPurchasePrice);

public sealed record InventoryMovement(
    string Id,
    DateTime? MovedAt,
    string? ProductCode,
    string? ProductName,
    int Type,
    double Quantity,
    string? UserName,
    string? Description);

public sealed record InventoryComposition(
    string Id,
    string? ProductCode,
    string? ProductName,
    string? ComponentCode,
    string? ComponentName,
    double Quantity,
    double Price);

public sealed record InventoryProductPage(
    IReadOnlyList<InventoryProduct> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record InventoryMovementPage(
    IReadOnlyList<InventoryMovement> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record InventoryCompositionPage(
    IReadOnlyList<InventoryComposition> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record InventoryRecordQuery(
    string? Search,
    int Page,
    int PageSize);

public enum InventoryWriteOutcome
{
    Success,
    NotFound,
    InUse,
    Unavailable
}

public sealed record InventoryWriteResult(
    InventoryWriteOutcome Outcome,
    string? StockId = null);

public interface IInventoryRepository
{
    Task<InventoryPage> GetPageAsync(
        long companyId,
        InventoryQuery query,
        CancellationToken cancellationToken);

    Task<InventoryDetail?> GetByIdAsync(
        long companyId,
        long stockId,
        CancellationToken cancellationToken);

    Task<InventoryWriteResult> CreateAsync(
        long companyId,
        InventoryWriteInput input,
        CancellationToken cancellationToken);

    Task<InventoryWriteResult> UpdateAsync(
        long companyId,
        long stockId,
        InventoryWriteInput input,
        CancellationToken cancellationToken);

    Task<InventoryWriteResult> DeleteAsync(
        long companyId,
        long stockId,
        CancellationToken cancellationToken);

    Task<InventoryProductPage?> GetProductsAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken);

    Task<InventoryMovementPage?> GetMovementsAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken);

    Task<InventoryCompositionPage?> GetCompositionAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken);
}
