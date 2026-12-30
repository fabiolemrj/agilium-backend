namespace Agilium.Manager.Application.InventoryCounts;

public static class InventoryCountStatus
{
    public const int Cancelled = 0;
    public const int Open = 1;
    public const int InProgress = 2;
    public const int Finished = 3;
}

public static class InventoryCountAnalysisType
{
    public const int Manual = 1;
    public const int App = 2;
}

public sealed record InventoryCountListItem(
    string Id,
    string Code,
    string Description,
    DateTime? Date,
    int Status,
    int AnalysisType,
    string StockId,
    string StockDescription,
    int ItemCount,
    int AnalyzedCount);

public sealed record InventoryCountPage(
    IReadOnlyList<InventoryCountListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record InventoryCountQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record InventoryCountDetail(
    string Id,
    string Code,
    string Description,
    DateTime? Date,
    int Status,
    int AnalysisType,
    string StockId,
    string StockDescription,
    string? Observation,
    int ItemCount,
    int AnalyzedCount);

public sealed record InventoryCountWriteInput(
    string Description,
    long StockId,
    DateTime? Date,
    int? AnalysisType,
    string? Observation);

public sealed record InventoryCountItem(
    string Id,
    string ProductId,
    string ProductCode,
    string ProductName,
    string? GroupName,
    string? AnalysisUser,
    DateTime? AnalyzedAt,
    double? AnalyzedQuantity,
    double? StockQuantity,
    double? AverageCost,
    double Difference,
    string Balance);

public sealed record InventoryCountItemPage(
    IReadOnlyList<InventoryCountItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record InventoryCountItemQuery(
    string? Search,
    int Page,
    int PageSize);

public sealed record InventoryCountStockOption(
    string StockId,
    string Description);

public sealed record InventoryCountGroupOption(
    string GroupId,
    string Name);

public sealed record InventoryCountLookups(
    IReadOnlyList<InventoryCountStockOption> Stocks,
    IReadOnlyList<InventoryCountGroupOption> Groups);

public sealed record InventoryCountProductOption(
    string ProductId,
    string Code,
    string Name,
    string? GroupName);

public enum InventoryCountWriteOutcome
{
    Success,
    NotFound,
    ItemNotFound,
    NotEditable,
    NotOpen,
    NotInProgress,
    PendingItems,
    StockNotFound,
    ProductNotFound,
    ItemAlreadyExists,
    BlockedProduct,
    Unavailable
}

public sealed record InventoryCountWriteResult(
    InventoryCountWriteOutcome Outcome,
    string? Id = null,
    int? Count = null);

public interface IInventoryCountRepository
{
    Task<InventoryCountPage> GetPageAsync(
        long companyId,
        InventoryCountQuery query,
        CancellationToken cancellationToken);

    Task<InventoryCountDetail?> GetByIdAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken);

    Task<InventoryCountLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);

    Task<InventoryCountProductOption[]?> SearchProductsAsync(
        long companyId,
        long countId,
        string? search,
        long? groupId,
        CancellationToken cancellationToken);

    Task<InventoryCountItemPage?> GetItemsAsync(
        long companyId,
        long countId,
        InventoryCountItemQuery query,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> CreateAsync(
        long companyId,
        InventoryCountWriteInput input,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> UpdateAsync(
        long companyId,
        long countId,
        InventoryCountWriteInput input,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> CancelAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> StartAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> RefreshStockQuantitiesAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> FinishAsync(
        long companyId,
        long countId,
        long userId,
        string userName,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> AddItemsAsync(
        long companyId,
        long countId,
        long userId,
        IReadOnlyList<long> productIds,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> AddStockItemsAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> UpdateItemAsync(
        long companyId,
        long countId,
        long itemId,
        long userId,
        double quantity,
        CancellationToken cancellationToken);

    Task<InventoryCountWriteResult> RemoveItemAsync(
        long companyId,
        long countId,
        long itemId,
        CancellationToken cancellationToken);
}
