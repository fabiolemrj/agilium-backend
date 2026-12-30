namespace Agilium.Manager.Application.Purchases;

public sealed record PurchaseListItem(
    string PurchaseId,
    string Code,
    int Status,
    DateTime? PurchasedAt,
    DateTime? CreatedAt,
    string? SupplierId,
    string? SupplierName,
    DateTime? ShiftDate,
    string? ShiftNumber,
    string? InvoiceNumber,
    string? InvoiceSerie,
    int DocumentType,
    double TotalProducts,
    double Total,
    bool Imported,
    int ItemsCount,
    int PendingItemsCount);

public sealed record PurchasePage(
    IReadOnlyList<PurchaseListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record PurchaseQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record PurchaseItemDetail(
    string ItemId,
    string? ProductId,
    string? ProductCode,
    string? ProductName,
    string Description,
    string Unit,
    double Quantity,
    double Relation,
    double UnitPrice,
    double Total,
    double CostPrice,
    string? StockId,
    string? StockName,
    int Cfop,
    string? Ean,
    string? Ncm,
    string? Cest,
    DateTime? Validity,
    double NewSalePrice,
    int? ProductStatus);

public sealed record PurchaseDetail(
    string PurchaseId,
    string Code,
    int Status,
    DateTime? PurchasedAt,
    DateTime? CreatedAt,
    string? SupplierId,
    string? SupplierName,
    string? ShiftId,
    DateTime? ShiftDate,
    string? ShiftNumber,
    int DocumentType,
    DateTime? InvoiceDate,
    string? InvoiceNumber,
    string? InvoiceSerie,
    string? InvoiceKey,
    int Cfop,
    double IcmsWithheld,
    double Icms,
    double Ipi,
    double Freight,
    double Insurance,
    double Others,
    double Discount,
    double Exemption,
    double TotalProducts,
    double Total,
    string? Observation,
    bool Imported,
    int ManifestStatus,
    bool HasXml,
    IReadOnlyList<PurchaseItemDetail> Items);

public sealed record PurchaseFiscalInfo(
    string PurchaseId,
    int ManifestStatus,
    bool HasXml,
    string? InvoiceKey,
    string? InvoiceNumber,
    string? InvoiceSerie,
    DateTime? InvoiceDate);

public sealed record PurchaseSupplierOption(
    string Id,
    string Name);

public sealed record PurchaseShiftOption(
    string Id,
    DateTime? Date,
    string? Number,
    string Label);

public sealed record PurchaseStockOption(
    string Id,
    string Description);

public sealed record PurchaseUnitOption(
    string Sigla,
    string? Description);

public sealed record PurchaseLookups(
    PurchaseSupplierOption[] Suppliers,
    PurchaseShiftOption[] Shifts,
    PurchaseStockOption[] Stocks,
    PurchaseUnitOption[] Units);

public sealed record PurchaseProductOption(
    string Id,
    string Code,
    string Name,
    double Relation,
    double Price);

public sealed record PurchaseItemInput(
    long? ProductId,
    string Description,
    string Unit,
    double Quantity,
    double? Relation,
    double UnitPrice,
    long? StockId,
    int? Cfop,
    string? Ean,
    string? Ncm,
    string? Cest,
    double? NewSalePrice);

public sealed record PurchaseWriteInput(
    long SupplierId,
    long? ShiftId,
    int DocumentType,
    DateTime PurchasedAt,
    DateTime? InvoiceDate,
    string? InvoiceNumber,
    string? InvoiceSerie,
    string? InvoiceKey,
    int Cfop,
    double IcmsWithheld,
    double Icms,
    double Ipi,
    double Freight,
    double Insurance,
    double Others,
    double Discount,
    double Exemption,
    string? Observation,
    IReadOnlyList<PurchaseItemInput> Items);

public enum PurchaseWriteOutcome
{
    Success,
    NotFound,
    NotOpen,
    Imported,
    NotCancellable,
    InvalidSupplier,
    InvalidShift,
    InvalidProduct,
    InvalidStock,
    InvalidItem,
    DuplicateKey,
    WithoutItems,
    ItemWithoutProduct,
    ProductNotActive,
    AccountingLinked,
    Conflict,
    InvoiceKeyInUse,
    SupplierNotFound,
    ForeignCompanyNotAccepted,
    NotManifestable,
    WithoutFiscal,
    InvalidManifest,
    Unavailable
}

public sealed record PurchaseWriteResult(
    PurchaseWriteOutcome Outcome,
    string? PurchaseId = null,
    string? Field = null,
    int LinkedItems = 0);

public interface IPurchaseRepository
{
    Task<PurchasePage> GetPageAsync(
        long companyId,
        PurchaseQuery query,
        CancellationToken cancellationToken);

    Task<PurchaseDetail?> GetByIdAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken);

    Task<PurchaseItemDetail[]?> GetItemsAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken);

    Task<PurchaseFiscalInfo?> GetFiscalAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken);

    Task<PurchaseLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);

    Task<PurchaseProductOption[]> SearchProductsAsync(
        long companyId,
        string? search,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> CreateAsync(
        long companyId,
        PurchaseWriteInput input,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> UpdateAsync(
        long companyId,
        long purchaseId,
        PurchaseWriteInput input,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> CancelAsync(
        long companyId,
        string userName,
        long purchaseId,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> RealizeAsync(
        long companyId,
        string userName,
        long purchaseId,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> RegisterPendingProductsAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken);

    Task<NFeImportPreview> PreviewNFeAsync(
        long companyId,
        NFeXmlDocument document,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> ImportNFeAsync(
        long companyId,
        string userName,
        NFeXmlDocument document,
        string xml,
        NFeImportOptions options,
        CancellationToken cancellationToken);

    Task<PurchaseWriteResult> ManifestAsync(
        long companyId,
        long purchaseId,
        int manifestStatus,
        CancellationToken cancellationToken);
}
