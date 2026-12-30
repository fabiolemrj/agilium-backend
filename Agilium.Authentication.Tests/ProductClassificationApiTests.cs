using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Products;
using Agilium.Manager.Application.Products;
using Agilium.Manager.Infrastructure.Products;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class ProductClassificationApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestProductClassificationRepository _repository;

    public ProductClassificationApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestProductClassificationRepository)_factory.Services
            .GetRequiredService<IProductClassificationRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryClassificationEndpoint()
    {
        using var client = _factory.CreateClient();

        string[] reads =
        [
            "/api/v1/products/groups",
            "/api/v1/products/groups/7001",
            "/api/v1/products/groups/7001/subgroups",
            "/api/v1/products/departments",
            "/api/v1/products/departments/9001",
            "/api/v1/products/brands",
            "/api/v1/products/brands/9501"
        ];
        foreach (var path in reads)
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using var createGroup = await client.PostAsJsonAsync("/api/v1/products/groups", new { });
        using var updateGroup = await client.PutAsJsonAsync("/api/v1/products/groups/7001", new { });
        using var deleteGroup = await client.DeleteAsync("/api/v1/products/groups/7002");
        using var createSubGroup = await client.PostAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups",
            new { });
        using var updateSubGroup = await client.PutAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups/8002",
            new { });
        using var deleteSubGroup = await client.DeleteAsync(
            "/api/v1/products/groups/7001/subgroups/8002");
        using var createDepartment = await client.PostAsJsonAsync(
            "/api/v1/products/departments",
            new { });
        using var updateDepartment = await client.PutAsJsonAsync(
            "/api/v1/products/departments/9001",
            new { });
        using var deleteDepartment = await client.DeleteAsync("/api/v1/products/departments/9002");
        using var createBrand = await client.PostAsJsonAsync("/api/v1/products/brands", new { });
        using var updateBrand = await client.PutAsJsonAsync("/api/v1/products/brands/9501", new { });
        using var deleteBrand = await client.DeleteAsync("/api/v1/products/brands/9502");

        Assert.Equal(HttpStatusCode.Unauthorized, createGroup.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updateGroup.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deleteGroup.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, createSubGroup.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updateSubGroup.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deleteSubGroup.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, createDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updateDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deleteDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, createBrand.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updateBrand.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deleteBrand.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenGroupCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/groups",
            new { name = "Novo" });
        using var forbiddenGroupUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/products/groups/7001",
            new { name = "Bebidas 2" });
        using var forbiddenGroupDelete = await viewer.DeleteAsync("/api/v1/products/groups/7002");
        using var forbiddenSubGroupCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups",
            new { name = "Sucos" });
        using var forbiddenSubGroupUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups/8002",
            new { name = "Cervejas 2" });
        using var forbiddenSubGroupDelete = await viewer.DeleteAsync(
            "/api/v1/products/groups/7001/subgroups/8002");
        using var forbiddenDepartmentCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/departments",
            new { name = "Novo" });
        using var forbiddenDepartmentUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/products/departments/9001",
            new { name = "Mercearia 2" });
        using var forbiddenDepartmentDelete = await viewer.DeleteAsync(
            "/api/v1/products/departments/9002");
        using var forbiddenBrandCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/brands",
            new { name = "Nova" });
        using var forbiddenBrandUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/products/brands/9501",
            new { name = "Marca A2" });
        using var forbiddenBrandDelete = await viewer.DeleteAsync("/api/v1/products/brands/9502");

        Assert.Equal(HttpStatusCode.Forbidden, forbiddenGroupCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenGroupUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenGroupDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenSubGroupCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenSubGroupUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenSubGroupDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDepartmentCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDepartmentUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDepartmentDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenBrandCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenBrandUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenBrandDelete.StatusCode);

        using var groupCreator = CreateAuthorizedClient(ProductClassificationEndpoint.CreateGroupTag);
        using var createdGroup = await groupCreator.PostAsJsonAsync(
            "/api/v1/products/groups",
            new { name = "Novo Grupo" });
        Assert.Equal(HttpStatusCode.Created, createdGroup.StatusCode);

        using var groupUpdater = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateGroupTag);
        using var updatedGroup = await groupUpdater.PutAsJsonAsync(
            "/api/v1/products/groups/7001",
            new { name = "Bebidas 2" });
        Assert.Equal(HttpStatusCode.OK, updatedGroup.StatusCode);

        using var createdSubGroup = await groupUpdater.PostAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups",
            new { name = "Sucos" });
        Assert.Equal(HttpStatusCode.Created, createdSubGroup.StatusCode);
        using var updatedSubGroup = await groupUpdater.PutAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups/8002",
            new { name = "Cervejas 2" });
        Assert.Equal(HttpStatusCode.OK, updatedSubGroup.StatusCode);
        using var deletedSubGroup = await groupUpdater.DeleteAsync(
            "/api/v1/products/groups/7001/subgroups/8002");
        Assert.Equal(HttpStatusCode.NoContent, deletedSubGroup.StatusCode);

        using var groupDeleter = CreateAuthorizedClient(ProductClassificationEndpoint.DeleteGroupTag);
        using var deletedGroup = await groupDeleter.DeleteAsync("/api/v1/products/groups/7002");
        Assert.Equal(HttpStatusCode.NoContent, deletedGroup.StatusCode);

        using var departmentCreator = CreateAuthorizedClient(
            ProductClassificationEndpoint.CreateDepartmentTag);
        using var createdDepartment = await departmentCreator.PostAsJsonAsync(
            "/api/v1/products/departments",
            new { name = "Novo Departamento" });
        Assert.Equal(HttpStatusCode.Created, createdDepartment.StatusCode);
        using var departmentUpdater = CreateAuthorizedClient(
            ProductClassificationEndpoint.UpdateDepartmentTag);
        using var updatedDepartment = await departmentUpdater.PutAsJsonAsync(
            "/api/v1/products/departments/9001",
            new { name = "Mercearia 2" });
        Assert.Equal(HttpStatusCode.OK, updatedDepartment.StatusCode);
        using var departmentDeleter = CreateAuthorizedClient(
            ProductClassificationEndpoint.DeleteDepartmentTag);
        using var deletedDepartment = await departmentDeleter.DeleteAsync(
            "/api/v1/products/departments/9002");
        Assert.Equal(HttpStatusCode.NoContent, deletedDepartment.StatusCode);

        using var brandCreator = CreateAuthorizedClient(ProductClassificationEndpoint.CreateBrandTag);
        using var createdBrand = await brandCreator.PostAsJsonAsync(
            "/api/v1/products/brands",
            new { name = "Marca Nova" });
        Assert.Equal(HttpStatusCode.Created, createdBrand.StatusCode);
        using var brandUpdater = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateBrandTag);
        using var updatedBrand = await brandUpdater.PutAsJsonAsync(
            "/api/v1/products/brands/9501",
            new { name = "Marca A2" });
        Assert.Equal(HttpStatusCode.OK, updatedBrand.StatusCode);
        using var brandDeleter = CreateAuthorizedClient(ProductClassificationEndpoint.DeleteBrandTag);
        using var deletedBrand = await brandDeleter.DeleteAsync("/api/v1/products/brands/9502");
        Assert.Equal(HttpStatusCode.NoContent, deletedBrand.StatusCode);

        using var wrongTag = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateGroupTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/products/groups/7001",
            new { name = "Bebidas 3" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListGroupsProjectsCompanyScopeSearchStatusAndPaging()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/products/groups");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("Bebidas", items[0].GetProperty("name").GetString());
        Assert.Equal("010001", items[0].GetProperty("code").GetString());
        Assert.Equal("7001", items[0].GetProperty("id").GetString());
        Assert.Equal(1, items[0].GetProperty("status").GetInt32());
        Assert.Equal(3, items[0].GetProperty("productCount").GetInt64());
        Assert.Equal("Desativado", items[1].GetProperty("name").GetString());
        Assert.Equal(0, items[1].GetProperty("status").GetInt32());
        Assert.Equal("Limpeza", items[2].GetProperty("name").GetString());

        using var searched = await client.GetAsync("/api/v1/products/groups?search=limp");
        using var searchedJson = JsonDocument.Parse(await searched.Content.ReadAsStringAsync());
        Assert.Equal(1, searchedJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("Limpeza", searchedJson.RootElement.GetProperty("items")[0].GetProperty("name").GetString());

        using var byCode = await client.GetAsync("/api/v1/products/groups?search=010003");
        using var byCodeJson = JsonDocument.Parse(await byCode.Content.ReadAsStringAsync());
        Assert.Equal(1, byCodeJson.RootElement.GetProperty("totalCount").GetInt64());

        using var active = await client.GetAsync("/api/v1/products/groups?status=1");
        using var activeJson = JsonDocument.Parse(await active.Content.ReadAsStringAsync());
        Assert.Equal(2, activeJson.RootElement.GetProperty("totalCount").GetInt64());

        using var paged = await client.GetAsync("/api/v1/products/groups?page=2&pageSize=2");
        using var pagedJson = JsonDocument.Parse(await paged.Content.ReadAsStringAsync());
        Assert.Equal(3, pagedJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, pagedJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("Limpeza", pagedJson.RootElement.GetProperty("items")[0].GetProperty("name").GetString());

        using var invalidStatus = await client.GetAsync("/api/v1/products/groups?status=9");
        using var invalidPage = await client.GetAsync("/api/v1/products/groups?pageSize=101");
        using var invalidSearch = await client.GetAsync(
            "/api/v1/products/groups?search=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidSearch.StatusCode);
    }

    [Fact]
    public async Task GroupDetailAndSubGroupsReturnProjectionAndNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var detailResponse = await client.GetAsync("/api/v1/products/groups/7001");
        var detailBody = await detailResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detail = JsonDocument.Parse(detailBody);
        var root = detail.RootElement;
        Assert.Equal("7001", root.GetProperty("groupId").GetString());
        Assert.Equal("010001", root.GetProperty("code").GetString());
        Assert.Equal("Bebidas", root.GetProperty("name").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal(3, root.GetProperty("productCount").GetInt64());
        Assert.Equal(3, root.GetProperty("subGroupCount").GetInt64());

        using var subGroupsResponse = await client.GetAsync("/api/v1/products/groups/7001/subgroups");
        var subGroupsBody = await subGroupsResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, subGroupsResponse.StatusCode);
        using var subGroups = JsonDocument.Parse(subGroupsBody);
        Assert.Equal(3, subGroups.RootElement.GetArrayLength());
        Assert.Equal("Cervejas", subGroups.RootElement[0].GetProperty("name").GetString());
        Assert.Equal("8002", subGroups.RootElement[0].GetProperty("subGroupId").GetString());
        Assert.Equal("7001", subGroups.RootElement[0].GetProperty("groupId").GetString());
        Assert.Equal(1, subGroups.RootElement[0].GetProperty("status").GetInt32());
        Assert.Equal(0, subGroups.RootElement[0].GetProperty("productCount").GetInt64());
        Assert.Equal("Refrigerantes", subGroups.RootElement[2].GetProperty("name").GetString());
        Assert.Equal(2, subGroups.RootElement[2].GetProperty("productCount").GetInt64());

        using var otherCompany = await client.GetAsync("/api/v1/products/groups/7004");
        using var otherCompanySubGroups = await client.GetAsync("/api/v1/products/groups/7004/subgroups");
        using var unknown = await client.GetAsync("/api/v1/products/groups/123456");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherCompanySubGroups.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Contains(
            "PRODUCT_GROUP_NOT_FOUND",
            await unknown.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.GetAsync("/api/v1/products/groups/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task CreateUpdateAndDeleteGroupsValidateAndProtectReferences()
    {
        using var client = CreateAuthorizedClient(ProductClassificationEndpoint.CreateGroupTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var emptyName = await client.PostAsJsonAsync("/api/v1/products/groups", new { name = " " });
        using var longName = await client.PostAsJsonAsync(
            "/api/v1/products/groups",
            new { name = new string('g', 51) });
        using var invalidStatus = await client.PostAsJsonAsync(
            "/api/v1/products/groups",
            new { name = "Valido", status = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, emptyName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/products/groups",
            new { name = "  Importados  " });
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(createdBody);
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var detailResponse = await viewer.GetAsync($"/api/v1/products/groups/{createdId}");
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        Assert.Equal("010004", detail.RootElement.GetProperty("code").GetString());
        Assert.Equal("Importados", detail.RootElement.GetProperty("name").GetString());
        Assert.Equal(1, detail.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(0, detail.RootElement.GetProperty("productCount").GetInt64());

        using var updater = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateGroupTag);
        using var updated = await updater.PutAsJsonAsync(
            $"/api/v1/products/groups/{createdId}",
            new { name = "Importados 2", status = 0 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedDetail = await viewer.GetAsync($"/api/v1/products/groups/{createdId}");
        using var updatedJson = JsonDocument.Parse(await updatedDetail.Content.ReadAsStringAsync());
        Assert.Equal("Importados 2", updatedJson.RootElement.GetProperty("name").GetString());
        Assert.Equal(0, updatedJson.RootElement.GetProperty("status").GetInt32());

        using var unknownUpdate = await updater.PutAsJsonAsync(
            "/api/v1/products/groups/123456",
            new { name = "Nao existe" });
        Assert.Equal(HttpStatusCode.NotFound, unknownUpdate.StatusCode);

        using var deleter = CreateAuthorizedClient(ProductClassificationEndpoint.DeleteGroupTag);
        using var inUse = await deleter.DeleteAsync("/api/v1/products/groups/7001");
        var inUseBody = await inUse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains("PRODUCT_GROUP_IN_USE", inUseBody, StringComparison.Ordinal);

        using var writtenOff = await deleter.DeleteAsync("/api/v1/products/groups/7003");
        Assert.Equal(HttpStatusCode.NoContent, writtenOff.StatusCode);

        using var unknownDelete = await deleter.DeleteAsync("/api/v1/products/groups/123456");
        Assert.Equal(HttpStatusCode.NotFound, unknownDelete.StatusCode);
    }

    [Fact]
    public async Task SubGroupWritesRespectGroupOwnershipAndReferences()
    {
        using var writer = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateGroupTag);

        using var emptyName = await writer.PostAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups",
            new { name = "" });
        using var longName = await writer.PostAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups",
            new { name = new string('s', 51) });
        Assert.Equal(HttpStatusCode.BadRequest, emptyName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);

        using var otherCompanyGroup = await writer.PostAsJsonAsync(
            "/api/v1/products/groups/7004/subgroups",
            new { name = "Sucos" });
        Assert.Equal(HttpStatusCode.NotFound, otherCompanyGroup.StatusCode);

        using var created = await writer.PostAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups",
            new { name = "Sucos" });
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(createdBody);
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var updated = await writer.PutAsJsonAsync(
            $"/api/v1/products/groups/7001/subgroups/{createdId}",
            new { name = "Sucos Naturais", status = 0 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var wrongGroup = await writer.PutAsJsonAsync(
            $"/api/v1/products/groups/7002/subgroups/{createdId}",
            new { name = "Sucos 2" });
        Assert.Equal(HttpStatusCode.NotFound, wrongGroup.StatusCode);
        Assert.Contains(
            "PRODUCT_SUBGROUP_NOT_FOUND",
            await wrongGroup.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var inUse = await writer.DeleteAsync("/api/v1/products/groups/7001/subgroups/8001");
        var inUseBody = await inUse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains("PRODUCT_SUBGROUP_IN_USE", inUseBody, StringComparison.Ordinal);

        using var deleted = await writer.DeleteAsync($"/api/v1/products/groups/7001/subgroups/{createdId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var invalidId = await writer.PutAsJsonAsync(
            "/api/v1/products/groups/7001/subgroups/abc",
            new { name = "Sucos" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task DepartmentsSupportListDetailCreateUpdateAndDelete()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var response = await viewer.GetAsync("/api/v1/products/departments");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("totalCount").GetInt64());
        Assert.Equal("Mercearia", root.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal("010001", root.GetProperty("items")[0].GetProperty("code").GetString());
        Assert.Equal(4, root.GetProperty("items")[0].GetProperty("productCount").GetInt64());
        Assert.Equal("Bebidas", root.GetProperty("items")[1].GetProperty("name").GetString());

        using var searched = await viewer.GetAsync("/api/v1/products/departments?search=merce");
        using var searchedJson = JsonDocument.Parse(await searched.Content.ReadAsStringAsync());
        Assert.Equal(1, searchedJson.RootElement.GetProperty("totalCount").GetInt64());

        using var detailResponse = await viewer.GetAsync("/api/v1/products/departments/9001");
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        Assert.Equal("9001", detail.RootElement.GetProperty("id").GetString());
        Assert.Equal("Mercearia", detail.RootElement.GetProperty("name").GetString());
        Assert.Equal(4, detail.RootElement.GetProperty("productCount").GetInt64());

        using var otherCompany = await viewer.GetAsync("/api/v1/products/departments/9003");
        using var unknown = await viewer.GetAsync("/api/v1/products/departments/123456");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var creator = CreateAuthorizedClient(ProductClassificationEndpoint.CreateDepartmentTag);
        using var longName = await creator.PostAsJsonAsync(
            "/api/v1/products/departments",
            new { name = new string('d', 51) });
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/products/departments",
            new { name = "Frios" });
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(createdBody);
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var createdDetail = await viewer.GetAsync($"/api/v1/products/departments/{createdId}");
        using var createdDetailJson = JsonDocument.Parse(await createdDetail.Content.ReadAsStringAsync());
        Assert.Equal("010003", createdDetailJson.RootElement.GetProperty("code").GetString());
        Assert.Equal(1, createdDetailJson.RootElement.GetProperty("status").GetInt32());

        using var updater = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateDepartmentTag);
        using var updated = await updater.PutAsJsonAsync(
            $"/api/v1/products/departments/{createdId}",
            new { name = "Frios e Laticinios", status = 0 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(ProductClassificationEndpoint.DeleteDepartmentTag);
        using var inUse = await deleter.DeleteAsync("/api/v1/products/departments/9001");
        var inUseBody = await inUse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains("PRODUCT_DEPARTMENT_IN_USE", inUseBody, StringComparison.Ordinal);

        using var deleted = await deleter.DeleteAsync($"/api/v1/products/departments/{createdId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task BrandsSupportListDetailCreateUpdateAndDelete()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var response = await viewer.GetAsync("/api/v1/products/brands");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("totalCount").GetInt64());
        Assert.Equal("Marca A", root.GetProperty("items")[0].GetProperty("name").GetString());
        Assert.Equal("010001", root.GetProperty("items")[0].GetProperty("code").GetString());
        Assert.Equal(1, root.GetProperty("items")[0].GetProperty("productCount").GetInt64());
        Assert.Equal("Marca B", root.GetProperty("items")[1].GetProperty("name").GetString());
        Assert.Equal(0, root.GetProperty("items")[1].GetProperty("status").GetInt32());

        using var active = await viewer.GetAsync("/api/v1/products/brands?status=1");
        using var activeJson = JsonDocument.Parse(await active.Content.ReadAsStringAsync());
        Assert.Equal(1, activeJson.RootElement.GetProperty("totalCount").GetInt64());

        using var detailResponse = await viewer.GetAsync("/api/v1/products/brands/9501");
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        Assert.Equal("9501", detail.RootElement.GetProperty("id").GetString());
        Assert.Equal("Marca A", detail.RootElement.GetProperty("name").GetString());

        using var otherCompany = await viewer.GetAsync("/api/v1/products/brands/9503");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var creator = CreateAuthorizedClient(ProductClassificationEndpoint.CreateBrandTag);
        using var longName = await creator.PostAsJsonAsync(
            "/api/v1/products/brands",
            new { name = new string('m', 31) });
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/products/brands",
            new { name = new string('m', 30) });
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(createdBody);
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var createdDetail = await viewer.GetAsync($"/api/v1/products/brands/{createdId}");
        using var createdDetailJson = JsonDocument.Parse(await createdDetail.Content.ReadAsStringAsync());
        Assert.Equal("010003", createdDetailJson.RootElement.GetProperty("code").GetString());

        using var updater = CreateAuthorizedClient(ProductClassificationEndpoint.UpdateBrandTag);
        using var updated = await updater.PutAsJsonAsync(
            $"/api/v1/products/brands/{createdId}",
            new { name = "Marca C", status = 0 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(ProductClassificationEndpoint.DeleteBrandTag);
        using var inUse = await deleter.DeleteAsync("/api/v1/products/brands/9501");
        var inUseBody = await inUse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains("PRODUCT_BRAND_IN_USE", inUseBody, StringComparison.Ordinal);

        using var deleted = await deleter.DeleteAsync($"/api/v1/products/brands/{createdId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var unknown = await deleter.DeleteAsync("/api/v1/products/brands/123456");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var groups = await client.GetAsync("/api/v1/products/groups");
        using var departments = await client.GetAsync("/api/v1/products/departments");
        using var brands = await client.GetAsync("/api/v1/products/brands");
        Assert.Equal(HttpStatusCode.Forbidden, groups.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, departments.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, brands.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await groups.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(ProductClassificationEndpoint.CreateGroupTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync(
            "/api/v1/products/groups",
            new { name = "Sem ator" });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public void ClassificationQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlProductClassificationRepository.SelectGroupPageSql,
            MySqlProductClassificationRepository.CountGroupSql,
            MySqlProductClassificationRepository.SelectGroupByIdSql,
            MySqlProductClassificationRepository.GroupExistsSql,
            MySqlProductClassificationRepository.GroupInUseSql,
            MySqlProductClassificationRepository.NextGroupCodeSql,
            MySqlProductClassificationRepository.SelectSubGroupsSql,
            MySqlProductClassificationRepository.SubGroupExistsSql,
            MySqlProductClassificationRepository.SubGroupInUseSql,
            MySqlProductClassificationRepository.SelectDepartmentPageSql,
            MySqlProductClassificationRepository.CountDepartmentSql,
            MySqlProductClassificationRepository.SelectDepartmentByIdSql,
            MySqlProductClassificationRepository.DepartmentExistsSql,
            MySqlProductClassificationRepository.DepartmentInUseSql,
            MySqlProductClassificationRepository.NextDepartmentCodeSql,
            MySqlProductClassificationRepository.SelectBrandPageSql,
            MySqlProductClassificationRepository.CountBrandSql,
            MySqlProductClassificationRepository.SelectBrandByIdSql,
            MySqlProductClassificationRepository.BrandExistsSql,
            MySqlProductClassificationRepository.BrandInUseSql,
            MySqlProductClassificationRepository.NextBrandCodeSql,
            MySqlProductClassificationRepository.SelectUuidShortSql,
            MySqlProductRepository.SelectGroupsSql,
            MySqlProductRepository.SelectSubGroupsSql
        ];

        foreach (var statement in readStatements)
        {
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlProductClassificationRepository.InsertGroupSql,
            MySqlProductClassificationRepository.UpdateGroupSql,
            MySqlProductClassificationRepository.DeleteGroupSql,
            MySqlProductClassificationRepository.InsertSubGroupSql,
            MySqlProductClassificationRepository.UpdateSubGroupSql,
            MySqlProductClassificationRepository.DeleteSubGroupSql,
            MySqlProductClassificationRepository.InsertDepartmentSql,
            MySqlProductClassificationRepository.UpdateDepartmentSql,
            MySqlProductClassificationRepository.DeleteDepartmentSql,
            MySqlProductClassificationRepository.InsertBrandSql,
            MySqlProductClassificationRepository.UpdateBrandSql,
            MySqlProductClassificationRepository.DeleteBrandSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(
            "WHERE G.IDEMPRESA = @companyId",
            MySqlProductClassificationRepository.SelectGroupPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY G.NMGRUPO",
            MySqlProductClassificationRepository.SelectGroupPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlProductClassificationRepository.SelectGroupPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY SG.NMSUBGRUPO",
            MySqlProductClassificationRepository.SelectSubGroupsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "G.IDEMPRESA = @companyId",
            MySqlProductClassificationRepository.SelectSubGroupsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY D.CDDEP",
            MySqlProductClassificationRepository.SelectDepartmentPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY M.CDMARCA",
            MySqlProductClassificationRepository.SelectBrandPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "WHERE IDEMPRESA = @companyId",
            MySqlProductClassificationRepository.NextGroupCodeSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO prod_grupo",
            MySqlProductClassificationRepository.InsertGroupSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO prod_subgrupo",
            MySqlProductClassificationRepository.InsertSubGroupSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO prod_departamento",
            MySqlProductClassificationRepository.InsertDepartmentSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO prod_marca",
            MySqlProductClassificationRepository.InsertBrandSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "DELETE FROM prod_grupo",
            MySqlProductClassificationRepository.DeleteGroupSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "STATIVO = 1",
            MySqlProductRepository.SelectGroupsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "SG.STATIVO = 1",
            MySqlProductRepository.SelectSubGroupsSql,
            StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlProductClassificationRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlProductClassificationRepository.BuildSearchPattern("  "));
        Assert.Equal("000054", MySqlProductClassificationRepository.FormatCode(54));
        Assert.Equal("000001", MySqlProductClassificationRepository.FormatCode(1));
        Assert.Equal(1, MySqlProductClassificationRepository.ActiveStatus);
        Assert.Equal(50, ProductClassificationEndpoint.MaximumGroupNameLength);
        Assert.Equal(50, ProductClassificationEndpoint.MaximumSubGroupNameLength);
        Assert.Equal(50, ProductClassificationEndpoint.MaximumDepartmentNameLength);
        Assert.Equal(30, ProductClassificationEndpoint.MaximumBrandNameLength);
        Assert.Equal("TAG:2012", ProductClassificationEndpoint.CreateGroupTag);
        Assert.Equal("TAG:2013", ProductClassificationEndpoint.DeleteGroupTag);
        Assert.Equal("TAG:2015", ProductClassificationEndpoint.UpdateGroupTag);
        Assert.Equal("TAG:2176", ProductClassificationEndpoint.CreateDepartmentTag);
        Assert.Equal("TAG:2177", ProductClassificationEndpoint.DeleteDepartmentTag);
        Assert.Equal("TAG:2179", ProductClassificationEndpoint.UpdateDepartmentTag);
        Assert.Equal("TAG:2182", ProductClassificationEndpoint.CreateBrandTag);
        Assert.Equal("TAG:2183", ProductClassificationEndpoint.DeleteBrandTag);
        Assert.Equal("TAG:2185", ProductClassificationEndpoint.UpdateBrandTag);
    }

    private HttpClient CreateAuthorizedClient(string permission)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission));
        return client;
    }

    private static string CreateToken(string permission, bool includeActorClaims = true)
    {
        var claims = new List<Claim>
        {
            new("permission", permission)
        };
        if (includeActorClaims)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
            claims.Add(new Claim(JwtRegisteredClaimNames.UniqueName, "tester"));
            claims.Add(new Claim("company_id", "1"));
        }

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(UserDirectoryApiFactory.TestSigningKey));
        var token = new JwtSecurityToken(
            UserDirectoryApiFactory.TestIssuer,
            UserDirectoryApiFactory.TestAudience,
            claims,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
