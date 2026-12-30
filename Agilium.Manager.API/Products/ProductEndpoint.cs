using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.Application.Products;
using Agilium.Manager.API.Users;
using MySqlConnector;

namespace Agilium.Manager.API.Products;

public sealed record ProductWriteRequest(
    string? Name,
    string? Classification,
    int? Type,
    string? PurchaseUnit,
    string? SaleUnit,
    double? Relation,
    double? Price,
    double? MinQuantity,
    string? Ncm,
    string? Cest,
    string? Sefaz,
    string? Anp,
    string? ServiceCode,
    string? Volume,
    int? Status,
    int? StockReturns,
    int? Scale,
    string? GroupId,
    string? SubGroupId,
    string? DepartmentId,
    string? BrandId,
    double? IbptFederal,
    double? IbptState,
    double? IbptMunicipal,
    double? IbptImported,
    string? IcmsCst,
    double? IcmsRate,
    double? IcmsReduction,
    double? IcmsStRate,
    double? IcmsStMva,
    double? IcmsStReduction,
    string? IpiCst,
    double? IpiRate,
    string? PisCst,
    double? PisRate,
    string? CofinsCst,
    double? CofinsRate,
    double? AverageCost,
    int? NuCfop,
    int? StorageOrigin);

public sealed record ProductBarcodeRequest(string? Code);

public sealed record ProductPhotoRequest(string? Description, string? ContentBase64);

public sealed record ProductClientPriceRequest(
    string? ClientId,
    int? DifferenceType,
    int? ValueType,
    double? Value);

public static class ProductEndpoint
{
    public const string CreateProductPolicy = "CanCreateProducts";
    public const string CreateProductTag = "TAG:2057";
    public const string UpdateProductPolicy = "CanUpdateProducts";
    public const string UpdateProductTag = "TAG:2059";
    public const string DeleteProductPolicy = "CanDeleteProducts";
    public const string DeleteProductTag = "TAG:2058";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumNameLength = 50;
    public const int MaximumUnitLength = 5;
    public const int MaximumCodeLength = 20;
    public const int MaximumVolumeLength = 20;
    public const int MaximumTaxCodeLength = 5;
    public const int MaximumBarcodeLength = 50;
    public const int MaximumPhotoDescriptionLength = 255;
    public const int MaximumPhotoBytes = 5 * 1024 * 1024;

