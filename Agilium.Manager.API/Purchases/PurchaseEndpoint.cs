using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Purchases;
using MySqlConnector;

namespace Agilium.Manager.API.Purchases;

public sealed record PurchaseItemRequest(
    string? ProductId,
    string? Description,
    string? Unit,
    double? Quantity,
    double? Relation,
    double? UnitPrice,
    string? StockId,
    int? Cfop,
    string? Ean,
    string? Ncm,
    string? Cest,
    double? NewSalePrice);

public sealed record PurchaseWriteRequest(
    string? SupplierId,
    string? ShiftId,
    int? DocumentType,
    string? PurchasedAt,
    string? InvoiceDate,
    string? InvoiceNumber,
    string? InvoiceSerie,
    string? InvoiceKey,
    int? Cfop,
    double? IcmsWithheld,
    double? Icms,
    double? Ipi,
    double? Freight,
    double? Insurance,
    double? Others,
    double? Discount,
    double? Exemption,
    string? Observation,
    PurchaseItemRequest[]? Items);

public sealed record NFeImportPreviewRequest(string? Xml);

public sealed record NFeImportRequest(
    string? Xml,
    bool CreateSupplier,
    bool AcceptForeignCompany);

public sealed record PurchaseManifestRequest(int? Status);

public static class PurchaseEndpoint
{
    public const string CreatePurchasePolicy = "CanCreatePurchases";
    public const string CreatePurchaseTag = "TAG:2067";
    public const string UpdatePurchasePolicy = "CanUpdatePurchases";
    public const string UpdatePurchaseTag = "TAG:2070";
    public const string CancelPurchasePolicy = "CanCancelPurchases";
    public const string CancelPurchaseTag = "TAG:2068";
    public const string RealizePurchasePolicy = "CanRealizePurchases";
    public const string RealizePurchaseTag = "TAG:2072";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumItems = 500;
    public const int MaximumDescriptionLength = 100;
    public const int MaximumUnitLength = 5;
    public const int MaximumInvoiceNumberLength = 30;
    public const int MaximumInvoiceSerieLength = 30;
    public const int MaximumInvoiceKeyLength = 50;
    public const int MaximumObservationLength = 500;
    public const int MaximumEanLength = 50;
    public const int MaximumNcmLength = 20;
    public const int MaximumCestLength = 20;
    public const int DefaultCfop = 1102;
    public const int MinimumDocumentType = 1;
    public const int MaximumDocumentType = 7;

    public static IEndpointRouteBuilder MapPurchaseEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/purchases", GetPurchasesAsync)
            .WithName("GetPurchases")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/purchases/lookups", GetPurchaseLookupsAsync)
            .WithName("GetPurchaseLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/purchases/lookups/products", SearchPurchaseProductsAsync)
            .WithName("SearchPurchaseProducts")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/purchases/{purchaseId}", GetPurchaseByIdAsync)
            .WithName("GetPurchaseById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/purchases/{purchaseId}/items", GetPurchaseItemsAsync)
            .WithName("GetPurchaseItems")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/purchases/{purchaseId}/fiscal", GetPurchaseFiscalAsync)
            .WithName("GetPurchaseFiscal")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/purchases", CreatePurchaseAsync)
            .WithName("CreatePurchase")
            .RequireAuthorization(CreatePurchasePolicy);
        endpoints.MapPut("/api/v1/purchases/{purchaseId}", UpdatePurchaseAsync)
            .WithName("UpdatePurchase")
            .RequireAuthorization(UpdatePurchasePolicy);
        endpoints.MapPost("/api/v1/purchases/{purchaseId}/cancel", CancelPurchaseAsync)
            .WithName("CancelPurchase")
            .RequireAuthorization(CancelPurchasePolicy);
        endpoints.MapPost("/api/v1/purchases/{purchaseId}/realize", RealizePurchaseAsync)
            .WithName("RealizePurchase")
            .RequireAuthorization(RealizePurchasePolicy);
        endpoints.MapPost("/api/v1/purchases/{purchaseId}/auto-products", RegisterPendingProductsAsync)
            .WithName("RegisterPurchasePendingProducts")
            .RequireAuthorization(UpdatePurchasePolicy);
        endpoints.MapPost("/api/v1/purchases/import-nfe/preview", PreviewNFeImportAsync)
            .WithName("PreviewPurchaseNFeImport")
            .RequireAuthorization(CreatePurchasePolicy);
        endpoints.MapPost("/api/v1/purchases/import-nfe", ImportNFeAsync)
            .WithName("ImportPurchaseNFe")
            .RequireAuthorization(CreatePurchasePolicy);
        endpoints.MapPost("/api/v1/purchases/{purchaseId}/manifest", ManifestPurchaseAsync)
            .WithName("ManifestPurchase")
            .RequireAuthorization(UpdatePurchasePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetPurchasesAsync(
        HttpContext httpContext,
        IPurchaseRepository repository,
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
                && parsedStatus is >= 1 and <= 3)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be 1, 2 or 3."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new PurchaseQuery(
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

    private static async Task<IResult> GetPurchaseLookupsAsync(
        HttpContext httpContext,
        IPurchaseRepository repository,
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

    private static async Task<IResult> SearchPurchaseProductsAsync(
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["search"] = [$"Search must not exceed {MaximumSearchLength} characters."]
            });
        }

