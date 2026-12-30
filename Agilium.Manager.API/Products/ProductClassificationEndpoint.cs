using System.Globalization;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Products;
using MySqlConnector;

namespace Agilium.Manager.API.Products;

public sealed record ProductClassificationWriteRequest(
    string? Name,
    int? Status);

public static class ProductClassificationEndpoint
{
    public const string CreateGroupPolicy = "CanCreateProductGroups";
    public const string CreateGroupTag = "TAG:2012";
    public const string UpdateGroupPolicy = "CanUpdateProductGroups";
    public const string UpdateGroupTag = "TAG:2015";
    public const string DeleteGroupPolicy = "CanDeleteProductGroups";
    public const string DeleteGroupTag = "TAG:2013";

    public const string CreateDepartmentPolicy = "CanCreateProductDepartments";
    public const string CreateDepartmentTag = "TAG:2176";
    public const string UpdateDepartmentPolicy = "CanUpdateProductDepartments";
    public const string UpdateDepartmentTag = "TAG:2179";
    public const string DeleteDepartmentPolicy = "CanDeleteProductDepartments";
    public const string DeleteDepartmentTag = "TAG:2177";

    public const string CreateBrandPolicy = "CanCreateProductBrands";
    public const string CreateBrandTag = "TAG:2182";
    public const string UpdateBrandPolicy = "CanUpdateProductBrands";
    public const string UpdateBrandTag = "TAG:2185";
    public const string DeleteBrandPolicy = "CanDeleteProductBrands";
    public const string DeleteBrandTag = "TAG:2183";

    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumGroupNameLength = 50;
    public const int MaximumSubGroupNameLength = 50;
    public const int MaximumDepartmentNameLength = 50;
    public const int MaximumBrandNameLength = 30;

    public static IEndpointRouteBuilder MapProductClassificationEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/products/groups", GetGroupsAsync)
            .WithName("GetProductGroups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/groups/{groupId}", GetGroupByIdAsync)
            .WithName("GetProductGroupById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/groups", CreateGroupAsync)
            .WithName("CreateProductGroup")
            .RequireAuthorization(CreateGroupPolicy);
        endpoints.MapPut("/api/v1/products/groups/{groupId}", UpdateGroupAsync)
            .WithName("UpdateProductGroup")
            .RequireAuthorization(UpdateGroupPolicy);
        endpoints.MapDelete("/api/v1/products/groups/{groupId}", DeleteGroupAsync)
            .WithName("DeleteProductGroup")
            .RequireAuthorization(DeleteGroupPolicy);
        endpoints.MapGet("/api/v1/products/groups/{groupId}/subgroups", GetSubGroupsAsync)
            .WithName("GetProductSubGroups")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/groups/{groupId}/subgroups", CreateSubGroupAsync)
            .WithName("CreateProductSubGroup")
            .RequireAuthorization(UpdateGroupPolicy);
        endpoints.MapPut(
                "/api/v1/products/groups/{groupId}/subgroups/{subGroupId}",
                UpdateSubGroupAsync)
            .WithName("UpdateProductSubGroup")
            .RequireAuthorization(UpdateGroupPolicy);
        endpoints.MapDelete(
                "/api/v1/products/groups/{groupId}/subgroups/{subGroupId}",
                DeleteSubGroupAsync)
            .WithName("DeleteProductSubGroup")
            .RequireAuthorization(UpdateGroupPolicy);

        endpoints.MapGet("/api/v1/products/departments", GetDepartmentsAsync)
            .WithName("GetProductDepartments")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/departments/{departmentId}", GetDepartmentByIdAsync)
            .WithName("GetProductDepartmentById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/departments", CreateDepartmentAsync)
            .WithName("CreateProductDepartment")
            .RequireAuthorization(CreateDepartmentPolicy);
        endpoints.MapPut("/api/v1/products/departments/{departmentId}", UpdateDepartmentAsync)
            .WithName("UpdateProductDepartment")
            .RequireAuthorization(UpdateDepartmentPolicy);
        endpoints.MapDelete("/api/v1/products/departments/{departmentId}", DeleteDepartmentAsync)
            .WithName("DeleteProductDepartment")
            .RequireAuthorization(DeleteDepartmentPolicy);

        endpoints.MapGet("/api/v1/products/brands", GetBrandsAsync)
            .WithName("GetProductBrands")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/products/brands/{brandId}", GetBrandByIdAsync)
            .WithName("GetProductBrandById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/products/brands", CreateBrandAsync)
            .WithName("CreateProductBrand")
            .RequireAuthorization(CreateBrandPolicy);
        endpoints.MapPut("/api/v1/products/brands/{brandId}", UpdateBrandAsync)
            .WithName("UpdateProductBrand")
            .RequireAuthorization(UpdateBrandPolicy);
        endpoints.MapDelete("/api/v1/products/brands/{brandId}", DeleteBrandAsync)
            .WithName("DeleteProductBrand")
            .RequireAuthorization(DeleteBrandPolicy);

