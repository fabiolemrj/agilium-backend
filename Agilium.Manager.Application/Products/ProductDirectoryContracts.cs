namespace Agilium.Manager.Application.Products;

public sealed record ProductListItem(
    string ProductId,
    string Code,
    string Name,
    string Classification,
    int Type,
    string? PurchaseUnit,
    string? SaleUnit,
    double Price,
    double MinQuantity,
    int Status,
    string? Ncm,
    string? Cest,
    string? GroupName,
    string? SubGroupName,
    string? DepartmentName,
    string? BrandName,
    string? Volume);

public sealed record ProductPage(
    IReadOnlyList<ProductListItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ProductQuery(
    string? Search,
    int? Status,
    long? GroupId,
    int Page,
    int PageSize);

public sealed record ProductDetail(
    string ProductId,
    string Code,
    string Name,
    string Classification,
    int Type,
    string? PurchaseUnit,
    string? SaleUnit,
    double Relation,
    double Price,
    double MinQuantity,
    string? Ncm,
    string? Cest,
    string? Sefaz,
    string? Anp,
    string? ServiceCode,
    string? Volume,
    int Status,
    int StockReturns,
    int Scale,
    string? GroupId,
    string? SubGroupId,
    string? DepartmentId,
    string? BrandId,
    string? GroupName,
    string? SubGroupName,
    string? DepartmentName,
    string? BrandName,
    double IbptFederal,
    double IbptState,
    double IbptMunicipal,
    double IbptImported,
    double LastPurchasePrice,
    double AverageCost,
    IReadOnlyList<string> Barcodes,
    string? IcmsCst,
    double IcmsRate,
    double IcmsReduction,
    double IcmsStRate,
    double IcmsStMva,
    double IcmsStReduction,
    string? IpiCst,
    double IpiRate,
    string? PisCst,
    double PisRate,
    string? CofinsCst,
    double CofinsRate,
    int? NuCfop,
    int? StorageOrigin);

public sealed record ProductWriteInput(
    string Name,
    string Classification,
    int Type,
    string? PurchaseUnit,
    string? SaleUnit,
    double Relation,
    double Price,
    double MinQuantity,
    string? Ncm,
    string? Cest,
    string? Sefaz,
    string? Anp,
    string? ServiceCode,
    string? Volume,
    int? Status,
    int? StockReturns,
    int? Scale,
    long? GroupId,
    long? SubGroupId,
    long? DepartmentId,
    long? BrandId,
    double IbptFederal,
    double IbptState,
    double IbptMunicipal,
    double IbptImported,
    string? IcmsCst,
    double IcmsRate,
    double IcmsReduction,
    double IcmsStRate,
    double IcmsStMva,
    double IcmsStReduction,
    string? IpiCst,
    double IpiRate,
    string? PisCst,
    double PisRate,
    string? CofinsCst,
    double CofinsRate,
    double AverageCost,
    int? NuCfop,
    int? StorageOrigin);

public sealed record ProductUnit(
    string Sigla,
    string Description);

public sealed record ProductTaxCode(
    string Code,
    string Description);

public sealed record ProductReference(
    string Id,
    string Name);

public sealed record ProductSubGroupReference(
    string Id,
    string GroupId,
    string Name);

public sealed record ProductCfop(
    int Code,
    string Description);

public sealed record ProductLookups(
    ProductUnit[] Units,
    int? TaxRegime,
    ProductTaxCode[] Cst,
    ProductTaxCode[] Csosn,
    ProductReference[] Departments,
    ProductReference[] Brands,
    ProductCfop[] CfopSales,
    ProductReference[] Groups,
    ProductSubGroupReference[] SubGroups);

public sealed record ProductBarcode(
    string Id,
    string Code);

public sealed record ProductPhoto(
    string Id,
    string? Description,
    DateTime? CreatedAt);

public sealed record ProductStockMovement(
    string Id,
    DateTime? MovedAt,
    string? UserName,
    int Type,
    string? Description,
    double Quantity,
    string? StockName);

public sealed record ProductPriceHistoryEntry(
    string Id,
    string? UserName,
    double NewPrice,
    double OldPrice,
    DateTime? ChangedAt);

public sealed record ProductClientPrice(
    string Id,
    string ClientId,
    string? ClientName,
    int DifferenceType,
    int ValueType,
    double Value,
    string? UserName,
    DateTime? CreatedAt);

public sealed record ProductClientPriceLookup(
    string Id,
    string Name);

public sealed record ProductClientPriceInput(
    long ClientId,
    int DifferenceType,
    int ValueType,
    double Value);

public enum ProductClientPriceOutcome
{
    Success,
    ProductNotFound,
    AssetNotFound,
    InvalidClient,
    DiscountTooHigh
}

public sealed record ProductClientPriceResult(
    ProductClientPriceOutcome Outcome,
    string? Id = null);

public enum ProductWriteOutcome
{
    Success,
    NotFound,
    InvalidReference,
    InUse,
    Unavailable
}

public enum ProductAssetOutcome
{
    Success,
    ProductNotFound,
    AssetNotFound,
    Conflict
}

public sealed record ProductAssetResult(
    ProductAssetOutcome Outcome,
    string? Id = null);

public sealed record ProductPhotoContent(
    ProductAssetOutcome Outcome,
    byte[]? Content = null);

public sealed record ProductPhotoUpdate(
    string? Description,
    bool UpdateDescription,
    byte[]? Content);

public sealed record ProductWriteResult(
    ProductWriteOutcome Outcome,
    string? ProductId = null,
    string? InvalidField = null);

public interface IProductRepository
{
    Task<ProductPage> GetPageAsync(
        long companyId,
        ProductQuery query,
        CancellationToken cancellationToken);

    Task<ProductDetail?> GetByIdAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductLookups> GetLookupsAsync(long companyId, CancellationToken cancellationToken);

    Task<ProductWriteResult> CreateAsync(
        long companyId,
        string userName,
        ProductWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductWriteResult> UpdateAsync(
        long companyId,
        string userName,
        long productId,
        ProductWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductWriteResult> DeleteAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductBarcode[]?> GetBarcodesAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductAssetResult> AddBarcodeAsync(
        long companyId,
        long productId,
        string code,
        CancellationToken cancellationToken);

    Task<ProductAssetOutcome> DeleteBarcodeAsync(
        long companyId,
        long productId,
        long barcodeId,
        CancellationToken cancellationToken);

    Task<ProductPhoto[]?> GetPhotosAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductPhotoContent> GetPhotoContentAsync(
        long companyId,
        long productId,
        long photoId,
        CancellationToken cancellationToken);

    Task<ProductAssetResult> AddPhotoAsync(
        long companyId,
        long productId,
        string? description,
        byte[] content,
        CancellationToken cancellationToken);

    Task<ProductAssetOutcome> UpdatePhotoAsync(
        long companyId,
        long productId,
        long photoId,
        ProductPhotoUpdate update,
        CancellationToken cancellationToken);

    Task<ProductAssetOutcome> DeletePhotoAsync(
        long companyId,
        long productId,
        long photoId,
        CancellationToken cancellationToken);

    Task<ProductStockMovement[]?> GetStockMovementsAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductPriceHistoryEntry[]?> GetPriceHistoryAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductClientPrice[]?> GetClientPricesAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductClientPriceLookup[]?> GetClientPriceLookupsAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken);

    Task<ProductClientPriceResult> AddClientPriceAsync(
        long companyId,
        long productId,
        string userName,
        ProductClientPriceInput input,
        CancellationToken cancellationToken);

    Task<ProductClientPriceOutcome> DeleteClientPriceAsync(
        long companyId,
        long productId,
        long clientPriceId,
        CancellationToken cancellationToken);
}
