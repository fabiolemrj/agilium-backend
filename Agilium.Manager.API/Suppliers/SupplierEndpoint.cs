using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Support;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Suppliers;
using MySqlConnector;

namespace Agilium.Manager.API.Suppliers;

public sealed record SupplierAddressRequest(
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

public sealed record SupplierContactRequest(
    int? Type,
    string? Description1,
    string? Description2);

public sealed record SupplierWriteRequest(
    string? CorporateName,
    string? TradeName,
    string? Type,
    string? Document,
    string? StateRegistration,
    int? TaxType,
    int? Status,
    SupplierAddressRequest? Address,
    SupplierContactRequest[]? Contacts);

public static class SupplierEndpoint
{
    public const string CreateSupplierPolicy = "CanCreateSuppliers";
    public const string CreateSupplierTag = "TAG:2026";
    public const string UpdateSupplierPolicy = "CanUpdateSuppliers";
    public const string UpdateSupplierTag = "TAG:2029";
    public const string DeleteSupplierPolicy = "CanDeleteSuppliers";
    public const string DeleteSupplierTag = "TAG:2027";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumNameLength = 70;
    public const int MaximumDocumentLength = 20;
    public const int MaximumStreetLength = 90;
    public const int MaximumAddressNumberLength = 20;
    public const int MaximumAddressComplementLength = 40;
    public const int MaximumDistrictLength = 75;
    public const int MaximumZipCodeLength = 9;
    public const int MaximumCityLength = 65;
    public const int MaximumStateLength = 2;
    public const int MaximumCountryLength = 30;
    public const int MaximumReferenceLength = 100;
    public const int MaximumContactLength = 100;
    public const int MaximumContacts = 50;
    public const int EmailContactType = 6;

    internal const string DefaultType = "J";
    internal const int DefaultTaxType = 1;

    public static IEndpointRouteBuilder MapSupplierEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/suppliers", GetSuppliersAsync)
            .WithName("GetSuppliers")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/suppliers/{supplierId}", GetSupplierByIdAsync)
            .WithName("GetSupplierById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/suppliers", CreateSupplierAsync)
            .WithName("CreateSupplier")
            .RequireAuthorization(CreateSupplierPolicy);
        endpoints.MapPut("/api/v1/suppliers/{supplierId}", UpdateSupplierAsync)
            .WithName("UpdateSupplier")
            .RequireAuthorization(UpdateSupplierPolicy);
        endpoints.MapDelete("/api/v1/suppliers/{supplierId}", DeleteSupplierAsync)
            .WithName("DeleteSupplier")
            .RequireAuthorization(DeleteSupplierPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetSuppliersAsync(
        HttpContext httpContext,
        ISupplierRepository repository,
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
            var query = new SupplierQuery(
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
            loggerFactory.CreateLogger("SupplierDirectory").LogError(
                "Supplier directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "SUPPLIER_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetSupplierByIdAsync(
        string supplierId,
        HttpContext httpContext,
        ISupplierRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(supplierId, out var parsedSupplierId))
        {
            return InvalidSupplierId();
        }

        try
        {
            var detail = await repository.GetByIdAsync(parsedSupplierId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "SUPPLIER_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("SupplierDirectory").LogError(
                "Supplier detail query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "SUPPLIER_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> CreateSupplierAsync(
        SupplierWriteRequest request,
        HttpContext httpContext,
        ISupplierRepository repository,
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

    private static async Task<IResult> UpdateSupplierAsync(
        string supplierId,
        SupplierWriteRequest request,
        HttpContext httpContext,
        ISupplierRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(supplierId, out var parsedSupplierId))
        {
            return InvalidSupplierId();
        }

        try
        {
            var current = await repository.GetByIdAsync(parsedSupplierId, cancellationToken);
            if (current is null)
            {
                return Results.NotFound(new { error = "SUPPLIER_NOT_FOUND" });
            }

            var input = TryBuildInput(request, isCreate: false, current.Type, out var errors);
            if (input is null)
            {
                return Results.ValidationProblem(errors);
            }

            var result = await repository.UpdateAsync(parsedSupplierId, input, cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteSupplierAsync(
        string supplierId,
        HttpContext httpContext,
        ISupplierRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(supplierId, out var parsedSupplierId))
        {
            return InvalidSupplierId();
        }

        try
        {
            var result = await repository.DeleteAsync(parsedSupplierId, cancellationToken);
            return result.Outcome switch
            {
                SupplierWriteOutcome.Success => Results.NoContent(),
                SupplierWriteOutcome.NotFound => Results.NotFound(
                    new { error = "SUPPLIER_NOT_FOUND" }),
                SupplierWriteOutcome.InUse => Results.Conflict(
                    new { error = "SUPPLIER_IN_USE" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static SupplierWriteInput? TryBuildInput(
        SupplierWriteRequest request,
        bool isCreate,
        string existingType,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var corporateName = request.CorporateName?.Trim() ?? string.Empty;
        if (corporateName.Length == 0)
        {
            validation["corporateName"] = ["Corporate name is required."];
        }
        else if (corporateName.Length > MaximumNameLength)
        {
            validation["corporateName"] =
                [$"Corporate name must not exceed {MaximumNameLength} characters."];
        }

        var tradeName = NormalizeOptional(
            request.TradeName, MaximumNameLength, "tradeName", validation);

        var type = NormalizeType(request.Type) ?? (isCreate ? DefaultType : existingType);
        if (type is not ("F" or "J"))
        {
            validation["type"] = ["Type must be F or J."];
        }

        var document = NormalizeOptional(
            request.Document, MaximumDocumentLength, "document", validation);
        var stateRegistration = NormalizeOptional(
            request.StateRegistration, MaximumDocumentLength, "stateRegistration", validation);

        var taxType = request.TaxType ?? (isCreate ? DefaultTaxType : null);
        if (taxType is not (null or >= 1 and <= 3))
        {
            validation["taxType"] = ["Tax type must be 1, 2 or 3."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (isCreate && request.Address is null)
        {
            validation["address"] = ["Address is required."];
        }

        var address = BuildAddress(request.Address, validation);
        var contacts = BuildContacts(request.Contacts, validation);

        if (validation.Count > 0)
        {
            return null;
        }

        return new SupplierWriteInput(
            corporateName,
            tradeName,
            type!,
            document,
            stateRegistration,
            taxType,
            request.Status,
            address,
            contacts);
    }

    private static SupplierAddressInput? BuildAddress(
        SupplierAddressRequest? request,
        Dictionary<string, string[]> validation)
    {
        if (request is null)
        {
            return null;
        }

        var street = request.Street?.Trim() ?? string.Empty;
        if (street.Length == 0)
        {
            validation["address.street"] = ["Street is required."];
        }
        else if (street.Length > MaximumStreetLength)
        {
            validation["address.street"] =
                [$"Street must not exceed {MaximumStreetLength} characters."];
        }

        var number = NormalizeOptional(
            request.Number, MaximumAddressNumberLength, "address.number", validation);
        var complement = NormalizeOptional(
            request.Complement, MaximumAddressComplementLength, "address.complement", validation);
        var district = NormalizeOptional(
            request.District, MaximumDistrictLength, "address.district", validation);
        var zipCode = NormalizeOptional(
            request.ZipCode, MaximumZipCodeLength, "address.zipCode", validation);
        var city = NormalizeOptional(
            request.City, MaximumCityLength, "address.city", validation);
        var state = NormalizeOptional(
            request.State, MaximumStateLength, "address.state", validation);
        var country = NormalizeOptional(
            request.Country, MaximumCountryLength, "address.country", validation);
        var reference = NormalizeOptional(
            request.Reference, MaximumReferenceLength, "address.reference", validation);

        if (request.Ibge is < 0)
        {
            validation["address.ibge"] = ["Ibge code must be zero or greater."];
        }

        return new SupplierAddressInput(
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

    private static SupplierContactInput[]? BuildContacts(
        SupplierContactRequest[]? requests,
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

        var contacts = new List<SupplierContactInput>(requests.Length);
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
                && !LegacyEmailValidator.IsValid(description1))
            {
                validation[$"{prefix}.description1"] = ["Description must contain a valid e-mail."];
            }

            var description2 = NormalizeOptional(
                request.Description2, MaximumContactLength, $"{prefix}.description2", validation);

            contacts.Add(new SupplierContactInput(
                request.Type ?? 0,
                description1,
                description2));
        }

        return [.. contacts];
    }

    private static IResult MapWriteResult(SupplierWriteResult result, bool created) =>
        result.Outcome switch
        {
            SupplierWriteOutcome.Success => created
                ? Results.Json(new { id = result.SupplierId }, statusCode: StatusCodes.Status201Created)
                : Results.Ok(new { id = result.SupplierId }),
            SupplierWriteOutcome.NotFound => Results.NotFound(
                new { error = "SUPPLIER_NOT_FOUND" }),
            SupplierWriteOutcome.InUse => Results.Conflict(new { error = "SUPPLIER_IN_USE" }),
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

    private static IResult InvalidSupplierId() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["supplierId"] = ["Supplier id must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "SUPPLIER_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("SupplierDirectory").LogError(
            "Supplier {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "SUPPLIER_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "SUPPLIER_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "SUPPLIER_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
