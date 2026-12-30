using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Support;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Clients;
using MySqlConnector;

namespace Agilium.Manager.API.Clients;

public sealed record ClientAddressRequest(
    string? Street,
    string? Number,
    string? Complement,
    string? District,
    string? ZipCode,
    string? City,
    string? State,
    string? Country,
    int? Ibge,
    string? Reference);

public sealed record ClientContactRequest(
    int? Type,
    string? Description1,
    string? Description2);

public sealed record ClientWriteRequest(
    string? Name,
    string? Type,
    int? Status,
    int? PublicEmail,
    int? PublicSms,
    string? Cpf,
    string? Rg,
    DateOnly? BirthDate,
    string? CorporateName,
    string? Cnpj,
    string? StateRegistration,
    ClientAddressRequest? Address,
    ClientAddressRequest? BillingAddress,
    ClientAddressRequest? InvoiceAddress,
    ClientAddressRequest? DeliveryAddress,
    ClientContactRequest[]? Contacts);

public static class ClientEndpoint
{
    public const string CreateClientPolicy = "CanCreateClients";
    public const string CreateClientTag = "TAG:2020";
    public const string UpdateClientPolicy = "CanUpdateClients";
    public const string UpdateClientTag = "TAG:2023";
    public const string DeleteClientPolicy = "CanDeleteClients";
    public const string DeleteClientTag = "TAG:2021";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumNameLength = 70;
    public const int MaximumDocumentLength = 20;
    public const int MaximumCpfLength = 15;
    public const int MaximumRgLength = 20;
    public const int MaximumStreetLength = 90;
    public const int MaximumDistrictLength = 75;
    public const int MaximumCityLength = 65;
    public const int MaximumZipCodeLength = 9;
    public const int MaximumStateLength = 2;
    public const int MaximumCountryLength = 30;
    public const int MaximumReferenceLength = 100;
    public const int MaximumContactLength = 100;
    public const int MaximumContacts = 50;
    public const int MaximumAddressNumberLength = 20;
    public const int MaximumAddressComplementLength = 40;
    public const int EmailContactType = 6;

    internal const string DefaultType = "F";

    public static IEndpointRouteBuilder MapClientEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/clients", GetClientsAsync)
            .WithName("GetClients")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/clients/{clientId}", GetClientByIdAsync)
            .WithName("GetClientById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/clients", CreateClientAsync)
            .WithName("CreateClient")
            .RequireAuthorization(CreateClientPolicy);
        endpoints.MapPut("/api/v1/clients/{clientId}", UpdateClientAsync)
            .WithName("UpdateClient")
            .RequireAuthorization(UpdateClientPolicy);
        endpoints.MapDelete("/api/v1/clients/{clientId}", DeleteClientAsync)
            .WithName("DeleteClient")
            .RequireAuthorization(DeleteClientPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetClientsAsync(
        HttpContext httpContext,
        IClientRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? type,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        var validationErrors = new Dictionary<string, string[]>();
        if (page < 1 || page > MaximumPage)
        {
            validationErrors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validationErrors["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        int? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (int.TryParse(
                    status.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedStatus)
                && parsedStatus is 0 or 1)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be 0 or 1."];
            }
        }