    public static IEndpointRouteBuilder MapProductEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/products", GetProductsAsync)
            .WithName("GetProducts")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/lookups", GetProductLookupsAsync)
            .WithName("GetProductLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/{productId}", GetProductByIdAsync)
            .WithName("GetProductById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products", CreateProductAsync)
            .WithName("CreateProduct")
            .RequireAuthorization(CreateProductPolicy);
        endpoints.MapPut("/api/v1/products/{productId}", UpdateProductAsync)
            .WithName("UpdateProduct")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapDelete("/api/v1/products/{productId}", DeleteProductAsync)
            .WithName("DeleteProduct")
            .RequireAuthorization(DeleteProductPolicy);
        endpoints.MapGet("/api/v1/products/{productId}/barcodes", GetProductBarcodesAsync)
            .WithName("GetProductBarcodes")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/{productId}/barcodes", AddProductBarcodeAsync)
            .WithName("AddProductBarcode")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapDelete(
                "/api/v1/products/{productId}/barcodes/{barcodeId}",
                DeleteProductBarcodeAsync)
            .WithName("DeleteProductBarcode")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapGet("/api/v1/products/{productId}/photos", GetProductPhotosAsync)
            .WithName("GetProductPhotos")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet(
                "/api/v1/products/{productId}/photos/{photoId}/content",
                GetProductPhotoContentAsync)
            .WithName("GetProductPhotoContent")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/{productId}/photos", AddProductPhotoAsync)
            .WithName("AddProductPhoto")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapPut("/api/v1/products/{productId}/photos/{photoId}", UpdateProductPhotoAsync)
            .WithName("UpdateProductPhoto")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapDelete("/api/v1/products/{productId}/photos/{photoId}", DeleteProductPhotoAsync)
            .WithName("DeleteProductPhoto")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapGet("/api/v1/products/{productId}/stock-movements", GetProductStockMovementsAsync)
            .WithName("GetProductStockMovements")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/{productId}/price-history", GetProductPriceHistoryAsync)
            .WithName("GetProductPriceHistory")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/{productId}/client-prices", GetProductClientPricesAsync)
            .WithName("GetProductClientPrices")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet(
                "/api/v1/products/{productId}/client-lookups",
                GetProductClientPriceLookupsAsync)
            .WithName("GetProductClientPriceLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/{productId}/client-prices", AddProductClientPriceAsync)
            .WithName("AddProductClientPrice")
            .RequireAuthorization(UpdateProductPolicy);
        endpoints.MapDelete(
                "/api/v1/products/{productId}/client-prices/{clientPriceId}",
                DeleteProductClientPriceAsync)
            .WithName("DeleteProductClientPrice")
            .RequireAuthorization(UpdateProductPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetProductsAsync(
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? groupId,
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

        long? groupFilter = null;
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            if (TryParsePositiveId(groupId, out var parsedGroup))
            {
                groupFilter = parsedGroup;
            }
            else
            {
                validationErrors["groupId"] = ["Group id must be a positive integer."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new ProductQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                groupFilter,
                page,
                pageSize);
            var result = await repository.GetPageAsync(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ProductDirectory").LogError(
                "Product directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PRODUCT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetProductLookupsAsync(
        HttpContext httpContext,
        IProductRepository repository,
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
            loggerFactory.CreateLogger("ProductDirectory").LogError(
                "Product unit lookup failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PRODUCT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetProductByIdAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var detail = await repository.GetByIdAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ProductDirectory").LogError(
                "Product detail query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PRODUCT_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> CreateProductAsync(
        ProductWriteRequest request,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, isCreate: true, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateAsync(
                companyId,
                ReadUserName(httpContext.User),
                input,
                cancellationToken);
            return MapWriteResult(result, created: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create");
        }
    }

    private static async Task<IResult> UpdateProductAsync(
        string productId,
        ProductWriteRequest request,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        var input = TryBuildInput(request, isCreate: false, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(
                companyId,
                ReadUserName(httpContext.User),
                parsedProductId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteProductAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var result = await repository.DeleteAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return result.Outcome switch
            {
                ProductWriteOutcome.Success => Results.NoContent(),
                ProductWriteOutcome.NotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductWriteOutcome.InUse => Results.Conflict(
                    new { error = "PRODUCT_IN_USE" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    private static async Task<IResult> GetProductBarcodesAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var barcodes = await repository.GetBarcodesAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return barcodes is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(barcodes);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "barcode list");
        }
    }

    private static async Task<IResult> AddProductBarcodeAsync(
        string productId,
        ProductBarcodeRequest request,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        var code = request.Code?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["code"] = ["Code is required."]
            });
        }

        if (code.Length > MaximumBarcodeLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["code"] = [$"Barcode must not exceed {MaximumBarcodeLength} characters."]
            });
        }

        try
        {
            var result = await repository.AddBarcodeAsync(
                companyId,
                parsedProductId,
                code,
                cancellationToken);
            return result.Outcome switch
            {
                ProductAssetOutcome.Success => Results.Json(
                    new { id = result.Id },
                    statusCode: StatusCodes.Status201Created),
                ProductAssetOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductAssetOutcome.Conflict => Results.Conflict(
                    new { error = "BARCODE_IN_USE" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "barcode create");
        }
    }

    private static async Task<IResult> DeleteProductBarcodeAsync(
        string productId,
        string barcodeId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        if (!TryParsePositiveId(barcodeId, out var parsedBarcodeId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["barcodeId"] = ["Barcode id must be a positive integer."]
            });
        }

        try
        {
            var outcome = await repository.DeleteBarcodeAsync(
                companyId,
                parsedProductId,
                parsedBarcodeId,
                cancellationToken);
            return outcome switch
            {
                ProductAssetOutcome.Success => Results.NoContent(),
                ProductAssetOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductAssetOutcome.AssetNotFound => Results.NotFound(
                    new { error = "BARCODE_NOT_FOUND" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "barcode delete");
        }
    }

    private static async Task<IResult> GetProductPhotosAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var photos = await repository.GetPhotosAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return photos is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(photos);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "photo list");
        }
    }

    private static async Task<IResult> GetProductPhotoContentAsync(
        string productId,
        string photoId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        if (!TryParsePositiveId(photoId, out var parsedPhotoId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["photoId"] = ["Photo id must be a positive integer."]
            });
        }

        try
        {
            var content = await repository.GetPhotoContentAsync(
                companyId,
                parsedProductId,
                parsedPhotoId,
                cancellationToken);
            if (content.Outcome == ProductAssetOutcome.Success && content.Content is not null)
            {
                httpContext.Response.Headers.CacheControl = "no-store";
                return Results.File(content.Content, "image/jpeg");
            }

            return content.Outcome == ProductAssetOutcome.ProductNotFound
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.NotFound(new { error = "PHOTO_NOT_FOUND" });
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "photo content");
        }
    }

