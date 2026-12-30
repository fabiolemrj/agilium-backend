using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Sales;
using MySqlConnector;

namespace Agilium.Manager.API.Sales;

public sealed record SaleCancelRequest(string? Reason);

public static class SaleEndpoint
{
    public const string CancelSalePolicy = "CanCancelSales";
    public const string CancelSaleTag = "TAG:2160";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int DefaultItemPageSize = 50;
    public const int MaximumItemPageSize = 100;
    public const int MaximumSearchLength = 100;
    public const int MinimumCancelReasonLength = 15;
    public const int MaximumCancelReasonLength = 500;

    public static IEndpointRouteBuilder MapSaleEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/sales", GetSalesAsync)
            .WithName("GetSales")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/sales/{saleId}", GetSaleAsync)
            .WithName("GetSale")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/sales/{saleId}/items", GetSaleItemsAsync)
            .WithName("GetSaleItems")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/sales/{saleId}/payments", GetSalePaymentsAsync)
            .WithName("GetSalePayments")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/sales/{saleId}/fiscal", GetSaleFiscalAsync)
            .WithName("GetSaleFiscal")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/sales/{saleId}/receipt", GetSaleReceiptAsync)
            .WithName("GetSaleReceipt")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/sales/{saleId}/cancel", CancelSaleAsync)
            .WithName("CancelSale")
            .RequireAuthorization(CancelSalePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetSalesAsync(
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? emission,
        string? documentType,
        string? from,
        string? to,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var validationErrors = new Dictionary<string, string[]>();
        ValidatePaging(page, pageSize, MaximumPageSize, validationErrors);

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        var statusFilter = TryReadRangeFilter(status, "status", 0, 1, validationErrors);
        var emissionFilter = TryReadRangeFilter(emission, "emission", 0, 3, validationErrors);
        var documentTypeFilter = TryReadRangeFilter(
            documentType,
            "documentType",
            1,
            2,
            validationErrors);

        DateTime? fromDate = TryReadDate(from, "from", validationErrors);
        DateTime? toDate = TryReadDate(to, "to", validationErrors);
        if (fromDate is not null && toDate is not null && fromDate > toDate)
        {
            validationErrors["to"] = ["End date must not be before the start date."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new SaleQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                emissionFilter,
                documentTypeFilter,
                fromDate,
                toDate,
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

    private static async Task<IResult> GetSaleAsync(
        string saleId,
        HttpContext httpContext,
        ISaleRepository repository,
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
            var detail = await repository.GetByIdAsync(companyId, parsedSaleId, cancellationToken);
            return detail is null ? SaleNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetSaleItemsAsync(
        string saleId,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        int page = 1,
        int pageSize = DefaultItemPageSize,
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

        var validationErrors = new Dictionary<string, string[]>();
        ValidatePaging(page, pageSize, MaximumItemPageSize, validationErrors);

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new SaleItemQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                page,
                pageSize);
            var items = await repository.GetItemsAsync(
                companyId,
                parsedSaleId,
                query,
                cancellationToken);
            return items is null ? SaleNotFound() : Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "item list");
        }
    }

    private static async Task<IResult> GetSalePaymentsAsync(
        string saleId,
        HttpContext httpContext,
        ISaleRepository repository,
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
            var payments = await repository.GetPaymentsAsync(
                companyId,
                parsedSaleId,
                cancellationToken);
            return payments is null ? SaleNotFound() : Results.Ok(payments);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "payment list");
        }
    }

    private static async Task<IResult> GetSaleFiscalAsync(
        string saleId,
        HttpContext httpContext,
        ISaleRepository repository,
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
            var fiscal = await repository.GetFiscalAsync(companyId, parsedSaleId, cancellationToken);
            return fiscal is null ? SaleNotFound() : Results.Ok(fiscal);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "fiscal info");
        }
    }

    private static async Task<IResult> GetSaleReceiptAsync(
        string saleId,
        HttpContext httpContext,
        ISaleRepository repository,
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
            var result = await repository.GetReceiptAsync(companyId, parsedSaleId, cancellationToken);
            return result.Outcome switch
            {
                SaleReceiptOutcome.Success => Results.Ok(result.Receipt),
                SaleReceiptOutcome.ReceiptNotFound => Results.NotFound(
                    new { error = "SALE_RECEIPT_NOT_FOUND" }),
                _ => SaleNotFound()
            };
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "receipt");
        }
    }

    private static async Task<IResult> CancelSaleAsync(
        string saleId,
        SaleCancelRequest request,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(saleId, out var parsedSaleId))
        {
            return InvalidIdentifier("saleId", "Sale id must be a positive integer.");
        }

        var reason = request.Reason?.Trim() ?? string.Empty;
        var validationErrors = new Dictionary<string, string[]>();
        if (reason.Length < MinimumCancelReasonLength)
        {
            validationErrors["reason"] =
                [$"Justificativa obrigatória com no mínimo {MinimumCancelReasonLength} caracteres."];
        }
        else if (reason.Length > MaximumCancelReasonLength)
        {
            validationErrors["reason"] =
                [$"Justificativa deve ter no máximo {MaximumCancelReasonLength} caracteres."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.CancelAsync(
                companyId,
                parsedSaleId,
                userId,
                reason,
                cancellationToken);
            return result.Outcome switch
            {
                SaleCancelOutcome.Success => Results.Ok(
                    new { id = parsedSaleId.ToString(CultureInfo.InvariantCulture) }),
                SaleCancelOutcome.NotFound => SaleNotFound(),
                SaleCancelOutcome.NotActive => Results.Conflict(
                    new { error = "SALE_NOT_ACTIVE" }),
                SaleCancelOutcome.CashRegisterClosed => Results.Conflict(
                    new { error = "SALE_CASH_REGISTER_CLOSED" }),
                SaleCancelOutcome.FiscalDocumentPresent => Results.Conflict(
                    new { error = "SALE_HAS_FISCAL_DOCUMENT" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "cancel");
        }
    }

    private static void ValidatePaging(
        int page,
        int pageSize,
        int maximumPageSize,
        Dictionary<string, string[]> errors)
    {
        if (page < 1 || page > MaximumPage)
        {
            errors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > maximumPageSize)
        {
            errors["pageSize"] =
                [$"Page size must be between 1 and {maximumPageSize}."];
        }
    }

    private static int? TryReadRangeFilter(
        string? value,
        string field,
        int minimum,
        int maximum,
        Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (int.TryParse(
                value.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsed)
            && parsed >= minimum
            && parsed <= maximum)
        {
            return parsed;
        }

        errors[field] = [$"{field} must be between {minimum} and {maximum}."];
        return null;
    }

    private static DateTime? TryReadDate(
        string? value,
        string field,
        Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTime.TryParseExact(
                value.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return parsed;
        }

        errors[field] = ["Date must use the yyyy-MM-dd format."];
        return null;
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

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("SaleDirectory").LogError(
            "Sale {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "SALE_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult SaleNotFound() =>
        Results.NotFound(new { error = "SALE_NOT_FOUND" });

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
            new { error = "SALE_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("SaleDirectory").LogError(
            "Sale {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number is 1062 or 1451)
        {
            return Results.Conflict(new { error = "SALE_WRITE_CONFLICT" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["value"] = ["Value is too long."]
            });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "SALE_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
