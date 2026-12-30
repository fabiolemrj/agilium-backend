using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Inventory;
using MySqlConnector;

namespace Agilium.Manager.API.Inventory;

public sealed record InventoryWriteRequest(
    string? Description,
    int? Type,
    double? Capacity,
    int? Status);

public static class InventoryEndpoint
{
    public const string CreateStockPolicy = "CanCreateInventory";
    public const string CreateStockTag = "TAG:2051";
    public const string UpdateStockPolicy = "CanUpdateInventory";
    public const string UpdateStockTag = "TAG:2054";
    public const string DeleteStockPolicy = "CanDeleteInventory";
    public const string DeleteStockTag = "TAG:2052";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int DefaultRecordPageSize = 50;
    public const int MaximumRecordPageSize = 100;
    public const int MaximumSearchLength = 100;
    public const int MaximumDescriptionLength = 50;
    public const double MaximumCapacity = 9_999_999.999;

    public static IEndpointRouteBuilder MapInventoryEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/inventory", GetInventoriesAsync)
            .WithName("GetInventories")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory/{stockId}", GetInventoryByIdAsync)
            .WithName("GetInventoryById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory/{stockId}/products", GetInventoryProductsAsync)
            .WithName("GetInventoryProducts")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory/{stockId}/movements", GetInventoryMovementsAsync)
            .WithName("GetInventoryMovements")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory/{stockId}/composition", GetInventoryCompositionAsync)
            .WithName("GetInventoryComposition")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/inventory", CreateInventoryAsync)
            .WithName("CreateInventory")
            .RequireAuthorization(CreateStockPolicy);
        endpoints.MapPut("/api/v1/inventory/{stockId}", UpdateInventoryAsync)
            .WithName("UpdateInventory")
            .RequireAuthorization(UpdateStockPolicy);
        endpoints.MapDelete("/api/v1/inventory/{stockId}", DeleteInventoryAsync)
            .WithName("DeleteInventory")
            .RequireAuthorization(DeleteStockPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetInventoriesAsync(
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        string? type,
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
            if (TryParseSmallInt(status, out var parsedStatus) && parsedStatus is 0 or 1)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be 0 or 1."];
            }
        }

        int? typeFilter = null;
        if (!string.IsNullOrWhiteSpace(type))
        {
            if (TryParseSmallInt(type, out var parsedType) && parsedType is 1 or 2)
            {
                typeFilter = parsedType;
            }
            else
            {
                validationErrors["type"] = ["Type must be 1 or 2."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new InventoryQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                typeFilter,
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

    private static async Task<IResult> GetInventoryByIdAsync(
        string stockId,
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(stockId, out var parsedStockId))
        {
            return InvalidStockId();
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedStockId, cancellationToken);
            return detail is null ? StockNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetInventoryProductsAsync(
        string stockId,
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        int page = 1,
        int pageSize = DefaultRecordPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(stockId, out var parsedStockId))
        {
            return InvalidStockId();
        }

        var query = TryBuildRecordQuery(search, page, pageSize, out var errors);
        if (query is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var products = await repository.GetProductsAsync(
                companyId,
                parsedStockId,
                query,
                cancellationToken);
            return products is null ? StockNotFound() : Results.Ok(products);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "product list");
        }
    }

    private static async Task<IResult> GetInventoryMovementsAsync(
        string stockId,
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        int page = 1,
        int pageSize = DefaultRecordPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(stockId, out var parsedStockId))
        {
            return InvalidStockId();
        }

        var query = TryBuildRecordQuery(null, page, pageSize, out var errors);
        if (query is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var movements = await repository.GetMovementsAsync(
                companyId,
                parsedStockId,
                query,
                cancellationToken);
            return movements is null ? StockNotFound() : Results.Ok(movements);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "movement list");
        }
    }

    private static async Task<IResult> GetInventoryCompositionAsync(
        string stockId,
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        int page = 1,
        int pageSize = DefaultRecordPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(stockId, out var parsedStockId))
        {
            return InvalidStockId();
        }

        var query = TryBuildRecordQuery(null, page, pageSize, out var errors);
        if (query is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var composition = await repository.GetCompositionAsync(
                companyId,
                parsedStockId,
                query,
                cancellationToken);
            return composition is null ? StockNotFound() : Results.Ok(composition);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "composition list");
        }
    }

    internal static InventoryRecordQuery? TryBuildRecordQuery(
        string? search,
        int page,
        int pageSize,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        if (page < 1 || page > MaximumPage)
        {
            validation["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumRecordPageSize)
        {
            validation["pageSize"] =
                [$"Page size must be between 1 and {MaximumRecordPageSize}."];
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validation["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new InventoryRecordQuery(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            page,
            pageSize);
    }

    private static async Task<IResult> CreateInventoryAsync(
        InventoryWriteRequest request,
        HttpContext httpContext,
        IInventoryRepository repository,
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

    private static async Task<IResult> UpdateInventoryAsync(
        string stockId,
        InventoryWriteRequest request,
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(stockId, out var parsedStockId))
        {
            return InvalidStockId();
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
                parsedStockId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> DeleteInventoryAsync(
        string stockId,
        HttpContext httpContext,
        IInventoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(stockId, out var parsedStockId))
        {
            return InvalidStockId();
        }

        try
        {
            var result = await repository.DeleteAsync(companyId, parsedStockId, cancellationToken);
            return MapWriteResult(result, created: false, deletes: true);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete");
        }
    }

    internal static InventoryWriteInput? TryBuildInput(
        InventoryWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            validation["description"] = ["Description is required."];
        }
        else if (description.Length > MaximumDescriptionLength)
        {
            validation["description"] =
                [$"Description must not exceed {MaximumDescriptionLength} characters."];
        }

        if (request.Type is not (null or 1 or 2))
        {
            validation["type"] = ["Type must be 1 or 2."];
        }

        if (request.Capacity is { } capacity
            && (double.IsNaN(capacity)
                || double.IsInfinity(capacity)
                || capacity < 0
                || capacity > MaximumCapacity))
        {
            validation["capacity"] =
                [$"Capacity must be between 0 and {MaximumCapacity.ToString(CultureInfo.InvariantCulture)}."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new InventoryWriteInput(description, request.Type, request.Capacity, request.Status);
    }

    private static IResult MapWriteResult(
        InventoryWriteResult result,
        bool created,
        bool deletes = false) =>
        result.Outcome switch
        {
            InventoryWriteOutcome.Success => deletes
                ? Results.NoContent()
                : created
                    ? Results.Json(
                        new { id = result.StockId },
                        statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.StockId }),
            InventoryWriteOutcome.NotFound => StockNotFound(),
            InventoryWriteOutcome.InUse => Results.Conflict(
                new { error = "INVENTORY_IN_USE" }),
            _ => Unavailable()
        };

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0;
    }

    private static bool TryParseSmallInt(string? value, out int parsed) =>
        int.TryParse(
            value?.Trim(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out parsed);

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
        loggerFactory.CreateLogger("InventoryDirectory").LogError(
            "Inventory {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "INVENTORY_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult StockNotFound() =>
        Results.NotFound(new { error = "INVENTORY_NOT_FOUND" });

    private static IResult ActorNotIdentified() =>
        Results.Json(
            new { error = "ACTOR_NOT_IDENTIFIED" },
            statusCode: StatusCodes.Status403Forbidden);

    private static IResult InvalidStockId() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["stockId"] = ["Stock id must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "INVENTORY_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("InventoryDirectory").LogError(
            "Inventory {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "INVENTORY_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "INVENTORY_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "INVENTORY_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
