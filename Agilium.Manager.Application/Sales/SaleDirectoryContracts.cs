namespace Agilium.Manager.Application.Sales;

public static class SaleStatus
{
    public const int Cancelled = 0;
    public const int Active = 1;
}

public static class SaleItemStatus
{
    public const int Cancelled = 0;
    public const int Active = 1;
    public const int Returned = 2;
}

public static class SaleFiscalDocumentType
{
    public const int Nfce = 1;
    public const int Nfe = 2;
}

public static class SaleEmissionStatus
{
    public const int NotIssued = 0;
    public const int Issued = 1;
    public const int Contingency = 2;
    public const int Cancelled = 3;
}

public static class SaleOrigin
{
    public const int Direct = 1;
    public const int Order = 2;
    public const int SiteMercado = 3;
    public const int Table = 4;
    public const int Command = 5;
    public const int Ifood = 6;
    public const int ZeDelivery = 7;
}

public static class SaleFiscalStatus
{
    public const int Issued = 1;
    public const int Contingency = 2;
    public const int Cancelled = 3;
}

public sealed record SaleListItem(
    string Id,
    int Number,
    DateTime? SoldAt,
    string? CustomerName,
    string? CustomerDocument,
    string? OperatorName,
    string? PointOfSaleName,
    int? RegisterNumber,
    int RegisterStatus,
    int? TurnNumber,
    DateTime? TurnDate,
    int Status,
    decimal Amount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    decimal Returned,
    decimal NetTotal,
    int? FiscalNumber,
    string? FiscalSeries,
    int FiscalDocumentType,
    int EmissionStatus,
    string? AccessKey,
    int Origin,
    string? CancelledBy,
    DateTime? CancelledAt,
    string? CancelReason);

public sealed record SalePage(
    IReadOnlyList<SaleListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record SaleQuery(
    string? Search,
    int? Status,
    int? EmissionStatus,
    int? DocumentType,
    DateTime? From,
    DateTime? To,
    int Page,
    int PageSize);

public sealed record SaleDetail(
    string Id,
    int Number,
    DateTime? SoldAt,
    int Status,
    string? CustomerId,
    string? CustomerName,
    string? CustomerDocument,
    decimal Amount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    decimal Returned,
    decimal NetTotal,
    decimal IbptFederal,
    decimal IbptState,
    decimal IbptMunicipal,
    decimal IbptImported,
    string? ComplementaryInfo,
    int Origin,
    int FiscalDocumentType,
    int EmissionStatus,
    int? FiscalNumber,
    string? FiscalSeries,
    string? AccessKey,
    int? RegisterNumber,
    int RegisterStatus,
    DateTime? RegisterOpenedAt,
    DateTime? RegisterClosedAt,
    decimal? RegisterOpenedAmount,
    decimal? RegisterClosedAmount,
    string? OperatorName,
    string? PointOfSaleName,
    int? TurnNumber,
    DateTime? TurnDate,
    string? CancelledBy,
    DateTime? CancelledAt,
    string? CancelReason);

public sealed record SaleItem(
    string Id,
    int Sequence,
    string? ProductId,
    string? ProductCode,
    string? ProductName,
    decimal UnitPrice,
    decimal Quantity,
    decimal ItemAmount,
    decimal Increase,
    decimal Discount,
    decimal Total,
    decimal? AverageCost,
    int Status);

public sealed record SaleItemPage(
    IReadOnlyList<SaleItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record SaleItemQuery(
    string? Search,
    int Page,
    int PageSize);

public sealed record SalePayment(
    string Id,
    string? CurrencyId,
    string? CurrencyName,
    string? VoucherId,
    string? VoucherCode,
    decimal Paid,
    decimal Change,
    int? Installments,
    string? Nsu);

public sealed record SaleFiscalInfo(
    int? DocumentType,
    int? FiscalStatus,
    DateTime? IssuedAt,
    int? FiscalNumber,
    string? FiscalSeries,
    string? AccessKey,
    bool HasXml);

public sealed record SaleReceipt(string? Text);

public sealed record SaleReceiptResult(
    SaleReceiptOutcome Outcome,
    SaleReceipt? Receipt = null);

public enum SaleReceiptOutcome
{
    Success,
    SaleNotFound,
    ReceiptNotFound
}

public enum SaleCancelOutcome
{
    Success,
    NotFound,
    NotActive,
    CashRegisterClosed,
    FiscalDocumentPresent
}

public sealed record SaleCancelResult(SaleCancelOutcome Outcome);

public interface ISaleRepository
{
    Task<SalePage> GetPageAsync(
        long companyId,
        SaleQuery query,
        CancellationToken cancellationToken);

    Task<SaleDetail?> GetByIdAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken);

    Task<SaleItemPage?> GetItemsAsync(
        long companyId,
        long saleId,
        SaleItemQuery query,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SalePayment>?> GetPaymentsAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken);

    Task<SaleFiscalInfo?> GetFiscalAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken);

    Task<SaleReceiptResult> GetReceiptAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken);

    Task<SaleCancelResult> CancelAsync(
        long companyId,
        long saleId,
        long userId,
        string reason,
        CancellationToken cancellationToken);
}
