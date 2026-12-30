namespace Agilium.Manager.Application.Reports;

public static class StockPositionRules
{
    public const string BelowMinimum = "Abaixo do mínimo";
    public const string Normal = "Normal";
    public const int DefaultPageSize = 50;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;

    public static string Situation(double quantity, double minimumQuantity) =>
        quantity < minimumQuantity ? BelowMinimum : Normal;
}

public sealed record StockPositionQuery(
    long StockId,
    long? GroupId,
    bool OnlyBelowMinimum,
    int Page,
    int PageSize);

public sealed record StockPositionItem(
    string ProductId,
    string ProductCode,
    string ProductName,
    string? GroupName,
    double Quantity,
    double AverageCost,
    double FinancialValue,
    double MinimumQuantity,
    bool BelowMinimum,
    string Situation);

public sealed record StockPositionSummary(
    long ProductCount,
    double TotalQuantity,
    double TotalFinancialValue);

public sealed record StockPositionResult(
    string StockId,
    string StockDescription,
    int StockType,
    string? CompanyName,
    StockPositionSummary Summary,
    IReadOnlyList<StockPositionItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record StockPositionStockOption(
    string StockId,
    string Description,
    int Type);

public sealed record StockPositionGroupOption(
    string GroupId,
    string Name);

public sealed record StockPositionLookups(
    IReadOnlyList<StockPositionStockOption> Stocks,
    IReadOnlyList<StockPositionGroupOption> Groups);

public interface IStockPositionRepository
{
    Task<StockPositionResult?> GetAsync(
        long companyId,
        StockPositionQuery query,
        CancellationToken cancellationToken);

    Task<StockPositionLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);
}
