using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.InventoryCounts;
using MySqlConnector;

namespace Agilium.Manager.API.InventoryCounts;

public sealed record InventoryCountWriteRequest(
    string? Description,
    string? StockId,
    string? Date,
    int? AnalysisType,
    string? Observation);

public sealed record InventoryCountItemsRequest(string[]? ProductIds);

public sealed record InventoryCountItemRequest(double? Quantity);

public static class InventoryCountEndpoint
{
    public const string CreatePolicy = "CanCreateInventoryCounts";
    public const string CreateTag = "TAG:2108";
    public const string UpdatePolicy = "CanUpdateInventoryCounts";
    public const string UpdateTag = "TAG:2111";
    public const string CancelPolicy = "CanCancelInventoryCounts";
    public const string CancelTag = "TAG:2109";
    public const string StartPolicy = "CanStartInventoryCounts";
    public const string StartTag = "TAG:2113";
    public const string FinishPolicy = "CanFinishInventoryCounts";
    public const string FinishTag = "TAG:2114";
    public const string AddItemsPolicy = "CanAddInventoryCountItems";
    public const string AddItemsTag = "TAG:2117";
    public const string RemoveItemsPolicy = "CanRemoveInventoryCountItems";
    public const string RemoveItemsTag = "TAG:2118";
    public const string AddStockItemsPolicy = "CanAddStockInventoryCountItems";
    public const string AddStockItemsTag = "TAG:2119";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int DefaultItemPageSize = 50;
    public const int MaximumItemPageSize = 100;
    public const int MaximumSearchLength = 100;
    public const int MaximumDescriptionLength = 50;
    public const int MaximumObservationLength = 500;
    public const int MaximumProductSelection = 500;
    public const double MaximumAnalyzedQuantity = 9_999_999.999;

    public static IEndpointRouteBuilder MapInventoryCountEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/inventory-counts", GetInventoryCountsAsync)
            .WithName("GetInventoryCounts")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory-counts/lookups", GetLookupsAsync)
            .WithName("GetInventoryCountLookups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory-counts/{countId}", GetInventoryCountAsync)
            .WithName("GetInventoryCount")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/inventory-counts/{countId}/items", GetItemsAsync)
            .WithName("GetInventoryCountItems")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet(
                "/api/v1/inventory-counts/{countId}/product-options",
                GetProductOptionsAsync)
            .WithName("GetInventoryCountProductOptions")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/inventory-counts", CreateAsync)
            .WithName("CreateInventoryCount")
            .RequireAuthorization(CreatePolicy);
        endpoints.MapPut("/api/v1/inventory-counts/{countId}", UpdateAsync)
            .WithName("UpdateInventoryCount")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapPost("/api/v1/inventory-counts/{countId}/cancel", CancelAsync)
            .WithName("CancelInventoryCount")
            .RequireAuthorization(CancelPolicy);
        endpoints.MapPost("/api/v1/inventory-counts/{countId}/start", StartAsync)
            .WithName("StartInventoryCount")
            .RequireAuthorization(StartPolicy);
        endpoints.MapPost("/api/v1/inventory-counts/{countId}/refresh-stock", RefreshStockAsync)
            .WithName("RefreshInventoryCountStock")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapPost("/api/v1/inventory-counts/{countId}/finish", FinishAsync)
            .WithName("FinishInventoryCount")
            .RequireAuthorization(FinishPolicy);
        endpoints.MapPost("/api/v1/inventory-counts/{countId}/items", AddItemsAsync)
            .WithName("AddInventoryCountItems")
            .RequireAuthorization(AddItemsPolicy);
        endpoints.MapPost("/api/v1/inventory-counts/{countId}/items/from-stock", AddStockItemsAsync)
            .WithName("AddInventoryCountStockItems")
            .RequireAuthorization(AddStockItemsPolicy);
        endpoints.MapPut("/api/v1/inventory-counts/{countId}/items/{itemId}", UpdateItemAsync)
            .WithName("UpdateInventoryCountItem")
            .RequireAuthorization(UpdatePolicy);
        endpoints.MapDelete("/api/v1/inventory-counts/{countId}/items/{itemId}", RemoveItemAsync)
            .WithName("RemoveInventoryCountItem")
            .RequireAuthorization(RemoveItemsPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetInventoryCountsAsync(
        HttpContext httpContext,
        IInventoryCountRepository repository,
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
                && parsedStatus is >= 0 and <= 3)
            {
                statusFilter = parsedStatus;
            }
            else
            {
                validationErrors["status"] = ["Status must be between 0 and 3."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var query = new InventoryCountQuery(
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

    private static async Task<IResult> GetLookupsAsync(
        HttpContext httpContext,
        IInventoryCountRepository repository,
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

    private static async Task<IResult> GetInventoryCountAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        try
        {
            var detail = await repository.GetByIdAsync(companyId, parsedCountId, cancellationToken);
            return detail is null ? CountNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetItemsAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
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

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        var validationErrors = new Dictionary<string, string[]>();
        if (page < 1 || page > MaximumPage)
        {
            validationErrors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumItemPageSize)
        {
            validationErrors["pageSize"] =
                [$"Page size must be between 1 and {MaximumItemPageSize}."];
        }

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
            var query = new InventoryCountItemQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                page,
                pageSize);
            var items = await repository.GetItemsAsync(
                companyId,
                parsedCountId,
                query,
                cancellationToken);
            return items is null ? CountNotFound() : Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "item list");
        }
    }

    private static async Task<IResult> GetProductOptionsAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? groupId,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        var validationErrors = new Dictionary<string, string[]>();
        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        long? parsedGroupId = null;
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            if (TryParsePositiveId(groupId, out var group))
            {
                parsedGroupId = group;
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
            var options = await repository.SearchProductsAsync(
                companyId,
                parsedCountId,
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                parsedGroupId,
                cancellationToken);
            return options is null ? CountNotFound() : Results.Ok(options);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "product options");
        }
    }

