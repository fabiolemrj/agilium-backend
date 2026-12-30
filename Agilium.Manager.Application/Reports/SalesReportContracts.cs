namespace Agilium.Manager.Application.Reports;

public static class SalesReportStatus
{
    public const int Cancelled = 0;
    public const int Active = 1;
}

public static class SalesReportItemStatus
{
    public const int Cancelled = 0;
    public const int Active = 1;
    public const int Returned = 2;
}

public static class SalesReportRules
{
    public const int MaximumSearchLength = 100;
    public const int MaximumTurnNumber = 9_999_999;

    public static string StatusLabel(int status) => status switch
    {
        SalesReportStatus.Active => "Ativa",
        SalesReportStatus.Cancelled => "Cancelada",
        _ => "Indefinido"
    };

    public static string ItemStatusLabel(int status) => status switch
    {
        SalesReportItemStatus.Active => "Ativo",
        SalesReportItemStatus.Cancelled => "Cancelado",
        SalesReportItemStatus.Returned => "Devolvido",
        _ => "Indefinido"
    };
}

public sealed record SalesReportQuery(
    DateTime DateFrom,
    DateTime DateTo,
    long? EmployeeId,
    int? TurnNumber,
    IReadOnlyList<int> Statuses,
    int Page,
    int PageSize);

public sealed record SalesReportSaleItem(
    int Sequence,
    string? ProductName,
    decimal UnitPrice,
    decimal Quantity,
    decimal Total,
    int Status);

public sealed record SalesReportPayment(
    string? CurrencyName,
    decimal Amount);

public sealed record SalesReportSale(
    string SaleId,
    int Number,
    DateTime? SoldAt,
    int Status,
    decimal Amount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    decimal Returned,
    decimal NetTotal,
    int? RegisterNumber,
    string? OperatorName,
    string? PointOfSaleName,
    string? CustomerName,
    string? CustomerDocument,
    int? TurnNumber,
    DateOnly? TurnDate,
    string? CancelledBy,
    DateTime? CancelledAt,
    IReadOnlyList<SalesReportSaleItem> Items,
    IReadOnlyList<SalesReportPayment> Payments);

public sealed record SalesReportSummary(
    long Count,
    decimal Amount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    decimal Returned,
    decimal NetTotal);

public sealed record SalesReportCurrencyTotal(
    string CurrencyName,
    decimal Total);

public sealed record SalesReportResult(
    DateOnly DateFrom,
    DateOnly DateTo,
    string? CompanyName,
    SalesReportSummary Summary,
    IReadOnlyList<SalesReportCurrencyTotal> Currencies,
    IReadOnlyList<SalesReportSale> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record SalesReportEmployeeOption(
    string EmployeeId,
    string Name);

public sealed record SalesReportLookups(
    IReadOnlyList<SalesReportEmployeeOption> Employees);

public interface ISalesReportRepository
{
    Task<SalesReportResult> GetAsync(
        long companyId,
        SalesReportQuery query,
        bool detailed,
        CancellationToken cancellationToken);

    Task<SalesReportLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);
}
