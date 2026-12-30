using System.Security.Claims;
using Agilium.PDV.API.Operator;
using Agilium.PDV.Application.Sale;
using MySqlConnector;

namespace Agilium.PDV.API.Sale;

public sealed record SaleItemRequest(long? ProductId, decimal? Quantity);

public sealed record SalePaymentRequest(
    long? CurrencyId,
    decimal? Amount,
    string? Nsu,
    int? Installments,
    long? VoucherId);

public sealed record CompleteSaleRequest(
    long? CustomerId,
    string? CustomerDocument,
    string? Observations,
    decimal? Increase,
    decimal? Discount,
    string? Mirror,
    string? MachineName,
    IReadOnlyList<SaleItemRequest>? Items,
    IReadOnlyList<SalePaymentRequest>? Payments);

public sealed record SaleCancelRequest(string? Reason);

public static class SaleEndpoint
{
    public const string ViewPolicy = "CanViewPdvSales";
    public const string CompleteSalePolicy = "CanCompletePdvSale";
    public const string CompleteSaleTag = "TAG:2143";
    public const string CancelSalePolicy = "CanCancelPdvSale";
    public const string CancelSaleTag = "TAG:2144";
    public const string IncreaseTag = "TAG:2148";
    public const string DiscountTag = "TAG:2149";

    public static readonly string[] ViewTags = [CompleteSaleTag, CancelSaleTag];

    public const int MaximumMirrorLength = 65535;
    public const int MaximumItems = 200;
    public const int MaximumPayments = 50;
    public const int MaximumMachineNameLength = 100;
    public const int MaximumInstallments = 99;