        return endpoints;
    }

    private static Task<IResult> GetGroupsAsync(
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(
            httpContext,
            repository,
            loggerFactory,
            search,
            status,
            page,
            pageSize,
            repository.GetGroupPageAsync,
            "groups",
            cancellationToken);

    private static Task<IResult> GetDepartmentsAsync(
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(
            httpContext,
            repository,
            loggerFactory,
            search,
            status,
            page,
            pageSize,
            repository.GetDepartmentPageAsync,
            "departments",
            cancellationToken);

    private static Task<IResult> GetBrandsAsync(
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        GetPageAsync(
            httpContext,
            repository,
            loggerFactory,
            search,
            status,
            page,
            pageSize,
            repository.GetBrandPageAsync,
            "brands",
            cancellationToken);

    private static async Task<IResult> GetPageAsync(
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? status,
        int page,
        int pageSize,
        Func<long, ProductClassificationQuery, CancellationToken, Task<ProductClassificationPage>>
            readPage,
        string action,
        CancellationToken cancellationToken)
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
            var query = new ProductClassificationQuery(
                string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                statusFilter,
                page,
                pageSize);
            var result = await readPage(companyId, query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, action);
        }
    }

    private static async Task<IResult> GetGroupByIdAsync(
        string groupId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        try
        {
            var detail = await repository.GetGroupByIdAsync(companyId, parsedGroupId, cancellationToken);
            return detail is null ? GroupNotFound() : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "group detail");
        }
    }

    private static async Task<IResult> GetSubGroupsAsync(
        string groupId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        try
        {
            var items = await repository.GetSubGroupsAsync(companyId, parsedGroupId, cancellationToken);
            return items is null ? GroupNotFound() : Results.Ok(items);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "subgroups");
        }
    }

    private static async Task<IResult> CreateGroupAsync(
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, MaximumGroupNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateGroupAsync(companyId, input, cancellationToken);
            return MapWriteResult(
                result,
                created: true,
                deleted: false,
                "PRODUCT_GROUP_NOT_FOUND",
                "PRODUCT_GROUP_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create group");
        }
    }

    private static async Task<IResult> UpdateGroupAsync(
        string groupId,
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        var input = TryBuildInput(request, MaximumGroupNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateGroupAsync(
                companyId,
                parsedGroupId,
                input,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: false,
                "PRODUCT_GROUP_NOT_FOUND",
                "PRODUCT_GROUP_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update group");
        }
    }

    private static async Task<IResult> DeleteGroupAsync(
        string groupId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        try
        {
            var result = await repository.DeleteGroupAsync(
                companyId,
                parsedGroupId,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: true,
                "PRODUCT_GROUP_NOT_FOUND",
                "PRODUCT_GROUP_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete group");
        }
    }

    private static async Task<IResult> CreateSubGroupAsync(
        string groupId,
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        var input = TryBuildInput(request, MaximumSubGroupNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateSubGroupAsync(
                companyId,
                parsedGroupId,
                input,
                cancellationToken);
            return MapWriteResult(
                result,
                created: true,
                deleted: false,
                "PRODUCT_GROUP_NOT_FOUND",
                "PRODUCT_SUBGROUP_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create subgroup");
        }
    }

    private static async Task<IResult> UpdateSubGroupAsync(
        string groupId,
        string subGroupId,
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        if (!TryParsePositiveId(subGroupId, out var parsedSubGroupId))
        {
            return InvalidIdentifier("subGroupId");
        }

        var input = TryBuildInput(request, MaximumSubGroupNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateSubGroupAsync(
                companyId,
                parsedGroupId,
                parsedSubGroupId,
                input,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: false,
                "PRODUCT_SUBGROUP_NOT_FOUND",
                "PRODUCT_SUBGROUP_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update subgroup");
        }
    }

    private static async Task<IResult> DeleteSubGroupAsync(
        string groupId,
        string subGroupId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(groupId, out var parsedGroupId))
        {
            return InvalidIdentifier("groupId");
        }

        if (!TryParsePositiveId(subGroupId, out var parsedSubGroupId))
        {
            return InvalidIdentifier("subGroupId");
        }

        try
        {
            var result = await repository.DeleteSubGroupAsync(
                companyId,
                parsedGroupId,
                parsedSubGroupId,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: true,
                "PRODUCT_SUBGROUP_NOT_FOUND",
                "PRODUCT_SUBGROUP_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete subgroup");
        }
    }

    private static async Task<IResult> GetDepartmentByIdAsync(
        string departmentId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(departmentId, out var parsedDepartmentId))
        {
            return InvalidIdentifier("departmentId");
        }

        try
        {
            var detail = await repository.GetDepartmentByIdAsync(
                companyId,
                parsedDepartmentId,
                cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "PRODUCT_DEPARTMENT_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "department detail");
        }
    }

    private static async Task<IResult> CreateDepartmentAsync(
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, MaximumDepartmentNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateDepartmentAsync(companyId, input, cancellationToken);
            return MapWriteResult(
                result,
                created: true,
                deleted: false,
                "PRODUCT_DEPARTMENT_NOT_FOUND",
                "PRODUCT_DEPARTMENT_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create department");
        }
    }

    private static async Task<IResult> UpdateDepartmentAsync(
        string departmentId,
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(departmentId, out var parsedDepartmentId))
        {
            return InvalidIdentifier("departmentId");
        }

        var input = TryBuildInput(request, MaximumDepartmentNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateDepartmentAsync(
                companyId,
                parsedDepartmentId,
                input,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: false,
                "PRODUCT_DEPARTMENT_NOT_FOUND",
                "PRODUCT_DEPARTMENT_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update department");
        }
    }

    private static async Task<IResult> DeleteDepartmentAsync(
        string departmentId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(departmentId, out var parsedDepartmentId))
        {
            return InvalidIdentifier("departmentId");
        }

        try
        {
            var result = await repository.DeleteDepartmentAsync(
                companyId,
                parsedDepartmentId,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: true,
                "PRODUCT_DEPARTMENT_NOT_FOUND",
                "PRODUCT_DEPARTMENT_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete department");
        }
    }

    private static async Task<IResult> GetBrandByIdAsync(
        string brandId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(brandId, out var parsedBrandId))
        {
            return InvalidIdentifier("brandId");
        }

        try
        {
            var detail = await repository.GetBrandByIdAsync(companyId, parsedBrandId, cancellationToken);
            return detail is null
                ? Results.NotFound(new { error = "PRODUCT_BRAND_NOT_FOUND" })
                : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return DirectoryUnavailable(exception, loggerFactory, "brand detail");
        }
    }

    private static async Task<IResult> CreateBrandAsync(
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        var input = TryBuildInput(request, MaximumBrandNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateBrandAsync(companyId, input, cancellationToken);
            return MapWriteResult(
                result,
                created: true,
                deleted: false,
                "PRODUCT_BRAND_NOT_FOUND",
                "PRODUCT_BRAND_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create brand");
        }
    }

    private static async Task<IResult> UpdateBrandAsync(
        string brandId,
        ProductClassificationWriteRequest request,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(brandId, out var parsedBrandId))
        {
            return InvalidIdentifier("brandId");
        }

        var input = TryBuildInput(request, MaximumBrandNameLength, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateBrandAsync(
                companyId,
                parsedBrandId,
                input,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: false,
                "PRODUCT_BRAND_NOT_FOUND",
                "PRODUCT_BRAND_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update brand");
        }
    }

    private static async Task<IResult> DeleteBrandAsync(
        string brandId,
        HttpContext httpContext,
        IProductClassificationRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadActor(httpContext.User, out _, out var companyId))
        {
            return ActorNotIdentified();
        }

        if (!TryParsePositiveId(brandId, out var parsedBrandId))
        {
            return InvalidIdentifier("brandId");
        }

        try
        {
            var result = await repository.DeleteBrandAsync(
                companyId,
                parsedBrandId,
                cancellationToken);
            return MapWriteResult(
                result,
                created: false,
                deleted: true,
                "PRODUCT_BRAND_NOT_FOUND",
                "PRODUCT_BRAND_IN_USE");
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete brand");
        }
    }

    internal static ProductClassificationWriteInput? TryBuildInput(
        ProductClassificationWriteRequest request,
        int maximumNameLength,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            validation["name"] = ["Name is required."];
        }
        else if (name.Length > maximumNameLength)
        {
            validation["name"] = [$"Name must not exceed {maximumNameLength} characters."];
        }

        if (request.Status is not (null or 0 or 1))
        {
            validation["status"] = ["Status must be 0 or 1."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new ProductClassificationWriteInput(name, request.Status);
    }

    private static IResult MapWriteResult(
        ProductClassificationWriteResult result,
        bool created,
        bool deleted,
        string notFoundCode,
        string inUseCode) =>
        result.Outcome switch
        {
            ProductClassificationOutcome.Success => deleted
                ? Results.NoContent()
                : created
                    ? Results.Json(new { id = result.Id }, statusCode: StatusCodes.Status201Created)
                    : Results.Ok(new { id = result.Id }),
            ProductClassificationOutcome.NotFound => Results.NotFound(new { error = notFoundCode }),
            ProductClassificationOutcome.InUse => Results.Conflict(new { error = inUseCode }),
            ProductClassificationOutcome.Conflict => Results.Conflict(
                new { error = "PRODUCT_CLASSIFICATION_WRITE_CONFLICT" }),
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

    private static IResult GroupNotFound() =>
        Results.NotFound(new { error = "PRODUCT_GROUP_NOT_FOUND" });

    private static IResult InvalidIdentifier(string field) =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            [field] = ["Identifier must be a positive integer."]
        });

    private static IResult Unavailable() =>
        Results.Json(
            new { error = "PRODUCT_CLASSIFICATION_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);

    private static IResult DirectoryUnavailable(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ProductClassification").LogError(
            "Product classification {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        return Results.Json(
            new { error = "PRODUCT_CLASSIFICATION_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("ProductClassification").LogError(
            "Product classification {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PRODUCT_CLASSIFICATION_WRITE_CONFLICT" });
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
            return Results.Conflict(new { error = "PRODUCT_CLASSIFICATION_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "PRODUCT_CLASSIFICATION_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Unavailable();
    }
}
