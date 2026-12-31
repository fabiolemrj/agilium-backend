using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Support;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Companies;
using MySqlConnector;

namespace Agilium.Manager.API.Companies;

public sealed record CompanyAddressRequest(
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

public sealed record CompanyContactRequest(
    int? Type,
    string? Description1,
    string? Description2);

public sealed record CompanyWriteRequest(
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
    int? IsMicroCompany,
    int? IsPresumedProfit,
    int? CompanyType,
    int? Crt,
    string? CscId,
    string? Csc,
    string? Cnae,
    string? CscHomologId,
    string? CscHomolog,
    string? SiteMercadoStoreId,
    string? SiteMercadoClientId,
    string? SiteMercadoClientSecret,
    CompanyAddressRequest? Address,
    CompanyContactRequest[]? Contacts);

public static class CompanyEndpoint
{
    public const string CreateCompanyPolicy = "CanCreateCompanies";
    public const string CreateCompanyTag = "TAG:2002";
    public const string DeleteCompanyPolicy = "CanDeleteCompanies";
    public const string DeleteCompanyTag = "TAG:2003";
    public const string UpdateCompanyPolicy = "CanUpdateCompanies";
    public const string UpdateCompanyTag = "TAG:2005";

    public const int MaximumCodeLength = 6;
    public const int MaximumCorporateNameLength = 70;
    public const int MaximumFantasyNameLength = 70;
    public const int MaximumCnpjLength = 20;
    public const int MaximumStateRegistrationLength = 20;
    public const int MaximumDistributorNameLength = 50;
    public const int MaximumCscIdLength = 10;
    public const int MaximumCscLength = 40;
    public const int MaximumCnaeLength = 10;
    public const int MaximumSiteMercadoStoreIdLength = 20;
    public const int MaximumSiteMercadoClientIdLength = 50;
    public const int MaximumSiteMercadoClientSecretLength = 50;
    public const decimal MaximumStorageCapacity = 9999999.999m;
    public const int MaximumContacts = 50;
    public const int MaximumContactLength = 100;
    public const int MaximumStreetLength = 90;
    public const int MaximumDistrictLength = 75;
    public const int MaximumCityLength = 65;
    public const int MaximumZipCodeLength = 9;
    public const int MaximumStateLength = 2;
    public const int MaximumCountryLength = 30;
    public const int MaximumReferenceLength = 100;
    public const int MaximumAddressNumberLength = 20;
    public const int MaximumAddressComplementLength = 40;
    public const int EmailContactType = 6;

    public static IEndpointRouteBuilder MapCompanyEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/companies/{companyId:long}", GetCompanyByIdAsync)
            .WithName("GetCompanyById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/companies", CreateCompanyAsync)
            .WithName("CreateCompany")
            .RequireAuthorization(CreateCompanyPolicy);
        endpoints.MapPut("/api/v1/companies/{companyId:long}", UpdateCompanyAsync)
            .WithName("UpdateCompany")
            .RequireAuthorization(UpdateCompanyPolicy);
        endpoints.MapDelete("/api/v1/companies/{companyId:long}", DeleteCompanyAsync)
            .WithName("DeleteCompany")
            .RequireAuthorization(DeleteCompanyPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetCompanyByIdAsync(
        long companyId,
        HttpContext httpContext,
        ICompanyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (companyId <= 0)
        {
            return InvalidCompanyId();
        }

        try
        {
            var detail = await repository.GetDetailAsync(companyId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "COMPANY_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreateCompanyAsync(
        CompanyWriteRequest request,
        HttpContext httpContext,
        ICompanyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, out var errors);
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

    private static async Task<IResult> UpdateCompanyAsync(
        long companyId,
        CompanyWriteRequest request,
        HttpContext httpContext,
        ICompanyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (companyId <= 0)
        {
            return InvalidCompanyId();
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(companyId, input, cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteCompanyAsync(
        long companyId,
        HttpContext httpContext,
        ICompanyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        if (companyId <= 0)
        {
            return InvalidCompanyId();
        }

        try
        {
            var result = await repository.DeleteAsync(companyId, cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static CompanyWriteInput? TryBuildInput(
        CompanyWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        string? code = null;
        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            code = request.Code.Trim();
            if (code.Length > MaximumCodeLength)
            {
                validation["code"] =
                    [$"Code must not exceed {MaximumCodeLength} characters."];
            }
            else if (!code.All(char.IsAsciiDigit))
            {
                validation["code"] = ["Code must contain only digits."];
            }
        }

        var corporateName = RequiredText(
            request.CorporateName,
            MaximumCorporateNameLength,
            "corporateName",
            "Corporate name is required.",
            validation);
        var fantasyName = RequiredText(
            request.FantasyName,
            MaximumFantasyNameLength,
            "fantasyName",
            "Fantasy name is required.",
            validation);
        var cnpj = RequiredText(
            request.Cnpj,
            MaximumCnpjLength,
            "cnpj",
            "CNPJ is required.",
            validation);
        var stateRegistration = OptionalText(
            request.StateRegistration,
            MaximumStateRegistrationLength,
            "stateRegistration",
            validation);
        var stateRegistrationLinked = OptionalText(
            request.StateRegistrationLinked,
            MaximumStateRegistrationLength,
            "stateRegistrationLinked",
            validation);
        var municipalRegistration = OptionalText(
            request.MunicipalRegistration,
            MaximumStateRegistrationLength,
            "municipalRegistration",
            validation);
        var distributorName = OptionalText(
            request.DistributorName,
            MaximumDistributorNameLength,
            "distributorName",
            validation);
        var juntaRegistration = OptionalText(
            request.JuntaRegistration,
            MaximumStateRegistrationLength,
            "juntaRegistration",
            validation);

        if (request.StorageCapacity is < 0 or > MaximumStorageCapacity)
        {
            validation["storageCapacity"] =
                ["Storage capacity must be between 0 and 9999999.999."];
        }
        else if (request.StorageCapacity is not null
            && decimal.Round(request.StorageCapacity.Value, 3) != request.StorageCapacity.Value)
        {
            validation["storageCapacity"] =
                ["Storage capacity must have at most 3 decimal places."];
        }

        var isMicroCompany = request.IsMicroCompany ?? 0;
        if (isMicroCompany is not (0 or 1))
        {
            validation["isMicroCompany"] = ["Micro company flag must be 0 or 1."];
        }

        var isPresumedProfit = request.IsPresumedProfit ?? 0;
        if (isPresumedProfit is not (0 or 1))
        {
            validation["isPresumedProfit"] = ["Presumed profit flag must be 0 or 1."];
        }

        if (request.CompanyType is not (>= 1 and <= 3))
        {
            validation["companyType"] = ["Company type must be between 1 and 3."];
        }

        if (request.Crt is not (>= 1 and <= 3))
        {
            validation["crt"] = ["CRT must be between 1 and 3."];
        }

        var cscId = OptionalText(
            request.CscId,
            MaximumCscIdLength,
            "cscId",
            validation);
        var csc = NormalizeSecret(request.Csc, MaximumCscLength, "csc", validation);
        var cnae = OptionalText(request.Cnae, MaximumCnaeLength, "cnae", validation);
        var cscHomologId = OptionalText(
            request.CscHomologId,
            MaximumCscIdLength,
            "cscHomologId",
            validation);
        var cscHomolog = NormalizeSecret(
            request.CscHomolog,
            MaximumCscLength,
            "cscHomolog",
            validation);
        var siteMercadoStoreId = OptionalText(
            request.SiteMercadoStoreId,
            MaximumSiteMercadoStoreIdLength,
            "siteMercadoStoreId",
            validation);
        var siteMercadoClientId = OptionalText(
            request.SiteMercadoClientId,
            MaximumSiteMercadoClientIdLength,
            "siteMercadoClientId",
            validation);
        var siteMercadoClientSecret = NormalizeSecret(
            request.SiteMercadoClientSecret,
            MaximumSiteMercadoClientSecretLength,
            "siteMercadoClientSecret",
            validation);
        var address = BuildAddress(request.Address, validation);
        var contacts = BuildContacts(request.Contacts, validation);

        if (validation.Count > 0)
        {
            return null;
        }

        return new CompanyWriteInput(
            code,
            corporateName!,
            fantasyName!,
            cnpj!,
            stateRegistration,
            stateRegistrationLinked,
            municipalRegistration,
            distributorName,
            juntaRegistration,
            request.StorageCapacity,
            isMicroCompany,
            isPresumedProfit,
            request.CompanyType!.Value,
            request.Crt!.Value,
            cscId,
            csc,
            cnae,
            cscHomologId,
            cscHomolog,
            siteMercadoStoreId,
            siteMercadoClientId,
            siteMercadoClientSecret,
            address,
            contacts);
    }

    internal static bool TryParseCompanyId(string? value, out long companyId)
    {
        companyId = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out companyId)
            && companyId > 0;
    }

    private static CompanyAddressInput? BuildAddress(
        CompanyAddressRequest? request,
        Dictionary<string, string[]> validation)
    {
        if (request is null)
        {
            validation["address"] = ["Address is required."];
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

        var number = OptionalText(
            request.Number,
            MaximumAddressNumberLength,
            "address.number",
            validation);
        var complement = OptionalText(
            request.Complement,
            MaximumAddressComplementLength,
            "address.complement",
            validation);
        var district = OptionalText(
            request.District,
            MaximumDistrictLength,
            "address.district",
            validation);
        var zipCode = OptionalText(
            request.ZipCode,
            MaximumZipCodeLength,
            "address.zipCode",
            validation);
        var city = OptionalText(
            request.City,
            MaximumCityLength,
            "address.city",
            validation);
        var state = OptionalText(
            request.State,
            MaximumStateLength,
            "address.state",
            validation);
        var country = OptionalText(
            request.Country,
            MaximumCountryLength,
            "address.country",
            validation);
        var reference = OptionalText(
            request.Reference,
            MaximumReferenceLength,
            "address.reference",
            validation);

        if (request.Ibge is < 0)
        {
            validation["address.ibge"] = ["Ibge code must be zero or greater."];
        }

        return new CompanyAddressInput(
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

    private static CompanyContactInput[]? BuildContacts(
        CompanyContactRequest[]? requests,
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

        var contacts = new List<CompanyContactInput>(requests.Length);
        for (var index = 0; index < requests.Length; index++)
        {
            var request = requests[index];
            var prefix = $"contacts[{index}]";
            if (request.Type is not (>= 1 and <= 9))
            {
                validation[$"{prefix}.type"] = ["Contact type must be between 1 and 9."];
            }

            var description1 = OptionalText(
                request.Description1,
                MaximumContactLength,
                $"{prefix}.description1",
                validation);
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

            var description2 = OptionalText(
                request.Description2,
                MaximumContactLength,
                $"{prefix}.description2",
                validation);

            contacts.Add(new CompanyContactInput(
                request.Type ?? 0,
                description1,
                description2));
        }

        return [.. contacts];
    }

    private static string? RequiredText(
        string? value,
        int maximumLength,
        string field,
        string missingMessage,
        Dictionary<string, string[]> validation)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            validation[field] = [missingMessage];
            return null;
        }

        if (trimmed.Length > maximumLength)
        {
            validation[field] = [$"Value must not exceed {maximumLength} characters."];
            return null;
        }

        return trimmed;
    }

    private static string? OptionalText(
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

    private static string? NormalizeSecret(
        string? value,
        int maximumLength,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maximumLength)
        {
            validation[field] = [$"Value must not exceed {maximumLength} characters."];
            return null;
        }

        return trimmed;
    }

    private static IResult MapWriteResult(
        CompanyWriteResult result,
        bool created,
        bool deleted = false) =>
        result.Outcome switch
        {
            CompanyWriteOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(
                        new { id = result.CompanyId, code = result.Code },
                        statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.CompanyId, code = result.Code }),
            CompanyWriteOutcome.NotFound => Results.NotFound(
                new { error = "COMPANY_NOT_FOUND" }),
            CompanyWriteOutcome.DuplicateCode => Results.Conflict(
                new { error = "COMPANY_CODE_IN_USE" }),
            CompanyWriteOutcome.InUse => Results.Conflict(
                new { error = "COMPANY_IN_USE" }),
            _ => Unavailable()
        };

    private static bool TryReadActor(
        ClaimsPrincipal principal,
        out long userId,
        out long companyId)
    {
        userId = 0;
        companyId = 0;
        var userClaim = principal.FindFirst("sub") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        var companyClaim = principal.FindFirst("company_id");
        return TryParseCompanyId(userClaim?.Value, out userId)
            && TryParseCompanyId(companyClaim?.Value, out companyId);
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidCompanyId() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["companyId"] = ["Company id must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "COMPANY_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult Unavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Company").LogError(
            "Company {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Unavailable();
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Company").LogError(
            "Company {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "COMPANY_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "COMPANY_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.BadRequest(new { error = "COMPANY_REFERENCE_MISSING" });
        }

        return Unavailable();
    }
}
