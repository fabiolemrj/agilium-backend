using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Employees;
using MySqlConnector;

namespace Agilium.Manager.API.Employees;

public sealed record EmployeeAddressRequest(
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

public sealed record EmployeeWriteRequest(
    string? Code,
    string? Name,
    int? Status,
    int? Shift,
    int? NightShift,
    int? Role,
    string? Cpf,
    string? Rg,
    DateOnly? HiredAt,
    DateOnly? DismissedAt,
    string? RfidCode,
    string? UserId,
    EmployeeAddressRequest? Address);

public static class EmployeeEndpoint
{
    public const string CreatePolicy = "CanCreateEmployees";
    public const string CreateTag = "TAG:2032";
    public const string UpdatePolicy = "CanUpdateEmployees";
    public const string UpdateTag = "TAG:2035";
    public const string DeletePolicy = "CanDeleteEmployees";
    public const string DeleteTag = "TAG:2033";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumCodeLength = 6;
    public const int MaximumNameLength = 50;
    public const int MaximumCpfLength = 15;
    public const int MaximumRgLength = 20;
    public const int MaximumRfidLength = 50;
    public const int MaximumStreetLength = 90;
    public const int MaximumAddressNumberLength = 20;
    public const int MaximumAddressComplementLength = 40;
    public const int MaximumDistrictLength = 75;
    public const int MaximumZipCodeLength = 9;
    public const int MaximumCityLength = 65;
    public const int MaximumStateLength = 2;
    public const int MaximumCountryLength = 30;
    public const int MaximumReferenceLength = 100;
    public const int DefaultShift = 1;
    public const int DefaultRole = 1;

    public static IEndpointRouteBuilder MapEmployeeEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/employees", GetEmployeesAsync)
            .WithName("GetEmployees")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/employees/lookups", GetEmployeeLookupsAsync)
            .WithName("GetEmployeeLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/employees/{employeeId}", GetEmployeeByIdAsync)
            .WithName("GetEmployeeById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/employees", CreateEmployeeAsync)
            .WithName("CreateEmployee")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/employees/{employeeId}", UpdateEmployeeAsync)
            .WithName("UpdateEmployee")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/employees/{employeeId}", DeleteEmployeeAsync)
            .WithName("DeleteEmployee")
            .RequireAuthorization(DeletePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetEmployeesAsync(
        HttpContext httpContext,
        IEmployeeRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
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

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new EmployeeQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "list");
        }
    }

    private static async Task<IResult> GetEmployeeLookupsAsync(
        HttpContext httpContext,
        IEmployeeRepository repository,
        ILoggerFactory loggerFactory,
        string? employeeId,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        long? parsedEmployeeId = null;
        if (!string.IsNullOrWhiteSpace(employeeId))
        {
            if (!TryParsePositiveId(employeeId, out var id))
            {
                return InvalidIdentifier("employeeId");
            }

            parsedEmployeeId = id;
        }

        try
        {
            var lookups = await repository.GetLookupsAsync(
                companyId,
                parsedEmployeeId,
                cancellationToken);
            return Results.Ok(lookups);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "lookups");
        }
    }

    private static async Task<IResult> GetEmployeeByIdAsync(
        string employeeId,
        HttpContext httpContext,
        IEmployeeRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(employeeId, out var parsedEmployeeId))
        {
            return InvalidIdentifier("employeeId");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedEmployeeId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "EMPLOYEE_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreateEmployeeAsync(
        EmployeeWriteRequest request,
        HttpContext httpContext,
        IEmployeeRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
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
            var result = await repository.CreateAsync(companyId, input, cancellationToken);
            return MapWriteResult(result, created: true, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateEmployeeAsync(
        string employeeId,
        EmployeeWriteRequest request,
        HttpContext httpContext,
        IEmployeeRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(employeeId, out var parsedEmployeeId))
        {
            return InvalidIdentifier("employeeId");
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(
                companyId,
                parsedEmployeeId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteEmployeeAsync(
        string employeeId,
        HttpContext httpContext,
        IEmployeeRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(employeeId, out var parsedEmployeeId))
        {
            return InvalidIdentifier("employeeId");
        }

        try
        {
            var result = await repository.DeleteAsync(companyId, parsedEmployeeId, cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static EmployeeWriteInput? TryBuildInput(
        EmployeeWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        string? code = null;
        var codeText = request.Code?.Trim();
        if (!string.IsNullOrEmpty(codeText))
        {
            if (codeText.Length > MaximumCodeLength
                || !codeText.All(character => character is >= '0' and <= '9'))
            {
                validation["code"] =
                    [$"Code must have up to {MaximumCodeLength} numeric characters."];
            }
            else
            {
                code = codeText;
            }
        }

        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            validation["name"] = ["Name is required."];
        }
        else if (name.Length > MaximumNameLength)
        {
            validation["name"] = [$"Name must not exceed {MaximumNameLength} characters."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        var shift = request.Shift ?? DefaultShift;
        if (shift is not (1 or 2))
        {
            validation["shift"] = ["Shift must be 1 (day) or 2 (night)."];
        }

        if (request.NightShift is not (null or 0 or 1))
        {
            validation["nightShift"] = ["Night shift must be 0 or 1."];
        }

        var role = request.Role ?? DefaultRole;
        if (role is not (1 or 2))
        {
            validation["role"] = ["Role must be 1 (standard user) or 2 (delivery)."];
        }

        var cpf = NormalizeOptional(request.Cpf, MaximumCpfLength, "cpf", validation);
        var rg = NormalizeOptional(request.Rg, MaximumRgLength, "rg", validation);
        var rfid = NormalizeOptional(request.RfidCode, MaximumRfidLength, "rfidCode", validation);

        if (request.HiredAt is not null
            && request.DismissedAt is not null
            && request.DismissedAt < request.HiredAt)
        {
            validation["dismissedAt"] = ["Dismissal date must not be before the hire date."];
        }

        long? userId = null;
        if (!string.IsNullOrWhiteSpace(request.UserId))
        {
            if (!TryParsePositiveId(request.UserId, out var parsedUserId))
            {
                validation["userId"] = ["User id must be a positive integer."];
            }
            else
            {
                userId = parsedUserId;
            }
        }

        var address = BuildAddress(request.Address, validation);

        if (validation.Count > 0)
        {
            return null;
        }

        return new EmployeeWriteInput(
            code,
            name,
            request.Status ?? 1,
            shift,
            request.NightShift ?? 0,
            role,
            cpf,
            rg,
            request.HiredAt,
            request.DismissedAt,
            rfid,
            userId,
            address);
    }

    private static EmployeeAddressInput? BuildAddress(
        EmployeeAddressRequest? request,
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
            request.Number,
            MaximumAddressNumberLength,
            "address.number",
            validation);
        var complement = NormalizeOptional(
            request.Complement,
            MaximumAddressComplementLength,
            "address.complement",
            validation);
        var district = NormalizeOptional(
            request.District,
            MaximumDistrictLength,
            "address.district",
            validation);
        var zipCode = NormalizeOptional(
            request.ZipCode,
            MaximumZipCodeLength,
            "address.zipCode",
            validation);
        var city = NormalizeOptional(
            request.City,
            MaximumCityLength,
            "address.city",
            validation);
        var state = NormalizeOptional(
            request.State,
            MaximumStateLength,
            "address.state",
            validation);
        var country = NormalizeOptional(
            request.Country,
            MaximumCountryLength,
            "address.country",
            validation);
        var reference = NormalizeOptional(
            request.Reference,
            MaximumReferenceLength,
            "address.reference",
            validation);

        if (request.Ibge is < 0)
        {
            validation["address.ibge"] = ["Ibge code must be zero or greater."];
        }

        return new EmployeeAddressInput(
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

    private static string? NormalizeOptional(
        string? value,
        int maximumLength,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maximumLength)
        {
            validation[field] = [$"Value must not exceed {maximumLength} characters."];
        }

        return trimmed;
    }

    private static IResult MapWriteResult(
        EmployeeWriteResult result,
        bool created,
        bool deleted) =>
        result.Outcome switch
        {
            EmployeeOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(new { id = result.Id }, statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id }),
            EmployeeOutcome.NotFound => Results.NotFound(new { error = "EMPLOYEE_NOT_FOUND" }),
            EmployeeOutcome.InUse => Results.Conflict(new { error = "EMPLOYEE_IN_USE" }),
            EmployeeOutcome.CodeInUse => Results.Conflict(new { error = "EMPLOYEE_CODE_IN_USE" }),
            EmployeeOutcome.UserInUse => Results.Conflict(new { error = "EMPLOYEE_USER_IN_USE" }),
            EmployeeOutcome.InvalidUser => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["userId"] = ["User was not found."]
                }),
            EmployeeOutcome.Conflict => Results.Conflict(
                new { error = "EMPLOYEE_WRITE_CONFLICT" }),
            _ => Unavailable()
        };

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

    private static IResult InvalidIdentifier(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = ["Identifier must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "EMPLOYEE_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Employee").LogError(
            "Employee {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "EMPLOYEE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Employee").LogError(
            "Employee {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "EMPLOYEE_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "EMPLOYEE_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "EMPLOYEE_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
