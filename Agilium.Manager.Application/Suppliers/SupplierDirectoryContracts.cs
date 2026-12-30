namespace Agilium.Manager.Application.Suppliers;

public sealed record SupplierListItem(
    string SupplierId,
    string Code,
    string CorporateName,
    string? TradeName,
    string Type,
    string? Document,
    string? City,
    string? State,
    int Status,
    int TaxType);

public sealed record SupplierPage(
    SupplierListItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record SupplierQuery(
    string? Search,
    int? Status,
    string? Type,
    int Page,
    int PageSize);

public sealed record SupplierAddress(
    string AddressId,
    string Street,
    string? Number,
    string? Complement,
    string? District,
    string? ZipCode,
    string? City,
    string? State,
    string? Country,
    int? Ibge,
    string? Reference);

public sealed record SupplierContact(
    string ContactId,
    int Type,
    string? Description1,
    string? Description2);

public sealed record SupplierDetail(
    string SupplierId,
    string Code,
    string CorporateName,
    string? TradeName,
    string Type,
    string? Document,
    string? StateRegistration,
    int TaxType,
    int Status,
    SupplierAddress? Address,
    SupplierContact[] Contacts);

public sealed record SupplierAddressInput(
    string Street,
    string? Number,
    string? Complement,
    string? District,
    string? ZipCode,
    string? City,
    string? State,
    string? Country,
    int? Ibge,
    string? Reference);

public sealed record SupplierContactInput(
    int Type,
    string? Description1,
    string? Description2);

public sealed record SupplierWriteInput(
    string CorporateName,
    string? TradeName,
    string Type,
    string? Document,
    string? StateRegistration,
    int? TaxType,
    int? Status,
    SupplierAddressInput? Address,
    SupplierContactInput[]? Contacts);

public enum SupplierWriteOutcome
{
    Success,
    NotFound,
    InUse,
    Unavailable
}

public sealed record SupplierWriteResult(SupplierWriteOutcome Outcome, string? SupplierId);

public interface ISupplierRepository
{
    Task<SupplierPage> GetPageAsync(SupplierQuery query, CancellationToken cancellationToken);

    Task<SupplierDetail?> GetByIdAsync(long supplierId, CancellationToken cancellationToken);

    Task<SupplierWriteResult> CreateAsync(
        SupplierWriteInput input,
        CancellationToken cancellationToken);

    Task<SupplierWriteResult> UpdateAsync(
        long supplierId,
        SupplierWriteInput input,
        CancellationToken cancellationToken);

    Task<SupplierWriteResult> DeleteAsync(long supplierId, CancellationToken cancellationToken);
}