        try
        {
            var products = await repository.SearchProductsAsync(
                companyId,
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                cancellationToken);
            return Results.Ok(products);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "product lookup");
        }
    }

    private static async Task<IResult> GetPurchaseByIdAsync(
        string purchaseId,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedPurchaseId, cancellationToken);
            return detail is null ? PurchaseNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetPurchaseItemsAsync(
        string purchaseId,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        try
        {
            var items = await repository.GetItemsAsync(companyId, parsedPurchaseId, cancellationToken);
            return items is null ? PurchaseNotFound() : Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "item list");
        }
    }

    private static async Task<IResult> GetPurchaseFiscalAsync(
        string purchaseId,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        try
        {
            var fiscal = await repository.GetFiscalAsync(
                companyId,
                parsedPurchaseId,
                cancellationToken);
            return fiscal is null ? PurchaseNotFound() : Results.Ok(fiscal);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "fiscal");
        }
    }

    private static async Task<IResult> CreatePurchaseAsync(
        PurchaseWriteRequest request,
        HttpContext httpContext,
        IPurchaseRepository repository,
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

    private static async Task<IResult> UpdatePurchaseAsync(
        string purchaseId,
        PurchaseWriteRequest request,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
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
                parsedPurchaseId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> CancelPurchaseAsync(
        string purchaseId,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        try
        {
            var result = await repository.CancelAsync(
                companyId,
                ReadUserName(httpContext.User),
                parsedPurchaseId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "cancel");
        }
    }

    private static async Task<IResult> RealizePurchaseAsync(
        string purchaseId,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        try
        {
            var result = await repository.RealizeAsync(
                companyId,
                ReadUserName(httpContext.User),
                parsedPurchaseId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "realize");
        }
    }

    private static async Task<IResult> RegisterPendingProductsAsync(
        string purchaseId,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        try
        {
            var result = await repository.RegisterPendingProductsAsync(
                companyId,
                parsedPurchaseId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "pending products");
        }
    }

    private static async Task<IResult> PreviewNFeImportAsync(
        NFeImportPreviewRequest request,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var parsed = NFeXmlParser.Parse(request.Xml);
        if (!parsed.Succeeded)
        {
            return InvalidXml(parsed.Error!);
        }

        try
        {
            var preview = await repository.PreviewNFeAsync(
                companyId,
                parsed.Document!,
                cancellationToken);
            return Results.Ok(preview);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "nfe preview");
        }
    }

    private static async Task<IResult> ImportNFeAsync(
        NFeImportRequest request,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var parsed = NFeXmlParser.Parse(request.Xml);
        if (!parsed.Succeeded)
        {
            return InvalidXml(parsed.Error!);
        }

        try
        {
            var result = await repository.ImportNFeAsync(
                companyId,
                ReadUserName(httpContext.User),
                parsed.Document!,
                request.Xml!,
                new NFeImportOptions(request.CreateSupplier, request.AcceptForeignCompany),
                cancellationToken);
            return MapWriteResult(result, created: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "nfe import");
        }
    }

    private static async Task<IResult> ManifestPurchaseAsync(
        string purchaseId,
        PurchaseManifestRequest request,
        HttpContext httpContext,
        IPurchaseRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(purchaseId, out var parsedPurchaseId))
        {
            return InvalidIdentifier("purchaseId", "Purchase id must be a positive integer.");
        }

        if (request.Status is not (1 or 2))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["status"] = ["Status must be 1 (accepted) or 2 (rejected)."]
            });
        }

        try
        {
            var result = await repository.ManifestAsync(
                companyId,
                parsedPurchaseId,
                request.Status.Value,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "manifest");
        }
    }

    internal static PurchaseWriteInput? TryBuildInput(
        PurchaseWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        long supplierId = 0;
        if (!TryParseLong(request.SupplierId, out supplierId))
        {
            validation["supplierId"] = ["Supplier id must be a positive integer."];
        }

        long? shiftId = null;
        if (!string.IsNullOrWhiteSpace(request.ShiftId))
        {
            if (TryParseLong(request.ShiftId, out var parsedShiftId))
            {
                shiftId = parsedShiftId;
            }
            else
            {
                validation["shiftId"] = ["Shift id must be a positive integer."];
            }
        }

        var documentType = request.DocumentType ?? 1;
        if (documentType < MinimumDocumentType || documentType > MaximumDocumentType)
        {
            validation["documentType"] =
                [$"Document type must be between {MinimumDocumentType} and {MaximumDocumentType}."];
        }

        var purchasedAt = DateTime.Today;
        if (!string.IsNullOrWhiteSpace(request.PurchasedAt))
        {
            if (!TryParseDate(request.PurchasedAt, out purchasedAt))
            {
                validation["purchasedAt"] = ["Purchase date must use the yyyy-MM-dd format."];
            }
        }

        DateTime? invoiceDate = null;
        if (!string.IsNullOrWhiteSpace(request.InvoiceDate))
        {
            if (TryParseDate(request.InvoiceDate, out var parsedInvoiceDate))
            {
                invoiceDate = parsedInvoiceDate;
            }
            else
            {
                validation["invoiceDate"] = ["Invoice date must use the yyyy-MM-dd format."];
            }
        }

        var invoiceNumber = NormalizeText(request.InvoiceNumber);
        if (invoiceNumber is { Length: > MaximumInvoiceNumberLength })
        {
            validation["invoiceNumber"] =
                [$"Invoice number must not exceed {MaximumInvoiceNumberLength} characters."];
        }

        var invoiceSerie = NormalizeText(request.InvoiceSerie);
        if (invoiceSerie is { Length: > MaximumInvoiceSerieLength })
        {
            validation["invoiceSerie"] =
                [$"Invoice serie must not exceed {MaximumInvoiceSerieLength} characters."];
        }

        var invoiceKey = NormalizeText(request.InvoiceKey);
        if (invoiceKey is { Length: > MaximumInvoiceKeyLength })
        {
            validation["invoiceKey"] =
                [$"Invoice key must not exceed {MaximumInvoiceKeyLength} characters."];
        }

        var cfop = request.Cfop ?? DefaultCfop;
        if (cfop < 1 || cfop > 9999)
        {
            validation["cfop"] = ["CFOP must be between 1 and 9999."];
        }

        var icmsWithheld = ReadAmount(request.IcmsWithheld, "icmsWithheld", validation);
        var icms = ReadAmount(request.Icms, "icms", validation);
        var ipi = ReadAmount(request.Ipi, "ipi", validation);
        var freight = ReadAmount(request.Freight, "freight", validation);
        var insurance = ReadAmount(request.Insurance, "insurance", validation);
        var others = ReadAmount(request.Others, "others", validation);
        var discount = ReadAmount(request.Discount, "discount", validation);
        var exemption = ReadAmount(request.Exemption, "exemption", validation);

        var observation = NormalizeText(request.Observation);
        if (observation is { Length: > MaximumObservationLength })
        {
            validation["observation"] =
                [$"Observation must not exceed {MaximumObservationLength} characters."];
        }

        var items = new List<PurchaseItemInput>();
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
                long? productId = null;
                if (!string.IsNullOrWhiteSpace(item.ProductId))
                {
                    if (TryParseLong(item.ProductId, out var parsedProductId))
                    {
                        productId = parsedProductId;
                    }
                    else
                    {
                        validation["items"] =
                            ["Each item product id must be a positive integer."];
                        break;
                    }
                }

                var description = NormalizeText(item.Description);
                if (description is null)
                {
                    validation["items"] = ["Each item requires a description."];
                    break;
                }

                if (description.Length > MaximumDescriptionLength)
                {
                    validation["items"] =
                        [$"Each item description must not exceed {MaximumDescriptionLength} characters."];
                    break;
                }

                var unit = NormalizeText(item.Unit);
                if (unit is null || unit.Length > MaximumUnitLength)
                {
                    validation["items"] =
                        [$"Each item unit is required and must not exceed {MaximumUnitLength} characters."];
                    break;
                }

                var quantity = item.Quantity ?? 0;
                if (!IsValidAmount(quantity) || quantity <= 0)
                {
                    validation["items"] = ["Each item quantity must be greater than zero."];
                    break;
                }

                double? relation = null;
                if (item.Relation is not null)
                {
                    if (!IsValidAmount(item.Relation.Value))
                    {
                        validation["items"] = ["Each item relation must be zero or greater."];
                        break;
                    }

                    relation = item.Relation.Value;
                }

                var unitPrice = item.UnitPrice ?? 0;
                if (!IsValidAmount(unitPrice) || unitPrice <= 0)
                {
                    validation["items"] = ["Each item unit price must be greater than zero."];
                    break;
                }

                long? stockId = null;
                if (!string.IsNullOrWhiteSpace(item.StockId))
                {
                    if (TryParseLong(item.StockId, out var parsedStockId))
                    {
                        stockId = parsedStockId;
                    }
                    else
                    {
                        validation["items"] = ["Each item stock id must be a positive integer."];
                        break;
                    }
                }

                var itemCfop = item.Cfop ?? cfop;
                if (itemCfop < 1 || itemCfop > 9999)
                {
                    validation["items"] = ["Each item CFOP must be between 1 and 9999."];
                    break;
                }

                var ean = NormalizeText(item.Ean);
                if (ean is { Length: > MaximumEanLength })
                {
                    validation["items"] =
                        [$"Each item barcode must not exceed {MaximumEanLength} characters."];
                    break;
                }

                var ncm = NormalizeText(item.Ncm);
                if (ncm is { Length: > MaximumNcmLength })
                {
                    validation["items"] =
                        [$"Each item NCM must not exceed {MaximumNcmLength} characters."];
                    break;
                }

                var cest = NormalizeText(item.Cest);
                if (cest is { Length: > MaximumCestLength })
                {
                    validation["items"] =
                        [$"Each item CEST must not exceed {MaximumCestLength} characters."];
                    break;
                }

                var newSalePrice = item.NewSalePrice ?? 0;
                if (!IsValidAmount(newSalePrice) || newSalePrice < 0)
                {
                    validation["items"] = ["Each item new sale price must be zero or greater."];
                    break;
                }

                items.Add(new PurchaseItemInput(
                    productId,
                    description,
                    unit,
                    quantity,
                    relation,
                    unitPrice,
                    stockId,
                    itemCfop,
                    ean,
                    ncm,
                    cest,
                    newSalePrice));
            }
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new PurchaseWriteInput(
            supplierId,
            shiftId,
            documentType,
            purchasedAt.Date,
            invoiceDate?.Date,
            invoiceNumber,
            invoiceSerie,
            invoiceKey,
            cfop,
            icmsWithheld,
            icms,
            ipi,
            freight,
            insurance,
            others,
            discount,
            exemption,
            observation,
            items);
    }

    private static IResult MapWriteResult(PurchaseWriteResult result, bool created) =>
        result.Outcome switch
        {
            PurchaseWriteOutcome.Success => created
                ? Results.Json(
                    new { id = result.PurchaseId },
                    statusCode: StatusCodes.Status201Created)
                : Results.Ok(new { id = result.PurchaseId, linkedItems = result.LinkedItems }),
            PurchaseWriteOutcome.NotFound => PurchaseNotFound(),
            PurchaseWriteOutcome.NotOpen => Results.Conflict(new { error = "PURCHASE_NOT_OPEN" }),
            PurchaseWriteOutcome.Imported => Results.Conflict(new { error = "PURCHASE_IMPORTED" }),
            PurchaseWriteOutcome.NotCancellable => Results.Conflict(
                new { error = "PURCHASE_NOT_CANCELLABLE" }),
            PurchaseWriteOutcome.InvalidSupplier => FieldValidation(
                "supplierId",
                "Supplier was not found."),
            PurchaseWriteOutcome.InvalidShift => FieldValidation(
                "shiftId",
                "Shift was not found for this company."),
            PurchaseWriteOutcome.InvalidProduct => FieldValidation(
                "items",
                "Items must reference products that are active and eligible for stock entry."),
            PurchaseWriteOutcome.InvalidStock => FieldValidation(
                "items",
                "Items must reference an active stock of this company."),
            PurchaseWriteOutcome.InvalidItem => FieldValidation(
                "items",
                "Items must contain description, unit, quantity and unit price."),
            PurchaseWriteOutcome.DuplicateKey => FieldValidation(
                "invoiceKey",
                "Invoice key is already used by another purchase."),
            PurchaseWriteOutcome.WithoutItems => Results.Conflict(
                new { error = "PURCHASE_WITHOUT_ITEMS" }),
            PurchaseWriteOutcome.ItemWithoutProduct => Results.Conflict(
                new { error = "PURCHASE_ITEM_WITHOUT_PRODUCT" }),
            PurchaseWriteOutcome.ProductNotActive => Results.Conflict(
                new { error = "PURCHASE_PRODUCT_NOT_ACTIVE" }),
            PurchaseWriteOutcome.AccountingLinked => Results.Conflict(
                new { error = "PURCHASE_HAS_ACCOUNTING_ENTRY" }),
            PurchaseWriteOutcome.Conflict => Results.Conflict(
                new { error = "PURCHASE_WRITE_CONFLICT" }),
            PurchaseWriteOutcome.InvoiceKeyInUse => Results.Conflict(
                new { error = "PURCHASE_INVOICE_KEY_IN_USE" }),
            PurchaseWriteOutcome.SupplierNotFound => Results.Conflict(
                new { error = "PURCHASE_SUPPLIER_NOT_FOUND" }),
            PurchaseWriteOutcome.ForeignCompanyNotAccepted => Results.Conflict(
                new { error = "PURCHASE_FOREIGN_COMPANY_NOT_ACCEPTED" }),
            PurchaseWriteOutcome.NotManifestable => Results.Conflict(
                new { error = "PURCHASE_NOT_MANIFESTABLE" }),
            PurchaseWriteOutcome.WithoutFiscal => Results.Conflict(
                new { error = "PURCHASE_WITHOUT_FISCAL" }),
            PurchaseWriteOutcome.InvalidManifest => FieldValidation(
                "status",
                "Status must be 1 (accepted) or 2 (rejected)."),
            _ => Unavailable()
        };

    private static IResult InvalidXml(string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["xml"] = [message]
        });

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

    private static bool TryParseDate(string? value, out DateTime parsed) =>
        DateTime.TryParseExact(
            value?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);

    private static bool TryParsePositiveId(string? value, out long id) =>
        TryParseLong(value, out id);

    private static string? NormalizeText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static double ReadAmount(
        double? value,
        string field,
        Dictionary<string, string[]> validation)
    {
        var amount = value ?? 0;
        if (!IsValidAmount(amount) || amount < 0)
        {
            validation[field] = ["Amount must be zero or greater."];
            return 0;
        }

        return amount;
    }

    private static bool IsValidAmount(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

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
        loggerFactory.CreateLogger("PurchaseDirectory").LogError(
            "Purchase {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "PURCHASE_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult PurchaseNotFound() =>
        Results.NotFound(new { error = "PURCHASE_NOT_FOUND" });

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
            new { error = "PURCHASE_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("PurchaseDirectory").LogError(
            "Purchase {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PURCHASE_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "PURCHASE_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "PURCHASE_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