    public static IEndpointRouteBuilder MapSaleEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/pdv/venda/lookups", GetLookupsAsync)
            .WithName("GetPdvSaleLookups")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/pdv/venda/produtos", SearchProductsAsync)
            .WithName("SearchPdvSaleProducts")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/pdv/venda/clientes", SearchCustomersAsync)
            .WithName("SearchPdvSaleCustomers")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/pdv/venda/vale", FindVoucherAsync)
            .WithName("FindPdvSaleVoucher")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/pdv/venda/numero/{number:int}", GetSaleByNumberAsync)
            .WithName("GetPdvSaleByNumber")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapGet("/api/v1/pdv/venda/{saleId:long}", GetSaleAsync)
            .WithName("GetPdvSale")
            .RequireAuthorization(ViewPolicy);
        endpoints.MapPost("/api/v1/pdv/venda", CompleteSaleAsync)
            .WithName("CompletePdvSale")
            .RequireAuthorization(CompleteSalePolicy);
        endpoints.MapPost("/api/v1/pdv/venda/{saleId:long}/cancelar", CancelSaleAsync)
            .WithName("CancelPdvSale")
            .RequireAuthorization(CancelSalePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetLookupsAsync(
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out _))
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
            return MapMySqlException(exception, loggerFactory, "lookups");
        }
    }

    private static async Task<IResult> SearchProductsAsync(
        string? q,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        var query = q?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return Results.Ok(Array.Empty<SaleProductOption>());
        }

        if (query.Length > SaleRules.MaximumSearchQueryLength)
        {
            return ValidationError(
                "q",
                $"The query must not exceed {SaleRules.MaximumSearchQueryLength} characters.");
        }

        try
        {
            var products = await repository.SearchProductsAsync(
                companyId,
                userId,
                query,
                cancellationToken);
            return Results.Ok(products);
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "product search");
        }
    }

    private static async Task<IResult> SearchCustomersAsync(
        string? q,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out _, out _))
        {
            return ActorNotIdentified();
        }

        var query = q?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            return Results.Ok(Array.Empty<SaleCustomerOption>());
        }

        if (query.Length > SaleRules.MaximumSearchQueryLength)
        {
            return ValidationError(
                "q",
                $"The query must not exceed {SaleRules.MaximumSearchQueryLength} characters.");
        }

        try
        {
            var customers = await repository.SearchCustomersAsync(
                query,
                SaleRules.SearchResultLimit,
                cancellationToken);
            return Results.Ok(customers);
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "customer search");
        }
    }

    private static async Task<IResult> FindVoucherAsync(
        string? code,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out _))
        {
            return ActorNotIdentified();
        }

        var normalized = code?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return ValidationError("code", "Voucher code is required.");
        }

        if (normalized.Length > SaleRules.MaximumVoucherCodeLength)
        {
            return ValidationError(
                "code",
                $"Voucher code must not exceed {SaleRules.MaximumVoucherCodeLength} characters.");
        }

        try
        {
            var voucher = await repository.FindVoucherAsync(companyId, normalized, cancellationToken);
            return voucher is null
                ? Results.NotFound(new { error = "VOUCHER_NOT_FOUND" })
                : Results.Ok(voucher);
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "voucher lookup");
        }
    }

    private static async Task<IResult> GetSaleAsync(
        long saleId,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out _))
        {
            return ActorNotIdentified();
        }

        if (saleId <= 0)
        {
            return ValidationError("saleId", "Sale id must be greater than zero.");
        }

        try
        {
            var detail = await repository.GetAsync(companyId, saleId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "SALE_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetSaleByNumberAsync(
        int number,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        if (number <= 0)
        {
            return ValidationError("number", "Sale number must be greater than zero.");
        }

        try
        {
            var result = await repository.GetByNumberAsync(
                companyId,
                userId,
                number,
                cancellationToken);
            return result.Outcome switch
            {
                SaleNumberLookupOutcome.Found when result.Detail is not null =>
                    Results.Ok(result.Detail),
                SaleNumberLookupOutcome.CashNotOpen =>
                    Results.Conflict(new { error = "CASH_NOT_OPEN" }),
                _ => Results.NotFound(new { error = "SALE_NOT_FOUND", number })
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> CompleteSaleAsync(
        CompleteSaleRequest request,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        var validation = new Dictionary<string, string[]>();
        var items = request.Items ?? [];
        if (items.Count == 0)
        {
            validation["items"] = ["At least one item is required."];
        }
        else if (items.Count > MaximumItems)
        {
            validation["items"] = [$"The sale must not exceed {MaximumItems} items."];
        }

        var payments = request.Payments ?? [];
        if (payments.Count == 0)
        {
            validation["payments"] = ["At least one payment is required."];
        }
        else if (payments.Count > MaximumPayments)
        {
            validation["payments"] = [$"The sale must not exceed {MaximumPayments} payments."];
        }

        var itemCommands = new List<SaleItemCommand>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (item.ProductId is null or <= 0)
            {
                validation[$"items[{index}].productId"] = ["Product id must be greater than zero."];
                continue;
            }

            if (item.Quantity is null or <= 0)
            {
                validation[$"items[{index}].quantity"] = ["Quantity must be greater than zero."];
                continue;
            }

            var quantity = item.Quantity.Value;
            if (quantity > SaleRules.MaximumQuantity)
            {
                validation[$"items[{index}].quantity"] = ["Quantity is too large."];
                continue;
            }

            if (SaleRules.RoundQuantity(quantity) != quantity)
            {
                validation[$"items[{index}].quantity"] =
                    [$"Quantity must have at most {SaleRules.MaximumQuantityScale} decimal places."];
                continue;
            }

            itemCommands.Add(new SaleItemCommand(item.ProductId.Value, quantity));
        }

        var paymentCommands = new List<SalePaymentCommand>(payments.Count);
        for (var index = 0; index < payments.Count; index++)
        {
            var payment = payments[index];
            if (payment.CurrencyId is null or <= 0)
            {
                validation[$"payments[{index}].currencyId"] = ["Currency id must be greater than zero."];
                continue;
            }

            if (payment.Amount is <= 0)
            {
                validation[$"payments[{index}].amount"] = ["Amount must be greater than zero."];
                continue;
            }

            if (payment.Amount > SaleRules.MaximumAmount)
            {
                validation[$"payments[{index}].amount"] = ["Amount is too large."];
                continue;
            }

            if (payment.Installments is < 0 or > MaximumInstallments)
            {
                validation[$"payments[{index}].installments"] =
                    [$"Installments must be between 0 and {MaximumInstallments}."];
                continue;
            }

            var nsu = payment.Nsu?.Trim();
            if (nsu is { Length: > SaleRules.MaximumNsuLength })
            {
                validation[$"payments[{index}].nsu"] =
                    [$"Nsu must not exceed {SaleRules.MaximumNsuLength} characters."];
                continue;
            }

            if (payment.VoucherId is <= 0)
            {
                validation[$"payments[{index}].voucherId"] = ["Voucher id must be greater than zero."];
                continue;
            }

            paymentCommands.Add(new SalePaymentCommand(
                payment.CurrencyId.Value,
                payment.Amount,
                string.IsNullOrEmpty(nsu) ? null : nsu,
                payment.Installments,
                payment.VoucherId));
        }

        var increase = request.Increase ?? 0m;
        var discount = request.Discount ?? 0m;
        if (increase < 0)
        {
            validation["increase"] = ["Increase must not be negative."];
        }
        else if (increase > SaleRules.MaximumAmount)
        {
            validation["increase"] = ["Increase is too large."];
        }

        if (discount < 0)
        {
            validation["discount"] = ["Discount must not be negative."];
        }
        else if (discount > SaleRules.MaximumAmount)
        {
            validation["discount"] = ["Discount is too large."];
        }

        if (validation.Count == 0 && increase > 0 && discount > 0)
        {
            validation["discount"] = ["Increase and discount cannot be used on the same sale."];
        }

        var document = request.CustomerDocument?.Trim();
        if (document is { Length: > SaleRules.MaximumCustomerDocumentLength })
        {
            validation["customerDocument"] =
                [$"Customer document must not exceed {SaleRules.MaximumCustomerDocumentLength} characters."];
        }

        var observations = request.Observations?.Trim();
        if (observations is { Length: > SaleRules.MaximumObservationLength })
        {
            validation["observations"] =
                [$"Observations must not exceed {SaleRules.MaximumObservationLength} characters."];
        }

        if (request.Mirror is { Length: > MaximumMirrorLength })
        {
            validation["mirror"] = [$"Mirror must not exceed {MaximumMirrorLength} characters."];
        }

        var machineName = request.MachineName?.Trim();
        if (machineName is { Length: > MaximumMachineNameLength })
        {
            validation["machineName"] =
                [$"Machine name must not exceed {MaximumMachineNameLength} characters."];
        }

        if (request.CustomerId is <= 0)
        {
            validation["customerId"] = ["Customer id must be greater than zero."];
        }

        if (validation.Count > 0)
        {
            return Results.ValidationProblem(validation);
        }

        if (SaleRules.RoundMoney(increase) > 0 && !HasPermission(httpContext.User, IncreaseTag))
        {
            return Results.Json(
                new { error = "INCREASE_NOT_ALLOWED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (SaleRules.RoundMoney(discount) > 0 && !HasPermission(httpContext.User, DiscountTag))
        {
            return Results.Json(
                new { error = "DISCOUNT_NOT_ALLOWED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        var command = new CompleteSaleCommand(
            request.CustomerId,
            string.IsNullOrEmpty(document) ? null : document,
            string.IsNullOrEmpty(observations) ? null : observations,
            increase,
            discount,
            string.IsNullOrWhiteSpace(request.Mirror) ? null : request.Mirror,
            string.IsNullOrEmpty(machineName) ? null : machineName,
            itemCommands,
            paymentCommands);

        try
        {
            var result = await repository.CompleteAsync(
                companyId,
                userId,
                ReadUserName(httpContext.User),
                command,
                cancellationToken);
            return result.Outcome switch
            {
                SaleCompleteOutcome.Success => Results.Json(
                    new
                    {
                        saleId = result.SaleId,
                        number = result.Number,
                        total = result.Total,
                        change = result.Change
                    },
                    statusCode: StatusCodes.Status201Created),
                SaleCompleteOutcome.CashNotOpen => Results.Conflict(
                    new { error = "CASH_NOT_OPEN" }),
                SaleCompleteOutcome.MachineMismatch => Results.Conflict(new
                {
                    error = "CASH_OPENED_ON_ANOTHER_MACHINE",
                    openMachineName = result.OpenMachineName
                }),
                SaleCompleteOutcome.StockNotAssociated => Results.Conflict(
                    new { error = "PDV_WITHOUT_STOCK" }),
                SaleCompleteOutcome.FiscalEmissionRequired => Results.Conflict(
                    new { error = "FISCAL_EMISSION_REQUIRED" }),
                SaleCompleteOutcome.CustomerNotFound => Results.Conflict(
                    new { error = "CUSTOMER_NOT_FOUND" }),
                SaleCompleteOutcome.ProductNotFound => Results.Conflict(new
                {
                    error = "PRODUCT_NOT_FOUND",
                    productId = result.ProductId
                }),
                SaleCompleteOutcome.ProductInactive => Results.Conflict(new
                {
                    error = "PRODUCT_INACTIVE",
                    productId = result.ProductId,
                    productName = result.ProductName
                }),
                SaleCompleteOutcome.InvalidItemQuantity => ValidationError(
                    "items",
                    "Quantity must be greater than zero."),
                SaleCompleteOutcome.InsufficientStock => Results.Conflict(new
                {
                    error = "INSUFFICIENT_STOCK",
                    productId = result.ProductId,
                    productName = result.ProductName,
                    availableQuantity = result.AvailableQuantity
                }),
                SaleCompleteOutcome.DiscountExceedsSaleTotal => ValidationError(
                    "discount",
                    "Discount must be lower than the sale total."),
                SaleCompleteOutcome.CurrencyNotFound => Results.Conflict(
                    new { error = "CURRENCY_NOT_FOUND" }),
                SaleCompleteOutcome.CurrencyInactive => Results.Conflict(new
                {
                    error = "CURRENCY_INACTIVE",
                    currencyName = result.CurrencyName
                }),
                SaleCompleteOutcome.InvalidPayment => ValidationError(
                    "payments",
                    "Amount must be greater than zero."),
                SaleCompleteOutcome.VoucherNotFound => Results.Conflict(new
                {
                    error = "VOUCHER_NOT_FOUND",
                    currencyName = result.CurrencyName
                }),
                SaleCompleteOutcome.VoucherNotActive => Results.Conflict(new
                {
                    error = "VOUCHER_NOT_ACTIVE",
                    currencyName = result.CurrencyName
                }),
                SaleCompleteOutcome.InsufficientPayment => Results.Conflict(new
                {
                    error = "INSUFFICIENT_PAYMENT",
                    total = result.Total
                }),
                SaleCompleteOutcome.ChangeNotAllowed => Results.Conflict(new
                {
                    error = "CHANGE_NOT_ALLOWED",
                    total = result.Total,
                    change = result.Change
                }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "complete");
        }
    }

    private static async Task<IResult> CancelSaleAsync(
        long saleId,
        SaleCancelRequest request,
        HttpContext httpContext,
        ISaleRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!PdvActor.TryRead(httpContext.User, out var companyId, out var userId))
        {
            return ActorNotIdentified();
        }

        if (saleId <= 0)
        {
            return ValidationError("saleId", "Sale id must be greater than zero.");
        }

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length < SaleRules.MinimumCancellationReasonLength)
        {
            return ValidationError(
                "reason",
                $"Justification is required and must have at least {SaleRules.MinimumCancellationReasonLength} characters.");
        }

        if (reason.Length > SaleRules.MaximumReasonLength)
        {
            return ValidationError(
                "reason",
                $"Justification must not exceed {SaleRules.MaximumReasonLength} characters.");
        }

        try
        {
            var result = await repository.CancelAsync(
                companyId,
                userId,
                saleId,
                reason,
                cancellationToken);
            return result.Outcome switch
            {
                SaleCancelOutcome.Success => Results.Ok(new
                {
                    saleId = result.SaleId,
                    number = result.Number,
                    status = "cancelled"
                }),
                SaleCancelOutcome.NotFound => Results.NotFound(
                    new { error = "SALE_NOT_FOUND" }),
                SaleCancelOutcome.NotCancellable => Results.Conflict(
                    new { error = "SALE_NOT_CANCELLABLE" }),
                SaleCancelOutcome.HasFiscalDocument => Results.Conflict(new
                {
                    error = "SALE_HAS_FISCAL_DOCUMENT",
                    fiscalDocumentType = result.FiscalDocumentType
                }),
                _ => WriteUnavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlException(exception, loggerFactory, "cancel");
        }
    }

    private static bool HasPermission(ClaimsPrincipal principal, string tag) =>
        principal.HasClaim("permission", tag);

    private static string? ReadUserName(ClaimsPrincipal principal)
    {
        var claim = principal.FindFirst("unique_name") ?? principal.FindFirst(ClaimTypes.Name);
        return string.IsNullOrWhiteSpace(claim?.Value) ? null : claim.Value.Trim();
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult WriteUnavailable() =>
        Results.Json(
            new { error = "PDV_SALE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult ValidationError(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = [message]
        });

    private static IResult MapMySqlException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("PdvSale").LogError(
            "PDV sale {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PDV_SALE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "PDV_SALE_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "PDV_SALE_IN_USE" });
        }

        return WriteUnavailable();
    }
}
