namespace Agilium.Manager.Application.Purchases;

public sealed record NFeXmlItem(
    int Number,
    string? SupplierCode,
    string Description,
    string Unit,
    double Quantity,
    double UnitPrice,
    double Total,
    int Cfop,
    string? Ean,
    string? Ncm,
    string? Cest,
    string? IcmsCst,
    double IcmsBase,
    double IcmsRate,
    double IcmsValue,
    string? IpiCst,
    double IpiBase,
    double IpiRate,
    double IpiValue,
    string? PisCst,
    double PisBase,
    double PisRate,
    double PisValue,
    string? CofinsCst,
    double CofinsBase,
    double CofinsRate,
    double CofinsValue);

public sealed record NFeXmlParty(
    string Document,
    string Name,
    string? TradeName,
    string? StateRegistration,
    string? Phone,
    string? Email,
    string? Street,
    string? Number,
    string? Complement,
    string? District,
    string? City,
    string? State,
    string? ZipCode,
    string? Country);

public sealed record NFeXmlDocument(
    string AccessKey,
    string Version,
    string Model,
    string Series,
    string Number,
    DateTime? IssuedAt,
    NFeXmlParty Supplier,
    string? RecipientDocument,
    string? RecipientName,
    double BaseIcms,
    double Icms,
    double IcmsExemption,
    double BaseIcmsSt,
    double IcmsSt,
    double Ipi,
    double Freight,
    double Insurance,
    double Others,
    double Products,
    double Discount,
    double Total,
    string? Observation,
    IReadOnlyList<NFeXmlItem> Items);

public sealed record NFeParseResult(NFeXmlDocument? Document, string? Error)
{
    public bool Succeeded => Document is not null;
}

public sealed record NFeImportOptions(bool CreateSupplier, bool AcceptForeignCompany);

public sealed record NFeImportPreviewSupplier(string Id, string? Name, string Document);

public sealed record NFeImportPreviewItem(
    int Number,
    string? SupplierCode,
    string Description,
    string Unit,
    string? Ean,
    double Quantity,
    double UnitPrice,
    double Total,
    string? ProductId,
    string? ProductCode,
    string? ProductName,
    string? MatchedBy,
    double Relation,
    double CostPrice);

public sealed record NFeImportPreview(
    string AccessKey,
    string Number,
    string Series,
    string? Model,
    DateTime? IssuedAt,
    string SupplierDocument,
    string SupplierName,
    string? SupplierTradeName,
    NFeImportPreviewSupplier? Supplier,
    string? RecipientDocument,
    string? RecipientName,
    bool CompanyDocumentMatches,
    string? DuplicatePurchaseId,
    string? DuplicatePurchaseCode,
    double TotalProducts,
    double Total,
    int ItemsCount,
    int MatchedItemsCount,
    int PendingItemsCount,
    NFeImportPreviewItem[] Items);
