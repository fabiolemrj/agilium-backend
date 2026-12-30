namespace Agilium.Manager.Application.Clients;

public sealed record ClientListItem(
    string ClientId,
    string Code,
    string Name,
    string Type,
    int Status,
    string? Document,
    string? City,
    string? State,
    int PublicEmail,
    int PublicSms,
    DateTime? CreatedAt);

public sealed record ClientPage(
    ClientListItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ClientQuery(
    string? Search,
    int? Status,
    string? Type,
    int Page,
    int PageSize);

public sealed record ClientAddress(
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

public sealed record ClientContact(
    string ContactId,
    int Type,
    string? Description1,
    string? Description2);

public sealed record ClientDetail(
    string ClientId,
    string Code,
    string Name,
    string Type,
    int Status,
    int PublicEmail,
    int PublicSms,
    DateTime? CreatedAt,
    string? Cpf,
    string? Rg,
    DateOnly? BirthDate,
    string? CorporateName,
    string? Cnpj,
    string? StateRegistration,
    ClientAddress? Address,
    ClientAddress? BillingAddress,
    ClientAddress? InvoiceAddress,
    ClientAddress? DeliveryAddress,
    ClientContact[] Contacts);

public sealed record ClientAddressInput(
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

public sealed record ClientContactInput(
    int Type,
    string? Description1,
    string? Description2);

public sealed record ClientWriteInput(
    string Name,
    string Type,
    int? Status,
    int? PublicEmail,
    int? PublicSms,
    string? Cpf,
    string? Rg,
    DateOnly? BirthDate,
    string? CorporateName,
    string? Cnpj,
    string? StateRegistration,
    ClientAddressInput? Address,
    ClientAddressInput? BillingAddress,
    ClientAddressInput? InvoiceAddress,
    ClientAddressInput? DeliveryAddress,
    ClientContactInput[]? Contacts);

public enum ClientWriteOutcome
{
    Success,
    NotFound,
    InUse,
    Unavailable
}

public sealed record ClientWriteResult(ClientWriteOutcome Outcome, string? ClientId);

public interface IClientRepository
{
    Task<ClientPage> GetPageAsync(ClientQuery query, CancellationToken cancellationToken);

    Task<ClientDetail?> GetByIdAsync(long clientId, CancellationToken cancellationToken);

    Task<ClientWriteResult> CreateAsync(ClientWriteInput input, CancellationToken cancellationToken);

    Task<ClientWriteResult> UpdateAsync(
        long clientId,
        ClientWriteInput input,
        CancellationToken cancellationToken);

    Task<ClientWriteResult> DeleteAsync(long clientId, CancellationToken cancellationToken);
}
