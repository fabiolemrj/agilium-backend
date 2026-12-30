namespace Agilium.Manager.Application.Returns;

public sealed record ReturnListItem(
    string ReturnId,
    string Code,
    int Status,
    DateTime? CreatedAt,
    double Total,
    string? Observation,
    string? SaleId,
    string? SaleNumber,
    DateTime? SaleAt,
    string? CashierNumber,
    string? ClientName,
    string? ReasonName,
    string? VoucherId,
    string? VoucherCode);

public sealed record ReturnPage(
    IReadOnlyList<ReturnListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ReturnQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record ReturnItem(
    string Id,
    string SaleItemId,
    int SaleSequence,
    string ProductCode,
    string ProductName,
    double Quantity,
    double Value);

public sealed record ReturnSaleItem(
    string SaleItemId,
    int Sequence,
    string ProductCode,
    string ProductName,
    double SoldQuantity,
    double SoldTotal,
    int Status,
    double ReturnedQuantity,
    double ReturnedValue,
    bool Selected);

public sealed record ReturnDetail(
    string ReturnId,
    string Code,
    int Status,
    DateTime? CreatedAt,
    double Total,
    string? Observation,
    string? SaleId,
    string? SaleNumber,
    DateTime? SaleAt,
    string? CashierNumber,
    string? ClientId,
    string? ClientName,
    string? ReasonId,
    string? ReasonName,
    string? VoucherId,
    string? VoucherCode,
    IReadOnlyList<ReturnItem> Items,
    IReadOnlyList<ReturnSaleItem> SaleItems);

public sealed record ReturnReason(
    string Id,
    string Name);

public sealed record ReturnSaleOption(
    string Id,
    string? Number,
    string? CashierNumber,
    DateTime? OccurredAt,
    double Total,
    string? ClientId,
    string? ClientName);

public sealed record ReturnLookups(
    ReturnReason[] Reasons,
    ReturnSaleOption[] Sales);

public sealed record ReturnSaleItems(
    ReturnSaleOption Sale,
    ReturnSaleItem[] Items);

public sealed record ReturnVoucher(
    string Id,
    string? Code,
    string? Barcode,
    int Type,
    int Status,
    double Value,
    DateTime? CreatedAt);

public sealed record ReturnVoucherInfo(
    bool Generated,
    ReturnVoucher? Voucher);

public sealed record ReturnItemInput(
    long SaleItemId,
    double Quantity,
    double Value);

public sealed record ReturnWriteInput(
    long SaleId,
    long ReasonId,
    string? Observation,
    IReadOnlyList<ReturnItemInput> Items);

public enum ReturnWriteOutcome
{
    Success,
    NotFound,
    NotOpen,
    NotRealized,
    VoucherExists,
    InvalidSale,
    InvalidReason,
    InvalidItem,
    WithoutStock,
    ItemNotActive,
    Conflict,
    Unavailable
}

public sealed record ReturnWriteResult(
    ReturnWriteOutcome Outcome,
    string? ReturnId = null,
    string? VoucherCode = null,
    string? VoucherBarcode = null,
    double VoucherValue = 0,
    string? Field = null);

public interface IReturnRepository
{
    Task<ReturnPage> GetPageAsync(
        long companyId,
        ReturnQuery query,
        CancellationToken cancellationToken);

    Task<ReturnDetail?> GetByIdAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken);

    Task<ReturnLookups> GetLookupsAsync(
        long companyId,
        DateTime? date,
        CancellationToken cancellationToken);

    Task<ReturnSaleItems?> GetSaleItemsAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken);

    Task<ReturnItem[]?> GetItemsAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken);

    Task<ReturnSaleItem[]?> GetReturnSaleItemsAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken);

    Task<ReturnVoucherInfo?> GetVoucherAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken);

    Task<ReturnWriteResult> CreateAsync(
        long companyId,
        ReturnWriteInput input,
        CancellationToken cancellationToken);

    Task<ReturnWriteResult> UpdateAsync(
        long companyId,
        long returnId,
        ReturnWriteInput input,
        CancellationToken cancellationToken);

    Task<ReturnWriteResult> CancelAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken);

    Task<ReturnWriteResult> RealizeAsync(
        long companyId,
        string userName,
        long returnId,
        CancellationToken cancellationToken);

    Task<ReturnWriteResult> GenerateVoucherAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken);
}