    private static async Task<IResult> AddProductPhotoAsync(
        string productId,
        ProductPhotoRequest request,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        var validation = new Dictionary<string, string[]>();
        var description = NormalizePhotoDescription(request.Description, validation);
        TryDecodeJpeg(request.ContentBase64, "contentBase64", validation, out var content);
        if (validation.Count > 0 || content is null)
        {
            return Results.ValidationProblem(validation);
        }

        try
        {
            var result = await repository.AddPhotoAsync(
                companyId,
                parsedProductId,
                description,
                content,
                cancellationToken);
            return result.Outcome switch
            {
                ProductAssetOutcome.Success => Results.Json(
                    new { id = result.Id },
                    statusCode: StatusCodes.Status201Created),
                ProductAssetOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "photo create");
        }
    }

    private static async Task<IResult> UpdateProductPhotoAsync(
        string productId,
        string photoId,
        ProductPhotoRequest request,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        if (!TryParsePositiveId(photoId, out var parsedPhotoId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["photoId"] = ["Photo id must be a positive integer."]
            });
        }

        var validation = new Dictionary<string, string[]>();
        var updateDescription = request.Description is not null;
        var description = updateDescription
            ? NormalizePhotoDescription(request.Description, validation)
            : null;
        byte[]? content = null;
        var contentProvided = request.ContentBase64 is not null;
        if (contentProvided)
        {
            TryDecodeJpeg(request.ContentBase64, "contentBase64", validation, out content);
        }

        if (validation.Count == 0 && !updateDescription && !contentProvided)
        {
            validation["description"] = ["Inform the description or the image."];
        }

        if (validation.Count > 0)
        {
            return Results.ValidationProblem(validation);
        }