    private static async Task<IResult> CreateAsync(
        InventoryCountWriteRequest request,
        HttpContext httpContext,
        IInventoryCountRepository repository,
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

    private static async Task<IResult> UpdateAsync(
        string countId,
        InventoryCountWriteRequest request,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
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
                parsedCountId,
                input,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static async Task<IResult> CancelAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        try
        {
            var result = await repository.CancelAsync(companyId, parsedCountId, cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "cancel");
        }
    }

    private static async Task<IResult> StartAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        try
        {
            var result = await repository.StartAsync(
                companyId,
                parsedCountId,
                userId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "start");
        }
    }

    private static async Task<IResult> RefreshStockAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        try
        {
            var result = await repository.RefreshStockQuantitiesAsync(
                companyId,
                parsedCountId,
                userId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "refresh-stock");
        }
    }

    private static async Task<IResult> FinishAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        try
        {
            var result = await repository.FinishAsync(
                companyId,
                parsedCountId,
                userId,
                ReadUserName(httpContext.User),
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "finish");
        }
    }

    private static async Task<IResult> AddItemsAsync(
        string countId,
        InventoryCountItemsRequest request,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        var validationErrors = new Dictionary<string, string[]>();
        var productIds = new List<long>();
        var rawIds = request.ProductIds ?? [];
        if (rawIds.Length == 0)
        {
            validationErrors["productIds"] = ["Informe ao menos um produto."];
        }
        else if (rawIds.Length > MaximumProductSelection)
        {
            validationErrors["productIds"] =
                [$"Selecione no máximo {MaximumProductSelection} produtos."];
        }

        foreach (var rawId in rawIds)
        {
            if (TryParsePositiveId(rawId, out var productId))
            {
                productIds.Add(productId);
            }
            else
            {
                validationErrors["productIds"] = ["Product ids must be positive integers."];
                break;
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.AddItemsAsync(
                companyId,
                parsedCountId,
                userId,
                productIds,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "add items");
        }
    }

    private static async Task<IResult> AddStockItemsAsync(
        string countId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        try
        {
            var result = await repository.AddStockItemsAsync(
                companyId,
                parsedCountId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "add stock items");
        }
    }

    private static async Task<IResult> UpdateItemAsync(
        string countId,
        string itemId,
        InventoryCountItemRequest request,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out var userId, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        if (!TryParsePositiveId(itemId, out var parsedItemId))
        {
            return InvalidIdentifier("itemId", "Inventory count item id must be a positive integer.");
        }

        var validationErrors = new Dictionary<string, string[]>();
        var quantity = request.Quantity;
        if (quantity is null)
        {
            validationErrors["quantity"] = ["Informe a quantidade apurada."];
        }
        else if (double.IsNaN(quantity.Value)
            || double.IsInfinity(quantity.Value)
            || quantity.Value < 0
            || quantity.Value > MaximumAnalyzedQuantity)
        {
            validationErrors["quantity"] =
                [$"Quantity must be between 0 and {MaximumAnalyzedQuantity.ToString(CultureInfo.InvariantCulture)}."];
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.UpdateItemAsync(
                companyId,
                parsedCountId,
                parsedItemId,
                userId,
                quantity!.Value,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update item");
        }
    }

    private static async Task<IResult> RemoveItemAsync(
        string countId,
        string itemId,
        HttpContext httpContext,
        IInventoryCountRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(countId, out var parsedCountId))
        {
            return InvalidIdentifier("countId", "Inventory count id must be a positive integer.");
        }

        if (!TryParsePositiveId(itemId, out var parsedItemId))
        {
            return InvalidIdentifier("itemId", "Inventory count item id must be a positive integer.");
        }

        try
        {
            var result = await repository.RemoveItemAsync(
                companyId,
                parsedCountId,
                parsedItemId,
                cancellationToken);
            return MapWriteResult(result, created: false);
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "remove item");
        }
    }

    internal static InventoryCountWriteInput? TryBuildInput(
        InventoryCountWriteRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            validation["description"] = ["Informe a descrição do inventário."];
        }
        else if (description.Length > MaximumDescriptionLength)
        {
            validation["description"] =
                [$"Description must not exceed {MaximumDescriptionLength} characters."];
        }

        long stockId = 0;
        if (!TryParsePositiveId(request.StockId, out stockId))
        {
            validation["stockId"] = ["Informe o estoque do inventário."];
        }

        DateTime? date = null;
        if (!string.IsNullOrWhiteSpace(request.Date))
        {
            if (TryParseDate(request.Date, out var parsedDate))
            {
                date = parsedDate;
            }
            else
            {
                validation["date"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        if (request.AnalysisType is not (null or 1 or 2))
        {
            validation["analysisType"] = ["Analysis type must be 1 or 2."];
        }

        var observation = request.Observation?.Trim();
        if (observation?.Length > MaximumObservationLength)
        {
            validation["observation"] =
                [$"Observation must not exceed {MaximumObservationLength} characters."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new InventoryCountWriteInput(
            description,
            stockId,
            date,
            request.AnalysisType,
            string.IsNullOrEmpty(observation) ? null : observation);
    }

    private static IResult MapWriteResult(InventoryCountWriteResult result, bool created) =>
        result.Outcome switch
        {
            InventoryCountWriteOutcome.Success => created
                ? Results.Json(
                    new { id = result.Id },
                    statusCode: StatusCodes.Status201Created)
                : Results.Ok(new { id = result.Id, count = result.Count }),
            InventoryCountWriteOutcome.NotFound => CountNotFound(),
            InventoryCountWriteOutcome.ItemNotFound => Results.NotFound(
                new { error = "INVENTORY_COUNT_ITEM_NOT_FOUND" }),
            InventoryCountWriteOutcome.NotEditable => Results.Conflict(
                new { error = "INVENTORY_COUNT_NOT_EDITABLE" }),
            InventoryCountWriteOutcome.NotOpen => Results.Conflict(
                new { error = "INVENTORY_COUNT_NOT_OPEN" }),
            InventoryCountWriteOutcome.NotInProgress => Results.Conflict(
                new { error = "INVENTORY_COUNT_NOT_IN_PROGRESS" }),
            InventoryCountWriteOutcome.PendingItems => Results.Conflict(
                new { error = "INVENTORY_COUNT_PENDING_ITEMS" }),
            InventoryCountWriteOutcome.StockNotFound => Results.Json(
                new { error = "INVENTORY_COUNT_STOCK_NOT_FOUND" },
                statusCode: StatusCodes.Status400BadRequest),
            InventoryCountWriteOutcome.ProductNotFound => Results.Json(
                new { error = "INVENTORY_COUNT_PRODUCT_NOT_FOUND" },
                statusCode: StatusCodes.Status400BadRequest),
            InventoryCountWriteOutcome.ItemAlreadyExists => Results.Conflict(
                new { error = "INVENTORY_COUNT_ITEM_ALREADY_EXISTS" }),
            InventoryCountWriteOutcome.BlockedProduct => Results.Conflict(
                new { error = "INVENTORY_COUNT_BLOCKED_PRODUCT" }),
            _ => Unavailable()
        };

    private static bool TryParseDate(string? value, out DateTime parsed) =>
        DateTime.TryParseExact(
            value?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);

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

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("InventoryCountDirectory").LogError(
            "Inventory count {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "INVENTORY_COUNT_DIRECTORY_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult CountNotFound() =>
        Results.NotFound(new { error = "INVENTORY_COUNT_NOT_FOUND" });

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
            new { error = "INVENTORY_COUNT_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("InventoryCountDirectory").LogError(
            "Inventory count {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "INVENTORY_COUNT_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "INVENTORY_COUNT_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "INVENTORY_COUNT_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