        string? typeFilter = null;
        if (!string.IsNullOrWhiteSpace(type))
        {
            var normalizedType = type.Trim().ToUpperInvariant();
            if (normalizedType is "F" or "J")
            {
                typeFilter = normalizedType;
            }
            else
            {
                validationErrors["type"] = ["Type must be F or J."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new ClientQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                typeFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ClientDirectory").LogError(
                "Client directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "CLIENT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetClientByIdAsync(
        string clientId,
        HttpContext httpContext,
        IClientRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(clientId, out var parsedClientId))
        {
            return InvalidClientId();
        }

        try
        {
            var detail = await repository.GetByIdAsync(parsedClientId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "CLIENT_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ClientDirectory").LogError(
                "Client detail query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "CLIENT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> CreateClientAsync(
        ClientWriteRequest request,
        HttpContext httpContext,
        IClientRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, isCreate: true, DefaultType, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateAsync(input, cancellationToken);
            return MapWriteResult(result, created: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateClientAsync(
        string clientId,
        ClientWriteRequest request,
        HttpContext httpContext,
        IClientRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(clientId, out var parsedClientId))
        {
            return InvalidClientId();
        }

        try
        {
            var current = await repository.GetByIdAsync(parsedClientId, cancellationToken);
            if (current is null)
            {
                return Results.NotFound(new { error = "CLIENT_NOT_FOUND" });
            }

            var input = TryBuildInput(request, isCreate: false, current.Type, out var errors);
            if (input is null)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await repository.UpdateAsync(parsedClientId, input, cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteClientAsync(
        string clientId,
        HttpContext httpContext,
        IClientRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(clientId, out var parsedClientId))
        {
            return InvalidClientId();
        }

        try
        {
            var result = await repository.DeleteAsync(parsedClientId, cancellationToken);
            return result.Outcome switch
            {
                ClientWriteOutcome.Success => Results.NoContent(),
                ClientWriteOutcome.NotFound => Results.NotFound(
                    new { error = "CLIENT_NOT_FOUND" }),
                ClientWriteOutcome.InUse => Results.Conflict(new { error = "CLIENT_IN_USE" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static ClientWriteInput? TryBuildInput(
        ClientWriteRequest request,
        bool isCreate,
        string existingType,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            validation["name"] = ["Name is required."];
        }
        else if (name.Length > MaximumNameLength)
        {
            validation["name"] = [$"Name must not exceed {MaximumNameLength} characters."];
        }

        var type = NormalizeType(request.Type) ?? (isCreate ? DefaultType : existingType);
        if (type is not ("F" or "J"))
        {
            validation["type"] = ["Type must be F or J."];
        }
        else if (!isCreate && !string.Equals(type, existingType, StringComparison.Ordinal))
        {
            validation["type"] = ["Client type cannot be changed."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (request.PublicEmail is not (null or 0 or 1))
        {
            validation["publicEmail"] = ["Public e-mail flag must be 0 or 1."];
        }

        if (request.PublicSms is not (null or 0 or 1))
        {
            validation["publicSms"] = ["Public SMS flag must be 0 or 1."];
        }

        var cpf = NormalizeOptional(request.Cpf, MaximumCpfLength, "cpf", validation);
        var rg = NormalizeOptional(request.Rg, MaximumRgLength, "rg", validation);
        var corporateName = NormalizeOptional(
            request.CorporateName, MaximumNameLength, "corporateName", validation);
        var cnpj = NormalizeOptional(request.Cnpj, MaximumDocumentLength, "cnpj", validation);
        var stateRegistration = NormalizeOptional(
            request.StateRegistration, MaximumDocumentLength, "stateRegistration", validation);

        if (type == "F"
            && (corporateName is not null || cnpj is not null || stateRegistration is not null))
        {
            validation["corporateName"] = ["Company fields are not allowed for individual clients."];
        }

        if (type == "J" && (cpf is not null || rg is not null || request.BirthDate is not null))
        {
            validation["cpf"] = ["Individual fields are not allowed for company clients."];
        }

        var address = BuildAddress(request.Address, "address", validation);
        var billingAddress = BuildAddress(request.BillingAddress, "billingAddress", validation);
        var invoiceAddress = BuildAddress(request.InvoiceAddress, "invoiceAddress", validation);
        var deliveryAddress = BuildAddress(request.DeliveryAddress, "deliveryAddress", validation);
        var contacts = BuildContacts(request.Contacts, validation);

        if (validation.Count > 0)
        {
            return null;
        }

        return new ClientWriteInput(
            name,
            type!,
            request.Status,
            request.PublicEmail,
            request.PublicSms,
            cpf,
            rg,
            request.BirthDate,
            corporateName,
            cnpj,
            stateRegistration,
            address,
            billingAddress,
            invoiceAddress,
            deliveryAddress,
            contacts);
    }

    internal static bool IsValidLegacyEmail(string value) => LegacyEmailValidator.IsValid(value);

    private static ClientAddressInput? BuildAddress(
        ClientAddressRequest? request,
        string prefix,
        Dictionary<string, string[]> validation)
    {
        if (request is null)
        {
            return null;
        }

        var street = request.Street?.Trim() ?? string.Empty;
        if (street.Length == 0)
        {
            validation[$"{prefix}.street"] = ["Street is required."];
        }
        else if (street.Length > MaximumStreetLength)
        {
            validation[$"{prefix}.street"] =
                [$"Street must not exceed {MaximumStreetLength} characters."];
        }

        var number = NormalizeOptional(
            request.Number, MaximumAddressNumberLength, $"{prefix}.number", validation);
        var complement = NormalizeOptional(
            request.Complement, MaximumAddressComplementLength, $"{prefix}.complement", validation);
        var district = NormalizeOptional(
            request.District, MaximumDistrictLength, $"{prefix}.district", validation);
        var zipCode = NormalizeOptional(
            request.ZipCode, MaximumZipCodeLength, $"{prefix}.zipCode", validation);
        var city = NormalizeOptional(
            request.City, MaximumCityLength, $"{prefix}.city", validation);
        var state = NormalizeOptional(
            request.State, MaximumStateLength, $"{prefix}.state", validation);
        var country = NormalizeOptional(
            request.Country, MaximumCountryLength, $"{prefix}.country", validation);
        var reference = NormalizeOptional(
            request.Reference, MaximumReferenceLength, $"{prefix}.reference", validation);

        if (request.Ibge is < 0)
        {
            validation[$"{prefix}.ibge"] = ["Ibge code must be zero or greater."];
        }

        return new ClientAddressInput(
            street,
            number,
            complement,
            district,
            zipCode,
            city,
            state,
            country,
            request.Ibge,
            reference);
    }

    private static ClientContactInput[]? BuildContacts(
        ClientContactRequest[]? requests,
        Dictionary<string, string[]> validation)
    {
        if (requests is null)
        {
            return null;
        }

        if (requests.Length > MaximumContacts)
        {
            validation["contacts"] = [$"Contacts must not exceed {MaximumContacts} items."];
            return null;
        }

        var contacts = new List<ClientContactInput>(requests.Length);
        for (var index = 0; index < requests.Length; index++)
        {
            var request = requests[index];
            var prefix = $"contacts[{index}]";
            if (request.Type is not (>= 1 and <= 9))
            {
                validation[$"{prefix}.type"] = ["Contact type must be between 1 and 9."];
            }

            var description1 = NormalizeOptional(
                request.Description1, MaximumContactLength, $"{prefix}.description1", validation);
            if (description1 is null && string.IsNullOrWhiteSpace(request.Description1))
            {
                validation[$"{prefix}.description1"] = ["Description is required."];
            }

            if (request.Type == EmailContactType
                && description1 is not null
                && !IsValidLegacyEmail(description1))
            {
                validation[$"{prefix}.description1"] = ["Description must contain a valid e-mail."];
            }

            var description2 = NormalizeOptional(
                request.Description2, MaximumContactLength, $"{prefix}.description2", validation);

            contacts.Add(new ClientContactInput(
                request.Type ?? 0,
                description1,
                description2));
        }

        return [.. contacts];
    }

    private static IResult MapWriteResult(ClientWriteResult result, bool created) =>
        result.Outcome switch
        {
            ClientWriteOutcome.Success => created
                ? Results.Json(new { id = result.ClientId }, statusCode: StatusCodes.Status201Created)
                : Results.Ok(new { id = result.ClientId }),
            ClientWriteOutcome.NotFound => Results.NotFound(new { error = "CLIENT_NOT_FOUND" }),
            ClientWriteOutcome.InUse => Results.Conflict(new { error = "CLIENT_IN_USE" }),
            _ => Unavailable()
        };

    private static string? NormalizeType(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.ToUpperInvariant();
    }

    private static string? NormalizeOptional(
        string? value,
        int maximumLength,
        string field,
        Dictionary<string, string[]> validation)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > maximumLength)
        {
            validation[field] = [$"Value must not exceed {maximumLength} characters."];
            return null;
        }

        return trimmed;
    }

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0;
    }

    private static bool TryReadActor(
        ClaimsPrincipal principal,
        out long userId,
        out long companyId)
    {
        userId = 0;
        companyId = 0;
        var userClaim = principal.FindFirst("sub") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        var companyClaim = principal.FindFirst("company_id");
        return TryParsePositiveId(userClaim?.Value, out userId)
            && TryParsePositiveId(companyClaim?.Value, out companyId);
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidClientId() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["clientId"] = ["Client id must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "CLIENT_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ClientDirectory").LogError(
            "Client {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "CLIENT_WRITE_CONFLICT" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["value"] = ["Value is too long."]
            });
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "CLIENT_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "CLIENT_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