        try
        {
            var outcome = await repository.UpdatePhotoAsync(
                companyId,
                parsedProductId,
                parsedPhotoId,
                new ProductPhotoUpdate(description, updateDescription, content),
                cancellationToken);
            return outcome switch
            {
                ProductAssetOutcome.Success => Results.Ok(
                    new { id = parsedPhotoId.ToString(CultureInfo.InvariantCulture) }),
                ProductAssetOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductAssetOutcome.AssetNotFound => Results.NotFound(
                    new { error = "PHOTO_NOT_FOUND" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "photo update");
        }
    }

    private static async Task<IResult> DeleteProductPhotoAsync(
        string productId,
        string photoId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        if (!TryParsePositiveId(photoId, out var parsedPhotoId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["photoId"] = ["Photo id must be a positive integer."]
            });
        }

        try
        {
            var outcome = await repository.DeletePhotoAsync(
                companyId,
                parsedProductId,
                parsedPhotoId,
                cancellationToken);
            return outcome switch
            {
                ProductAssetOutcome.Success => Results.NoContent(),
                ProductAssetOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductAssetOutcome.AssetNotFound => Results.NotFound(
                    new { error = "PHOTO_NOT_FOUND" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "photo delete");
        }
    }

    private static async Task<IResult> GetProductStockMovementsAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var movements = await repository.GetStockMovementsAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return movements is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(movements);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "stock movement list");
        }
    }

    private static async Task<IResult> GetProductPriceHistoryAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var entries = await repository.GetPriceHistoryAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return entries is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(entries);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "price history list");
        }
    }

    private static async Task<IResult> GetProductClientPricesAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var prices = await repository.GetClientPricesAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return prices is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(prices);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "client price list");
        }
    }

    private static async Task<IResult> GetProductClientPriceLookupsAsync(
        string productId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        try
        {
            var clients = await repository.GetClientPriceLookupsAsync(
                companyId,
                parsedProductId,
                cancellationToken);
            return clients is null
                ? Results.NotFound(new { error = "PRODUCT_NOT_FOUND" })
                : Results.Ok(clients);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "client price lookups");
        }
    }

    private static async Task<IResult> AddProductClientPriceAsync(
        string productId,
        ProductClientPriceRequest request,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        var validation = new Dictionary<string, string[]>();
        var clientId = ParseOptionalId(request.ClientId, "clientId", validation);
        if (clientId is null && !validation.ContainsKey("clientId"))
        {
            validation["clientId"] = ["Client is required."];
        }

        if (request.DifferenceType is not (1 or 2))
        {
            validation["differenceType"] = ["Difference type must be 1 (discount) or 2 (increase)."];
        }

        if (request.ValueType is not (1 or 2))
        {
            validation["valueType"] = ["Value type must be 1 (percentage) or 2 (value)."];
        }

        if (request.Value is not double value
            || double.IsNaN(value)
            || double.IsInfinity(value)
            || value < 0)
        {
            validation["value"] = ["Value must be zero or greater."];
        }

        if (validation.Count > 0)
        {
            return Results.ValidationProblem(validation);
        }

        try
        {
            var result = await repository.AddClientPriceAsync(
                companyId,
                parsedProductId,
                ReadUserName(httpContext.User),
                new ProductClientPriceInput(
                    clientId!.Value,
                    request.DifferenceType!.Value,
                    request.ValueType!.Value,
                    request.Value!.Value),
                cancellationToken);
            return result.Outcome switch
            {
                ProductClientPriceOutcome.Success => Results.Json(
                    new { id = result.Id },
                    statusCode: StatusCodes.Status201Created),
                ProductClientPriceOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductClientPriceOutcome.InvalidClient => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["clientId"] = ["Client was not found or is inactive."]
                    }),
                ProductClientPriceOutcome.DiscountTooHigh => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["value"] =
                        [
                            "Discount must be lower than 100% (percentage) or lower than the " +
                            "product price (value)."
                        ]
                    }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "client price create");
        }
    }

    private static async Task<IResult> DeleteProductClientPriceAsync(
        string productId,
        string clientPriceId,
        HttpContext httpContext,
        IProductRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(productId, out var parsedProductId))
        {
            return InvalidProductId();
        }

        if (!TryParsePositiveId(clientPriceId, out var parsedClientPriceId))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["clientPriceId"] = ["Client price id must be a positive integer."]
            });
        }

        try
        {
            var outcome = await repository.DeleteClientPriceAsync(
                companyId,
                parsedProductId,
                parsedClientPriceId,
                cancellationToken);
            return outcome switch
            {
                ProductClientPriceOutcome.Success => Results.NoContent(),
                ProductClientPriceOutcome.ProductNotFound => Results.NotFound(
                    new { error = "PRODUCT_NOT_FOUND" }),
                ProductClientPriceOutcome.AssetNotFound => Results.NotFound(
                    new { error = "CLIENT_PRICE_NOT_FOUND" }),
                _ => Unavailable()
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "client price delete");
        }
    }

    internal static ProductWriteInput? TryBuildInput(
        ProductWriteRequest request,
        bool isCreate,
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

        var classification = string.IsNullOrWhiteSpace(request.Classification)
            ? (isCreate ? "1" : string.Empty)
            : request.Classification.Trim();
        if (classification is not ("1" or "2" or "3" or "4"))
        {
            validation["classification"] = ["Classification must be 1, 2, 3 or 4."];
        }

        var type = request.Type ?? (isCreate ? 2 : null);
        if (type is not (1 or 2 or 3))
        {
            validation["type"] = ["Type must be 1, 2 or 3."];
        }

        var purchaseUnit = NormalizeOptional(request.PurchaseUnit, MaximumUnitLength);
        if (purchaseUnit is null && !string.IsNullOrWhiteSpace(request.PurchaseUnit))
        {
            validation["purchaseUnit"] = [$"Purchase unit must not exceed {MaximumUnitLength} characters."];
        }

        var saleUnit = NormalizeOptional(request.SaleUnit, MaximumUnitLength);
        if (saleUnit is null && !string.IsNullOrWhiteSpace(request.SaleUnit))
        {
            validation["saleUnit"] = [$"Sale unit must not exceed {MaximumUnitLength} characters."];
        }

        ValidateNonNegative(request.Relation, "relation", validation);
        ValidateNonNegative(request.Price, "price", validation);
        ValidateNonNegative(request.MinQuantity, "minQuantity", validation);

        var ncm = NormalizeDigits(request.Ncm, MaximumCodeLength, "ncm", validation);
        var cest = NormalizeDigits(request.Cest, MaximumCodeLength, "cest", validation);
        var sefaz = NormalizeOptional(request.Sefaz, MaximumCodeLength);
        if (sefaz is null && !string.IsNullOrWhiteSpace(request.Sefaz))
        {
            validation["sefaz"] = [$"Sefaz code must not exceed {MaximumCodeLength} characters."];
        }

        var anp = NormalizeOptional(request.Anp, MaximumCodeLength);
        if (anp is null && !string.IsNullOrWhiteSpace(request.Anp))
        {
            validation["anp"] = [$"Anp code must not exceed {MaximumCodeLength} characters."];
        }

        var serviceCode = NormalizeOptional(request.ServiceCode, MaximumCodeLength);
        if (serviceCode is null && !string.IsNullOrWhiteSpace(request.ServiceCode))
        {
            validation["serviceCode"] = [$"Service code must not exceed {MaximumCodeLength} characters."];
        }

        var volume = NormalizeOptional(request.Volume, MaximumVolumeLength);
        if (volume is null && !string.IsNullOrWhiteSpace(request.Volume))
        {
            validation["volume"] = [$"Volume must not exceed {MaximumVolumeLength} characters."];
        }

        if (request.Status is not (null or 0 or 1 or 2))
        {
            validation["status"] = ["Status must be 0, 1 or 2."];
        }

        if (request.StockReturns is not (null or 0 or 1))
        {
            validation["stockReturns"] = ["Stock returns must be 0 or 1."];
        }

        if (request.Scale is not (null or 0 or 1))
        {
            validation["scale"] = ["Scale must be 0 or 1."];
        }

        var groupId = ParseOptionalId(request.GroupId, "groupId", validation);
        var subGroupId = ParseOptionalId(request.SubGroupId, "subGroupId", validation);
        var departmentId = ParseOptionalId(request.DepartmentId, "departmentId", validation);
        var brandId = ParseOptionalId(request.BrandId, "brandId", validation);

        ValidatePercentage(request.IbptFederal, "ibptFederal", validation);
        ValidatePercentage(request.IbptState, "ibptState", validation);
        ValidatePercentage(request.IbptMunicipal, "ibptMunicipal", validation);
        ValidatePercentage(request.IbptImported, "ibptImported", validation);

        var icmsCst = NormalizeTaxCode(request.IcmsCst, "icmsCst", validation);
        var ipiCst = NormalizeTaxCode(request.IpiCst, "ipiCst", validation);
        var pisCst = NormalizeTaxCode(request.PisCst, "pisCst", validation);
        var cofinsCst = NormalizeTaxCode(request.CofinsCst, "cofinsCst", validation);
        ValidatePercentage(request.IcmsRate, "icmsRate", validation);
        ValidatePercentage(request.IcmsReduction, "icmsReduction", validation);
        ValidatePercentage(request.IcmsStRate, "icmsStRate", validation);
        ValidatePercentage(request.IcmsStMva, "icmsStMva", validation);
        ValidatePercentage(request.IcmsStReduction, "icmsStReduction", validation);
        ValidatePercentage(request.IpiRate, "ipiRate", validation);
        ValidatePercentage(request.PisRate, "pisRate", validation);
        ValidatePercentage(request.CofinsRate, "cofinsRate", validation);
        ValidateNonNegative(request.AverageCost, "averageCost", validation);

        if (request.NuCfop is int cfop && (cfop <= 0 || cfop > 9999))
        {
            validation["nuCfop"] = ["Cfop must be between 1 and 9999."];
        }

        if (request.StorageOrigin is not (null or 0 or 1 or 2))
        {
            validation["storageOrigin"] = ["Storage origin must be 0, 1 or 2."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new ProductWriteInput(
            name,
            classification,
            type!.Value,
            purchaseUnit,
            saleUnit,
            request.Relation ?? 0d,
            request.Price ?? 0d,
            request.MinQuantity ?? 0d,
            ncm,
            cest,
            sefaz,
            anp,
            serviceCode,
            volume,
            request.Status,
            request.StockReturns,
            request.Scale,
            groupId,
            subGroupId,
            departmentId,
            brandId,
            request.IbptFederal ?? 0d,
            request.IbptState ?? 0d,
            request.IbptMunicipal ?? 0d,
            request.IbptImported ?? 0d,
            icmsCst,
            request.IcmsRate ?? 0d,
            request.IcmsReduction ?? 0d,
            request.IcmsStRate ?? 0d,
            request.IcmsStMva ?? 0d,
            request.IcmsStReduction ?? 0d,
            ipiCst,
            request.IpiRate ?? 0d,
            pisCst,
            request.PisRate ?? 0d,
            cofinsCst,
            request.CofinsRate ?? 0d,
            request.AverageCost ?? 0d,
            request.NuCfop,
            request.StorageOrigin);
    }

    private static IResult MapWriteResult(ProductWriteResult result, bool created) =>
        result.Outcome switch
        {
            ProductWriteOutcome.Success => created
                ? Results.Json(new { id = result.ProductId }, statusCode: StatusCodes.Status201Created)
                : Results.Ok(new { id = result.ProductId }),
            ProductWriteOutcome.NotFound => Results.NotFound(
                new { error = "PRODUCT_NOT_FOUND" }),
            ProductWriteOutcome.InvalidReference => Results.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    [result.InvalidField ?? "reference"] = ["Reference was not found."]
                }),
            ProductWriteOutcome.InUse => Results.Conflict(new { error = "PRODUCT_IN_USE" }),
            _ => Unavailable()
        };

    private static void ValidateNonNegative(
        double? value,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (value is null)
        {
            return;
        }

        if (double.IsNaN(value.Value) || double.IsInfinity(value.Value) || value < 0)
        {
            validation[field] = ["Value must be zero or greater."];
        }
    }

    private static void ValidatePercentage(
        double? value,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (value is null)
        {
            return;
        }

        if (double.IsNaN(value.Value)
            || double.IsInfinity(value.Value)
            || value < 0
            || value > 100)
        {
            validation[field] = ["Percentage must be between 0 and 100."];
        }
    }

    private static string? NormalizeTaxCode(
        string? value,
        string field,
        Dictionary<string, string[]> validation)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaximumTaxCodeLength)
        {
            validation[field] = [$"Tax code must not exceed {MaximumTaxCodeLength} characters."];
            return null;
        }

        return trimmed;
    }

    private static string? NormalizeOptional(string? value, int maximumLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length > maximumLength ? null : trimmed;
    }

    private static string? NormalizeDigits(
        string? value,
        int maximumLength,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
        {
            return null;
        }

        if (digits.Length > maximumLength)
        {
            validation[field] = [$"Code must not exceed {maximumLength} characters."];
            return null;
        }

        return digits;
    }

    private static long? ParseOptionalId(
        string? value,
        string field,
        Dictionary<string, string[]> validation)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (TryParsePositiveId(value, out var parsed))
        {
            return parsed;
        }

        validation[field] = [$"{field} must be a positive integer."];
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

    private static string? NormalizePhotoDescription(
        string? value,
        Dictionary<string, string[]> validation)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaximumPhotoDescriptionLength)
        {
            validation["description"] =
                [$"Description must not exceed {MaximumPhotoDescriptionLength} characters."];
            return null;
        }

        return trimmed;
    }

    private static void TryDecodeJpeg(
        string? contentBase64,
        string field,
        Dictionary<string, string[]> validation,
        out byte[]? content)
    {
        content = null;
        var raw = contentBase64?.Trim() ?? string.Empty;
        if (raw.Length == 0)
        {
            validation[field] = ["Image content is required."];
            return;
        }

        const string dataUrlPrefix = "data:image/jpeg;base64,";
        if (raw.StartsWith(dataUrlPrefix, StringComparison.OrdinalIgnoreCase))
        {
            raw = raw[dataUrlPrefix.Length..];
        }

        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(raw);
        }
        catch (FormatException)
        {
            validation[field] = ["Image content must be valid base64."];
            return;
        }

        if (decoded.Length == 0)
        {
            validation[field] = ["Image content is required."];
            return;
        }

        if (decoded.Length > MaximumPhotoBytes)
        {
            validation[field] =
                [$"Image must not exceed {MaximumPhotoBytes / (1024 * 1024)} MB."];
            return;
        }

        if (!IsJpeg(decoded))
        {
            validation[field] = ["Image must be a JPEG file."];
            return;
        }

        content = decoded;
    }

    internal static bool IsJpeg(byte[] content) =>
        content.Length >= 3
        && content[0] == 0xFF
        && content[1] == 0xD8
        && content[2] == 0xFF;

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ProductDirectory").LogError(
            "Product {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "PRODUCT_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidProductId() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["productId"] = ["Product id must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "PRODUCT_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ProductDirectory").LogError(
            "Product {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PRODUCT_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "PRODUCT_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "PRODUCT_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
