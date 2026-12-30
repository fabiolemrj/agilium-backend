using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Returns;
using MySqlConnector;

namespace Agilium.Manager.API.Returns;

public sealed record ReturnItemRequest(
    string? SaleItemId,
    double? Quantity,
    double? Value);

public sealed record ReturnWriteRequest(
    string? SaleId,
    string? ReasonId,
    string? Observation,
    ReturnItemRequest[]? Items);

public static class ReturnEndpoint
{
    public const string CreateReturnPolicy = "CanCreateReturns";
    public const string CreateReturnTag = "TAG:2168";
    public const string UpdateReturnPolicy = "CanUpdateReturns";
    public const string UpdateReturnTag = "TAG:2171";
    public const string CancelReturnPolicy = "CanCancelReturns";
    public const string CancelReturnTag = "TAG:2169";
    public const string RealizeReturnPolicy = "CanRealizeReturns";
    public const string RealizeReturnTag = "TAG:2173";
    public const string VoucherReturnPolicy = "CanGenerateReturnVoucher";
    public const string VoucherReturnTag = "TAG:2174";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumObservationLength = 200;
    public const int MaximumItems = 200;

    public static IEndpointRouteBuilder MapReturnEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/returns", GetReturnsAsync)
            .WithName("GetReturns")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/lookups", GetReturnLookupsAsync)
            .WithName("GetReturnLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/sales/{saleId}/items", GetSaleItemsAsync)
            .WithName("GetReturnSaleItems")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/{returnId}", GetReturnByIdAsync)
            .WithName("GetReturnById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/{returnId}/items", GetReturnItemsAsync)
            .WithName("GetReturnItems")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/{returnId}/sale-items", GetReturnSaleItemsAsync)
            .WithName("GetReturnSaleItemList")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/returns/{returnId}/voucher", GetReturnVoucherAsync)
            .WithName("GetReturnVoucher")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/returns", CreateReturnAsync)
            .WithName("CreateReturn")
            .RequireAuthorization(CreateReturnPolicy);
        endpoints.MapPut("/api/v1/returns/{returnId}", UpdateReturnAsync)
            .WithName("UpdateReturn")
            .RequireAuthorization(UpdateReturnPolicy);
        endpoints.MapPost("/api/v1/returns/{returnId}/cancel", CancelReturnAsync)
            .WithName("CancelReturn")
            .RequireAuthorization(CancelReturnPolicy);
        endpoints.MapPost("/api/v1/returns/{returnId}/realize", RealizeReturnAsync)
            .WithName("RealizeReturn")
            .RequireAuthorization(RealizeReturnPolicy);
        endpoints.MapPost("/api/v1/returns/{returnId}/voucher", GenerateReturnVoucherAsync)
            .WithName("GenerateReturnVoucher")
            .RequireAuthorization(VoucherReturnPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetReturnsAsync(
        HttpContext httpContext,
        IReturnRepository repository,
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
                && parsedStatus is >= 0 and <= 2)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be 0, 1 or 2."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new ReturnQuery(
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

    private static async Task<IResult> GetReturnLookupsAsync(
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        string? date,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        DateTime? parsedDate = null;
        if (!string.IsNullOrWhiteSpace(date))
        {
            if (DateTime.TryParseExact(
                    date.Trim(),
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var value))
            {
                parsedDate = value;
            }
            else
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["date"] = ["Date must use the yyyy-MM-dd format."]
                });
            }
        }

        try
        {
            var lookups = await repository.GetLookupsAsync(companyId, parsedDate, cancellationToken);
            return Results.Ok(lookups);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "lookups");
        }
    }

    private static async Task<IResult> GetSaleItemsAsync(
        string saleId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(saleId, out var parsedSaleId))
        {
            return InvalidIdentifier("saleId", "Sale id must be a positive integer.");
        }

        try
        {
            var saleItems = await repository.GetSaleItemsAsync(
                companyId,
                parsedSaleId,
                cancellationToken);
            return saleItems is null ? SaleNotFound() : Results.Ok(saleItems);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "sale items");
        }
    }

    private static async Task<IResult> GetReturnByIdAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedReturnId, cancellationToken);
            return detail is null ? ReturnNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetReturnItemsAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var items = await repository.GetItemsAsync(companyId, parsedReturnId, cancellationToken);
            return items is null ? ReturnNotFound() : Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "item list");
        }
    }

    private static async Task<IResult> GetReturnSaleItemsAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var items = await repository.GetReturnSaleItemsAsync(
                companyId,
                parsedReturnId,
                cancellationToken);
            return items is null ? ReturnNotFound() : Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "sale item list");
        }
    }

    private static async Task<IResult> GetReturnVoucherAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var voucher = await repository.GetVoucherAsync(
                companyId,
                parsedReturnId,
                cancellationToken);
            return voucher is null ? ReturnNotFound() : Results.Ok(voucher);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "voucher");
        }
    }

    private static async Task<IResult> CreateReturnAsync(
        ReturnWriteRequest request,
        HttpContext httpContext,
        IReturnRepository repository,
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
            return MapWriteResult(result, created: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateReturnAsync(
        string returnId,
        ReturnWriteRequest request,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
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
                parsedReturnId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> CancelReturnAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var result = await repository.CancelAsync(companyId, parsedReturnId, cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "cancel");
        }
    }

    private static async Task<IResult> RealizeReturnAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var result = await repository.RealizeAsync(
                companyId,
                ReadUserName(httpContext.User),
                parsedReturnId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "realize");
        }
    }

    private static async Task<IResult> GenerateReturnVoucherAsync(
        string returnId,
        HttpContext httpContext,
        IReturnRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(returnId, out var parsedReturnId))
        {
            return InvalidIdentifier("returnId", "Return id must be a positive integer.");
        }

        try
        {
            var result = await repository.GenerateVoucherAsync(
                companyId,
                parsedReturnId,
                cancellationToken);
            return MapWriteResult(result, created: true, voucher: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "voucher");
        }
    }

    internal static ReturnWriteInput? TryBuildInput(
        ReturnWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        long saleId = 0;
        if (!TryParseLong(request.SaleId, out saleId))
        {
            validation["saleId"] = ["Sale id must be a positive integer."];
        }

        long reasonId = 0;
        if (!TryParseLong(request.ReasonId, out reasonId))
        {
            validation["reasonId"] = ["Reason id must be a positive integer."];
        }

        var observation = request.Observation?.Trim();
        if (observation is { Length: > MaximumObservationLength })
        {
            validation["observation"] =
                [$"Observation must not exceed {MaximumObservationLength} characters."];
        }

        var items = new List<ReturnItemInput>();
        if (request.Items is null || request.Items.Length == 0)
        {
            validation["items"] = ["At least one item is required."];
        }
        else if (request.Items.Length > MaximumItems)
        {
            validation["items"] = [$"At most {MaximumItems} items are allowed."];
        }
        else
        {
            foreach (var item in request.Items)
            {
                if (!TryParseLong(item.SaleItemId, out var saleItemId))
                {
                    validation["items"] = ["Each item must reference a sale item."];
                    break;
                }

                var quantity = item.Quantity ?? 0;
                if (double.IsNaN(quantity) || double.IsInfinity(quantity) || quantity <= 0)
                {
                    validation["items"] = ["Each item quantity must be greater than zero."];
                    break;
                }

                var value = item.Value ?? 0;
                if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
                {
                    validation["items"] = ["Each item value must be zero or greater."];
                    break;
                }

                items.Add(new ReturnItemInput(saleItemId, quantity, value));
            }
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new ReturnWriteInput(
            saleId,
            reasonId,
            string.IsNullOrEmpty(observation) ? null : observation,
            items);
    }

    private static IResult MapWriteResult(
        ReturnWriteResult result,
        bool created,
        bool voucher = false) =>
        result.Outcome switch
        {
            ReturnWriteOutcome.Success => voucher
                ? Results.Json(
                    new
                    {
                        id = result.ReturnId,
                        code = result.VoucherCode,
                        barcode = result.VoucherBarcode,
                        value = result.VoucherValue
                    },
                    statusCode: StatusCodes.Status201Created)
                : created
                    ? Results.Json(
                        new { id = result.ReturnId },
                        statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.ReturnId }),
            ReturnWriteOutcome.NotFound => ReturnNotFound(),
            ReturnWriteOutcome.NotOpen => Results.Conflict(new { error = "RETURN_NOT_OPEN" }),
            ReturnWriteOutcome.NotRealized => Results.Conflict(
                new { error = "RETURN_NOT_REALIZED" }),
            ReturnWriteOutcome.VoucherExists => Results.Conflict(
                new { error = "RETURN_VOUCHER_EXISTS" }),
            ReturnWriteOutcome.InvalidSale => FieldValidation(
                "saleId",
                "Sale was not found or is not active for this company."),
            ReturnWriteOutcome.InvalidReason => FieldValidation(
                "reasonId",
                "Reason was not found or is not active for this company."),
            ReturnWriteOutcome.InvalidItem => FieldValidation(
                "items",
                "Items must reference active sale items with returned quantity up to the sold quantity."),
            ReturnWriteOutcome.WithoutStock => Results.Conflict(
                new { error = "RETURN_WITHOUT_STOCK" }),
            ReturnWriteOutcome.ItemNotActive => Results.Conflict(
                new { error = "RETURN_ITEM_NOT_ACTIVE" }),
            ReturnWriteOutcome.Conflict => Results.Conflict(
                new { error = "RETURN_WRITE_CONFLICT" }),
            _ => Unavailable()
        };

    private static IResult FieldValidation(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [message]
        });

    private static bool TryParseLong(string? value, out long parsed)
    {
        parsed = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out parsed)
            && parsed > 0;
    }

    private static bool TryParsePositiveId(string? value, out long id) =>
        TryParseLong(value, out id);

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

    private static string ReadUserName(ClaimsPrincipal principal)
    {
        var name = principal.FindFirst("unique_name")?.Value
            ?? principal.FindFirst(ClaimTypes.Name)?.Value
            ?? principal.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(name))
        {
            return "api";
        }

        return name.Length <= 50 ? name : name[..50];
    }

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ReturnDirectory").LogError(
            "Return {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "RETURN_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult ReturnNotFound() =>
        Results.NotFound(new { error = "RETURN_NOT_FOUND" });

    private static IResult SaleNotFound() =>
        Results.NotFound(new { error = "RETURN_SALE_NOT_FOUND" });

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidIdentifier(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [message]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "RETURN_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ReturnDirectory").LogError(
            "Return {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "RETURN_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "RETURN_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "RETURN_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
