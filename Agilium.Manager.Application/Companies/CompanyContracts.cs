namespace Agilium.Manager.Application.Companies;

public sealed record CompanyAddress(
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

public sealed record CompanyContact(
    string ContactId,
    int Type,
    string? Description1,
    string? Description2);

public sealed record CompanyDetail(
    string CompanyId,
    string? Code,
    string? CorporateName,
    string? FantasyName,
    string? Cnpj,
    string? StateRegistration,
    string? StateRegistrationLinked,
    string? MunicipalRegistration,
    string? DistributorName,
    string? JuntaRegistration,
    decimal? StorageCapacity,
    int IsMicroCompany,
    int IsPresumedProfit,
    int? CompanyType,
    int? Crt,
    string? CscId,
    bool HasCsc,
    string? Cnae,
    string? CscHomologId,
    bool HasCscHomolog,
    string? SiteMercadoStoreId,
    string? SiteMercadoClientId,
    bool HasSiteMercadoClientSecret,
    CompanyAddress? Address,
    CompanyContact[] Contacts);

public sealed record CompanyAddressInput(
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

public sealed record CompanyContactInput(
    int Type,
    string? Description1,
    string? Description2);

public sealed record CompanyWriteInput(
    string? Code,
    string CorporateName,
    string FantasyName,
    string Cnpj,
    string? StateRegistration,
    string? StateRegistrationLinked,
    string? MunicipalRegistration,
    string? DistributorName,
    string? JuntaRegistration,
    decimal? StorageCapacity,
    int IsMicroCompany,
    int IsPresumedProfit,
    int CompanyType,
    int Crt,
    string? CscId,
    string? Csc,
    string? Cnae,
    string? CscHomologId,
    string? CscHomolog,
    string? SiteMercadoStoreId,
    string? SiteMercadoClientId,
    string? SiteMercadoClientSecret,
    CompanyAddressInput? Address,
    CompanyContactInput[]? Contacts);

public enum CompanyWriteOutcome
{
    Success,
    NotFound,
    DuplicateCode,
    InUse
}

public sealed record CompanyWriteResult(
    CompanyWriteOutcome Outcome,
    string? CompanyId = null,
    string? Code = null);

public interface ICompanyRepository
{
    Task<CompanyDetail?> GetDetailAsync(
        long companyId,
        CancellationToken cancellationToken);

    Task<CompanyWriteResult> CreateAsync(
        CompanyWriteInput input,
        CancellationToken cancellationToken);

    Task<CompanyWriteResult> UpdateAsync(
        long companyId,
        CompanyWriteInput input,
        CancellationToken cancellationToken);

    Task<CompanyWriteResult> DeleteAsync(
        long companyId,
        CancellationToken cancellationToken);
}
