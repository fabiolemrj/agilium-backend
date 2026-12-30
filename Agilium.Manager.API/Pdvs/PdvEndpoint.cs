using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Pdvs;
using MySqlConnector;

namespace Agilium.Manager.API.Pdvs;

public sealed record PdvWriteRequest(
    string? Code,
    string? Name,
    int? Status,
    string? StockId,
    string? CertificatePath,
    string? CertificatePassword,
    string? PrinterName,
    string? PrinterPort,
    int? UsesDrawer,
    int? ScaleModel,
    int? ScaleHandshake,
    int? ScaleParity,
    int? ScaleStopBits,
    int? ScaleDataBits,
    int? ScaleBaudRate,
    string? ScalePort);

public static class PdvEndpoint
{
    public const string CreatePolicy = "CanCreatePdvs";
    public const string CreateTag = "TAG:2121";
    public const string UpdatePolicy = "CanUpdatePdvs";
    public const string UpdateTag = "TAG:2124";
    public const string DeletePolicy = "CanDeletePdvs";
    public const string DeleteTag = "TAG:2122";
    public const string DetachMachinePolicy = "CanDetachPdvMachine";
    public const string DetachMachineTag = "TAG:2126";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumCodeLength = 6;
    public const int MaximumNameLength = 50;
    public const int MaximumCertificatePathLength = 255;
    public const int MaximumCertificatePasswordLength = 30;
    public const int MaximumPrinterNameLength = 100;
    public const int MaximumPrinterPortLength = 20;
    public const int MaximumScalePortLength = 20;
    public const int MinimumBalanceIndex = -1;
    public const int MaximumBalanceIndex = 99;
    public const int MaximumBalanceDataBits = 32;
    public const int MaximumBalanceBaudRate = 1_000_000;

