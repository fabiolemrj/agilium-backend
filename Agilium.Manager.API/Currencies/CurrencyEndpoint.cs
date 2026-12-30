using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Currencies;
using MySqlConnector;

namespace Agilium.Manager.API.Currencies;

public sealed record CurrencyWriteRequest(
    string? Code,
    string? Name,
    int? Status,
    int? DocumentType,
    int? Type,
    double? Rate,
    int? ChangeStatus,
    string? ShortcutKey,
    string? ButtonColor,
    string? FontColor);

public static partial class CurrencyEndpoint
{
    public const string CreatePolicy = "CanCreateCurrencies";
    public const string CreateTag = "TAG:2128";
    public const string UpdatePolicy = "CanUpdateCurrencies";
    public const string UpdateTag = "TAG:2131";
    public const string DeletePolicy = "CanDeleteCurrencies";
    public const string DeleteTag = "TAG:2129";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumCodeLength = 6;
    public const int MaximumNameLength = 50;
    public const int MaximumRate = 100;
    public const int DefaultType = 1;
    public const int DefaultDocumentType = 1;
    public const string DefaultButtonColor = "#f0f0f0";
    public const string DefaultFontColor = "#000000";

    public static readonly int[] SupportedTypes =
        [1, 2, 3, 4, 5, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 99];

    public static readonly int[] SupportedDocumentTypes = [1, 2, 3];

    public static readonly string[] SupportedShortcuts =
    [
        string.Empty,
        "F2",
        "F3",
        "F4",
        "F7",
        "F8",
        "F9",
        "F11",
        "Ctrl+1",
        "Ctrl+2",
        "Ctrl+3",
        "Ctrl+4",
        "Ctrl+5",
        "Ctrl+6",
        "Ctrl+7",
        "Ctrl+8",
        "Ctrl+9",
        "Ctrl+0"
    ];

    public static IEndpointRouteBuilder MapCurrencyEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/currencies", GetCurrenciesAsync)
            .WithName("GetCurrencies")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/currencies/{currencyId}", GetCurrencyByIdAsync)
            .WithName("GetCurrencyById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/currencies", CreateCurrencyAsync)
            .WithName("CreateCurrency")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/currencies/{currencyId}", UpdateCurrencyAsync)
            .WithName("UpdateCurrency")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/currencies/{currencyId}", DeleteCurrencyAsync)
            .WithName("DeleteCurrency")
            .RequireAuthorization(DeletePolicy);

        return endpoints;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColorRegex();

    private static async Task<IResult> GetCurrenciesAsync(
        HttpContext httpContext,
        ICurrencyRepository repository,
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
            var query = new CurrencyQuery(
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

    private static async Task<IResult> GetCurrencyByIdAsync(
        string currencyId,
        HttpContext httpContext,
        ICurrencyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(currencyId, out var parsedCurrencyId))
        {
            return InvalidIdentifier("currencyId");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedCurrencyId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "CURRENCY_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CreateCurrencyAsync(
        CurrencyWriteRequest request,
        HttpContext httpContext,
        ICurrencyRepository repository,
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

    private static async Task<IResult> UpdateCurrencyAsync(
        string currencyId,
        CurrencyWriteRequest request,
        HttpContext httpContext,
        ICurrencyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(currencyId, out var parsedCurrencyId))
        {
            return InvalidIdentifier("currencyId");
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
                parsedCurrencyId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false, deleted: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteCurrencyAsync(
        string currencyId,
        HttpContext httpContext,
        ICurrencyRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(currencyId, out var parsedCurrencyId))
        {
            return InvalidIdentifier("currencyId");
        }

        try
        {
            var result = await repository.DeleteAsync(companyId, parsedCurrencyId, cancellationToken);
            return MapWriteResult(result, created: false, deleted: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static CurrencyWriteInput? TryBuildInput(
        CurrencyWriteRequest request,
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

        var documentType = request.DocumentType ?? DefaultDocumentType;
        if (!SupportedDocumentTypes.Contains(documentType))
        {
            validation["documentType"] = ["Document type must be 1, 2 or 3."];
        }

        var type = request.Type ?? DefaultType;
        if (!SupportedTypes.Contains(type))
        {
            validation["type"] = ["Currency type is not supported."];
        }

        if (request.Rate is not null && (request.Rate < 0 || request.Rate > MaximumRate))
        {
            validation["rate"] = [$"Rate must be between 0 and {MaximumRate}."];
        }

        if (request.ChangeStatus is not (null or 0 or 1))
        {
            validation["changeStatus"] = ["Change status must be 0 or 1."];
        }

        string? shortcutKey = null;
        var shortcutText = request.ShortcutKey?.Trim() ?? string.Empty;
        if (shortcutText.Length > 0)
        {
            var canonical = SupportedShortcuts.FirstOrDefault(
                item => string.Equals(item, shortcutText, StringComparison.OrdinalIgnoreCase));
            if (canonical is null)
            {
                validation["shortcutKey"] = ["Shortcut key is not supported."];
            }
            else
            {
                shortcutKey = canonical;
            }
        }

        var buttonColor = NormalizeColor(
            request.ButtonColor,
            DefaultButtonColor,
            "buttonColor",
            validation);
        var fontColor = NormalizeColor(
            request.FontColor,
            DefaultFontColor,
            "fontColor",
            validation);

        if (validation.Count > 0)
        {
            return null;
        }

        return new CurrencyWriteInput(
            code,
            name,
            request.Status ?? 1,
            documentType,
            type,
            request.Rate,
            request.ChangeStatus ?? 1,
            shortcutKey,
            buttonColor,
            fontColor);
    }

    private static string NormalizeColor(
        string? value,
        string fallback,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var trimmed = value.Trim();
        if (!HexColorRegex().IsMatch(trimmed))
        {
            validation[field] = ["Color must use the #RRGGBB format."];
            return fallback;
        }

        return trimmed.ToLowerInvariant();
    }

    private static IResult MapWriteResult(
        CurrencyWriteResult result,
        bool created,
        bool deleted) =>
        result.Outcome switch
        {
            CurrencyOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(new { id = result.Id }, statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id }),
            CurrencyOutcome.NotFound => Results.NotFound(new { error = "CURRENCY_NOT_FOUND" }),
            CurrencyOutcome.InUse => Results.Conflict(new { error = "CURRENCY_IN_USE" }),
            CurrencyOutcome.CodeInUse => Results.Conflict(new { error = "CURRENCY_CODE_IN_USE" }),
            CurrencyOutcome.ShortcutInUse => Results.Conflict(
                new { error = "CURRENCY_SHORTCUT_IN_USE", currency = result.ConflictName }),
            CurrencyOutcome.Conflict => Results.Conflict(
                new { error = "CURRENCY_WRITE_CONFLICT" }),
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
            new { error = "CURRENCY_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Currency").LogError(
            "Currency {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "CURRENCY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("Currency").LogError(
            "Currency {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "CURRENCY_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "CURRENCY_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "CURRENCY_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