    public static IEndpointRouteBuilder MapPdvEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/pdvs", GetPdvsAsync)
            .WithName("GetPdvs")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/pdvs/lookups", GetPdvLookupsAsync)
            .WithName("GetPdvLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/pdvs/{pdvId}", GetPdvByIdAsync)
            .WithName("GetPdvById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/pdvs", CreatePdvAsync)
            .WithName("CreatePdv")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/pdvs/{pdvId}", UpdatePdvAsync)
            .WithName("UpdatePdv")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/pdvs/{pdvId}", DeletePdvAsync)
            .WithName("DeletePdv")
            .RequireAuthorization(DeletePolicy);
        endpoints.MapPost("/api/v1/pdvs/{pdvId}/detach-machine", DetachMachineAsync)
            .WithName("DetachPdvMachine")
            .RequireAuthorization(DetachMachinePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetPdvsAsync(
        HttpContext httpContext,
        IPdvRepository repository,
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
            var query = new PdvQuery(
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

    private static async Task<IResult> GetPdvLookupsAsync(
        HttpContext httpContext,
        IPdvRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        try
        {
            var lookups = await repository.GetLookupsAsync(companyId, cancellationToken);
            return Results.Ok(lookups);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "lookups");
        }
    }

    private static async Task<IResult> GetPdvByIdAsync(
        string pdvId,
        HttpContext httpContext,
        IPdvRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(pdvId, out var parsedPdvId))
        {
            return InvalidIdentifier("pdvId");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedPdvId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "PDV_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreatePdvAsync(
        PdvWriteRequest request,
        HttpContext httpContext,
        IPdvRepository repository,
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

    private static async Task<IResult> UpdatePdvAsync(
        string pdvId,
        PdvWriteRequest request,
        HttpContext httpContext,
        IPdvRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(pdvId, out var parsedPdvId))
        {
            return InvalidIdentifier("pdvId");
        }

        var input = TryBuildInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(companyId, parsedPdvId, input, cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeletePdvAsync(
        string pdvId,
        HttpContext httpContext,
        IPdvRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(pdvId, out var parsedPdvId))
        {
            return InvalidIdentifier("pdvId");
        }

        try
        {
            var result = await repository.DeleteAsync(companyId, parsedPdvId, cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    private static async Task<IResult> DetachMachineAsync(
        string pdvId,
        HttpContext httpContext,
        IPdvRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(pdvId, out var parsedPdvId))
        {
            return InvalidIdentifier("pdvId");
        }

        try
        {
            var result = await repository.DetachMachineAsync(
                companyId,
                parsedPdvId,
                cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "detach machine");
        }
    }

    internal static PdvWriteInput? TryBuildInput(
        PdvWriteRequest request,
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

        var stockId = 0L;
        if (!TryParsePositiveId(request.StockId, out stockId))
        {
            validation["stockId"] = ["Stock id must be a positive integer."];
        }

        var certificatePath = NormalizeOptional(request.CertificatePath);
        if (certificatePath?.Length > MaximumCertificatePathLength)
        {
            validation["certificatePath"] =
                [$"Certificate path must not exceed {MaximumCertificatePathLength} characters."];
        }

        string? certificatePassword = null;
        if (request.CertificatePassword is not null)
        {
            if (request.CertificatePassword.Length > MaximumCertificatePasswordLength)
            {
                validation["certificatePassword"] =
                    [
                        $"Certificate password must not exceed {MaximumCertificatePasswordLength} characters."
                    ];
            }
            else
            {
                certificatePassword = request.CertificatePassword;
            }
        }

        var printerName = NormalizeOptional(request.PrinterName);
        if (printerName?.Length > MaximumPrinterNameLength)
        {
            validation["printerName"] =
                [$"Printer name must not exceed {MaximumPrinterNameLength} characters."];
        }

        var printerPort = NormalizeOptional(request.PrinterPort);
        if (printerPort?.Length > MaximumPrinterPortLength)
        {
            validation["printerPort"] =
                [$"Printer port must not exceed {MaximumPrinterPortLength} characters."];
        }

        if (request.UsesDrawer is not (null or 0 or 1))
        {
            validation["usesDrawer"] = ["Uses drawer must be 0 or 1."];
        }

        var usesDrawer = request.UsesDrawer ?? 0;
        if (usesDrawer == 1 && printerPort is null)
        {
            validation["printerPort"] =
                ["Printer port is required when the cash drawer is enabled."];
        }

        var scaleModel = ValidateBalanceIndex(
            request.ScaleModel,
            "scaleModel",
            validation);
        var scaleHandshake = ValidateBalanceIndex(
            request.ScaleHandshake,
            "scaleHandshake",
            validation);
        var scaleParity = ValidateBalanceIndex(
            request.ScaleParity,
            "scaleParity",
            validation);
        var scaleStopBits = ValidateBalanceIndex(
            request.ScaleStopBits,
            "scaleStopBits",
            validation);

        var scaleDataBits = request.ScaleDataBits ?? 0;
        if (scaleDataBits < 0 || scaleDataBits > MaximumBalanceDataBits)
        {
            validation["scaleDataBits"] =
                [$"Scale data bits must be between 0 and {MaximumBalanceDataBits}."];
        }

        var scaleBaudRate = request.ScaleBaudRate ?? 0;
        if (scaleBaudRate < 0 || scaleBaudRate > MaximumBalanceBaudRate)
        {
            validation["scaleBaudRate"] =
                [$"Scale baud rate must be between 0 and {MaximumBalanceBaudRate}."];
        }

        var scalePort = NormalizeOptional(request.ScalePort);
        if (scalePort?.Length > MaximumScalePortLength)
        {
            validation["scalePort"] =
                [$"Scale port must not exceed {MaximumScalePortLength} characters."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new PdvWriteInput(
            code,
            name,
            request.Status ?? 1,
            stockId,
            certificatePath,
            certificatePassword,
            printerName,
            printerPort,
            usesDrawer,
            scaleModel,
            scaleHandshake,
            scaleParity,
            scaleStopBits,
            scaleDataBits,
            scaleBaudRate,
            scalePort);
    }

    private static int ValidateBalanceIndex(
        int? value,
        string field,
        Dictionary<string, string[]> validation)
    {
        var resolved = value ?? MinimumBalanceIndex;
        if (resolved < MinimumBalanceIndex || resolved > MaximumBalanceIndex)
        {
            validation[field] =
                [$"Value must be between {MinimumBalanceIndex} and {MaximumBalanceIndex}."];
        }

        return resolved;
    }

    private static string? NormalizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }

    private static IResult MapWriteResult(
        PdvWriteResult result,
        bool created,
        bool deleted) =>
        result.Outcome switch
        {
            PdvOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(new { id = result.Id }, statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id }),
            PdvOutcome.NotFound => Results.NotFound(new { error = "PDV_NOT_FOUND" }),
            PdvOutcome.InUse => Results.Conflict(new { error = "PDV_IN_USE" }),
            PdvOutcome.CodeInUse => Results.Conflict(new { error = "PDV_CODE_IN_USE" }),
            PdvOutcome.MachineNotAssociated => Results.Conflict(
                new { error = "PDV_MACHINE_NOT_ASSOCIATED" }),
            PdvOutcome.InvalidStock => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["stockId"] = ["Stock was not found for this company."]
                }),
            PdvOutcome.Conflict => Results.Conflict(new { error = "PDV_WRITE_CONFLICT" }),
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
            new { error = "PDV_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Pdv").LogError(
            "Pdv {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "PDV_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Pdv").LogError(
            "Pdv {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PDV_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "PDV_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "PDV_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
