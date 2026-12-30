using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Products;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Products;
using Agilium.Manager.Infrastructure.Products;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class ProductDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestProductRepository _repository;

    public ProductDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestProductRepository)_factory.Services
            .GetRequiredService<IProductRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryProductEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/products");
        using var lookups = await client.GetAsync("/api/v1/products/lookups");
        using var detail = await client.GetAsync("/api/v1/products/101");
        using var create = await client.PostAsJsonAsync("/api/v1/products", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/products/101", new { });
        using var delete = await client.DeleteAsync("/api/v1/products/101");
        using var barcodes = await client.GetAsync("/api/v1/products/101/barcodes");
        using var addBarcode = await client.PostAsJsonAsync(
            "/api/v1/products/101/barcodes",
            new { code = "7891234567890" });
        using var removeBarcode = await client.DeleteAsync("/api/v1/products/101/barcodes/1");
        using var photos = await client.GetAsync("/api/v1/products/101/photos");
        using var photoContent = await client.GetAsync("/api/v1/products/101/photos/1/content");
        using var addPhoto = await client.PostAsJsonAsync("/api/v1/products/101/photos", new { });
        using var updatePhoto = await client.PutAsJsonAsync("/api/v1/products/101/photos/1", new { });
        using var removePhoto = await client.DeleteAsync("/api/v1/products/101/photos/1");
        using var stockMovements = await client.GetAsync("/api/v1/products/101/stock-movements");
        using var priceHistory = await client.GetAsync("/api/v1/products/101/price-history");
        using var clientPrices = await client.GetAsync("/api/v1/products/101/client-prices");
        using var clientLookups = await client.GetAsync("/api/v1/products/101/client-lookups");
        using var addClientPrice = await client.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { });
        using var removeClientPrice = await client.DeleteAsync(
            "/api/v1/products/101/client-prices/1");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, barcodes.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, addBarcode.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, removeBarcode.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, photos.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, photoContent.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, addPhoto.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, updatePhoto.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, removePhoto.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, stockMovements.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, priceHistory.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, clientPrices.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, clientLookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, addClientPrice.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, removeClientPrice.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products",
            ValidPayload("Novo"));
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/products/101",
            ValidPayload("Atualizado"));
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/products/101");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(ProductEndpoint.CreateProductTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/products",
            ValidPayload("Criado"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var updater = CreateAuthorizedClient(ProductEndpoint.UpdateProductTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/products/101",
            ValidPayload("Alterado"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(ProductEndpoint.DeleteProductTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/products/101");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(ProductEndpoint.CreateProductTag + "0");
        using var wrongTagCreate = await wrongTag.PostAsJsonAsync(
            "/api/v1/products",
            ValidPayload("Negado"));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagCreate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsApprovedProjectionWithFiltersAndCompanyScope()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/products");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        var newest = items[0];
        Assert.Equal("102", newest.GetProperty("productId").GetString());
        Assert.Equal("000002", newest.GetProperty("code").GetString());
        Assert.Equal("Beta Product", newest.GetProperty("name").GetString());
        Assert.Equal("2", newest.GetProperty("classification").GetString());
        Assert.Equal(2, newest.GetProperty("type").GetInt32());
        Assert.Equal(5, newest.GetProperty("price").GetDouble());
        Assert.Equal(0, newest.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Null, newest.GetProperty("groupName").ValueKind);

        var oldest = items[1];
        Assert.Equal("101", oldest.GetProperty("productId").GetString());
        Assert.Equal("000001", oldest.GetProperty("code").GetString());
        Assert.Equal("Alpha Product", oldest.GetProperty("name").GetString());
        Assert.Equal("1", oldest.GetProperty("classification").GetString());
        Assert.Equal(2, oldest.GetProperty("type").GetInt32());
        Assert.Equal(10.5, oldest.GetProperty("price").GetDouble());
        Assert.Equal(1, oldest.GetProperty("status").GetInt32());
        Assert.Equal("Bebidas", oldest.GetProperty("groupName").GetString());
        Assert.Equal("Refrigerantes", oldest.GetProperty("subGroupName").GetString());
        Assert.Equal("Mercearia", oldest.GetProperty("departmentName").GetString());
        Assert.Equal("Marca A", oldest.GetProperty("brandName").GetString());
        Assert.DoesNotContain("Other Company Product", body, StringComparison.Ordinal);
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", body, StringComparison.OrdinalIgnoreCase);

        using var search = await client.GetAsync("/api/v1/products?search=7891234567890");
        using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());

        using var inactive = await client.GetAsync("/api/v1/products?status=0");
        using var inactiveJson = JsonDocument.Parse(await inactive.Content.ReadAsStringAsync());
        Assert.Equal("102", inactiveJson.RootElement.GetProperty("items")[0]
            .GetProperty("productId").GetString());

        using var group = await client.GetAsync("/api/v1/products?groupId=10");
        using var groupJson = JsonDocument.Parse(await group.Content.ReadAsStringAsync());
        Assert.Equal(1, groupJson.RootElement.GetProperty("totalCount").GetInt64());

        using var secondPage = await client.GetAsync("/api/v1/products?page=2&pageSize=1");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(2, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("101", secondPageJson.RootElement.GetProperty("items")[0]
            .GetProperty("productId").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=3",
                     "?groupId=abc",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/products" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task LookupsReturnActiveUnitsFromLegacyRegistry()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var response = await viewer.GetAsync("/api/v1/products/lookups");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var units = json.RootElement.GetProperty("units");
        Assert.Equal(3, units.GetArrayLength());
        Assert.Equal("CX", units[0].GetProperty("sigla").GetString());
        Assert.Equal("Caixa", units[0].GetProperty("description").GetString());
        Assert.Equal("KG", units[1].GetProperty("sigla").GetString());
        Assert.Equal("UN", units[2].GetProperty("sigla").GetString());
        Assert.Equal("Unidade", units[2].GetProperty("description").GetString());
        Assert.Equal(3, json.RootElement.GetProperty("taxRegime").GetInt32());
        var cst = json.RootElement.GetProperty("cst");
        Assert.Equal(2, cst.GetArrayLength());
        Assert.Equal("00", cst[0].GetProperty("code").GetString());
        Assert.Equal("Tributada integralmente", cst[0].GetProperty("description").GetString());
        var csosn = json.RootElement.GetProperty("csosn");
        Assert.Equal(1, csosn.GetArrayLength());
        Assert.Equal("102", csosn[0].GetProperty("code").GetString());
        var departments = json.RootElement.GetProperty("departments");
        Assert.Equal(1, departments.GetArrayLength());
        Assert.Equal("30", departments[0].GetProperty("id").GetString());
        Assert.Equal("Mercearia", departments[0].GetProperty("name").GetString());
        var brands = json.RootElement.GetProperty("brands");
        Assert.Equal(1, brands.GetArrayLength());
        Assert.Equal("40", brands[0].GetProperty("id").GetString());
        Assert.Equal("Marca A", brands[0].GetProperty("name").GetString());
        var groups = json.RootElement.GetProperty("groups");
        Assert.Equal(1, groups.GetArrayLength());
        Assert.Equal("10", groups[0].GetProperty("id").GetString());
        Assert.Equal("Bebidas", groups[0].GetProperty("name").GetString());
        var subGroups = json.RootElement.GetProperty("subGroups");
        Assert.Equal(1, subGroups.GetArrayLength());
        Assert.Equal("20", subGroups[0].GetProperty("id").GetString());
        Assert.Equal("10", subGroups[0].GetProperty("groupId").GetString());
        Assert.Equal("Refrigerantes", subGroups[0].GetProperty("name").GetString());
        var cfopSales = json.RootElement.GetProperty("cfopSales");
        Assert.Equal(2, cfopSales.GetArrayLength());
        Assert.Equal(5102, cfopSales[0].GetProperty("code").GetInt32());
        Assert.Equal("Venda de mercadoria", cfopSales[0].GetProperty("description").GetString());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DetailReturnsFullProjectionAndScopesCompanyAndId()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/products/101");
        var body = await found.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("101", root.GetProperty("productId").GetString());
        Assert.Equal("000001", root.GetProperty("code").GetString());
        Assert.Equal("10", root.GetProperty("groupId").GetString());
        Assert.Equal("20", root.GetProperty("subGroupId").GetString());
        Assert.Equal("30", root.GetProperty("departmentId").GetString());
        Assert.Equal("40", root.GetProperty("brandId").GetString());
        Assert.Equal(5.5, root.GetProperty("ibptFederal").GetDouble());
        Assert.Equal(7.25, root.GetProperty("lastPurchasePrice").GetDouble());
        Assert.Equal(6.75, root.GetProperty("averageCost").GetDouble());
        Assert.Equal("7891234567890", root.GetProperty("barcodes")[0].GetString());
        Assert.Equal("00", root.GetProperty("icmsCst").GetString());
        Assert.Equal(18, root.GetProperty("icmsRate").GetDouble());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("ipiCst").ValueKind);
        Assert.Equal("01", root.GetProperty("pisCst").GetString());
        Assert.Equal(1.65, root.GetProperty("pisRate").GetDouble());
        Assert.Equal("01", root.GetProperty("cofinsCst").GetString());
        Assert.Equal(7.6, root.GetProperty("cofinsRate").GetDouble());
        Assert.Equal(0, root.GetProperty("icmsStMva").GetDouble());
        Assert.Equal(5102, root.GetProperty("nuCfop").GetInt32());
        Assert.Equal(0, root.GetProperty("storageOrigin").GetInt32());

        using var otherCompany = await client.GetAsync("/api/v1/products/201");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var invalid = await client.GetAsync("/api/v1/products/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndAppliesLegacyDefaults()
    {
        using var creator = CreateAuthorizedClient(ProductEndpoint.CreateProductTag);
        foreach (var payload in new object[]
                 {
                     new { name = (string?)null, classification = "1", type = 2 },
                     new { name = new string('n', 51), classification = "1", type = 2 },
                     new { name = "X", classification = "5", type = 2 },
                     new { name = "X", classification = "1", type = 4 },
                     new { name = "X", classification = "1", type = 2, price = -1d },
                     new { name = "X", classification = "1", type = 2, minQuantity = -1d },
                     new { name = "X", classification = "1", type = 2, ibptFederal = 100.1d },
                     new { name = "X", classification = "1", type = 2, status = 3 },
                     new { name = "X", classification = "1", type = 2, stockReturns = 2 },
                     new { name = "X", classification = "1", type = 2, scale = 2 },
                     new { name = "X", classification = "1", type = 2, groupId = "abc" },
                     new { name = "X", classification = "1", type = 2, purchaseUnit = "123456" },
                     new { name = "X", classification = "1", type = 2, icmsCst = "123456" },
                     new { name = "X", classification = "1", type = 2, icmsRate = 100.1d },
                     new { name = "X", classification = "1", type = 2, icmsStMva = -1d },
                     new { name = "X", classification = "1", type = 2, cofinsCst = " 123456 " },
                     new { name = "X", classification = "1", type = 2, averageCost = -1d },
                     new { name = "X", classification = "1", type = 2, nuCfop = 0 },
                     new { name = "X", classification = "1", type = 2, nuCfop = 10000 },
                     new { name = "X", classification = "1", type = 2, storageOrigin = 3 }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/products", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/products",
            new
            {
                name = "  Novo Produto  ",
                price = 12.3456,
                ncm = "12.345.678/0001",
                cest = " 12345-67 ",
                groupId = "10",
                departmentId = "30",
                brandId = "40",
                ibptState = 7.456,
                icmsCst = " 00 ",
                icmsRate = 18.004,
                icmsStMva = 40.5,
                pisCst = "01",
                pisRate = 1.65,
                cofinsCst = "01",
                cofinsRate = 7.6,
                averageCost = 7.891,
                nuCfop = 5102,
                storageOrigin = 1
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("103", createdJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/products/103");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000004", root.GetProperty("code").GetString());
        Assert.Equal("Novo Produto", root.GetProperty("name").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal(1, root.GetProperty("stockReturns").GetInt32());
        Assert.Equal(0, root.GetProperty("scale").GetInt32());
        Assert.Equal(2, root.GetProperty("type").GetInt32());
        Assert.Equal("1", root.GetProperty("classification").GetString());
        Assert.Equal(12.346, root.GetProperty("price").GetDouble());
        Assert.Equal("123456780001", root.GetProperty("ncm").GetString());
        Assert.Equal("1234567", root.GetProperty("cest").GetString());
        Assert.Equal("10", root.GetProperty("groupId").GetString());
        Assert.Equal(7.46, root.GetProperty("ibptState").GetDouble());
        Assert.Equal("00", root.GetProperty("icmsCst").GetString());
        Assert.Equal(18, root.GetProperty("icmsRate").GetDouble());
        Assert.Equal(0, root.GetProperty("icmsReduction").GetDouble());
        Assert.Equal(40.5, root.GetProperty("icmsStMva").GetDouble());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("ipiCst").ValueKind);
        Assert.Equal(0, root.GetProperty("ipiRate").GetDouble());
        Assert.Equal("01", root.GetProperty("pisCst").GetString());
        Assert.Equal(1.65, root.GetProperty("pisRate").GetDouble());
        Assert.Equal("01", root.GetProperty("cofinsCst").GetString());
        Assert.Equal(7.6, root.GetProperty("cofinsRate").GetDouble());
        Assert.Equal("30", root.GetProperty("departmentId").GetString());
        Assert.Equal("Mercearia", root.GetProperty("departmentName").GetString());
        Assert.Equal("40", root.GetProperty("brandId").GetString());
        Assert.Equal("Marca A", root.GetProperty("brandName").GetString());
        Assert.Equal(7.891, root.GetProperty("averageCost").GetDouble());
        Assert.Equal(0, root.GetProperty("lastPurchasePrice").GetDouble());
        Assert.Equal(5102, root.GetProperty("nuCfop").GetInt32());
        Assert.Equal(1, root.GetProperty("storageOrigin").GetInt32());

        using var invalidReference = await creator.PostAsJsonAsync(
            "/api/v1/products",
            new { name = "X", classification = "1", type = 2, groupId = "11" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidReference.StatusCode);
        Assert.Contains(
            "groupId",
            await invalidReference.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdatePersistsChangesAndRecordsPriceHistory()
    {
        using var updater = CreateAuthorizedClient(ProductEndpoint.UpdateProductTag);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/products/101",
            new
            {
                name = "Alpha Updated",
                classification = "1",
                type = 2,
                price = 11.0,
                minQuantity = 3,
                groupId = (string?)null,
                departmentId = "30",
                brandId = "40",
                saleUnit = "KG",
                averageCost = 8.5,
                nuCfop = 5405,
                storageOrigin = 2,
                icmsCst = "20",
                icmsRate = 12.5,
                icmsReduction = 33.33,
                icmsStRate = 18,
                icmsStMva = 35,
                icmsStReduction = 10,
                ipiCst = "50",
                ipiRate = 5,
                pisCst = "01",
                pisRate = 1.65,
                cofinsCst = "01",
                cofinsRate = 7.6
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("101", updatedJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/products/101");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("Alpha Updated", root.GetProperty("name").GetString());
        Assert.Equal(11.0, root.GetProperty("price").GetDouble());
        Assert.Equal(3, root.GetProperty("minQuantity").GetDouble());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("groupId").ValueKind);
        Assert.Equal("KG", root.GetProperty("saleUnit").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal("20", root.GetProperty("icmsCst").GetString());
        Assert.Equal(12.5, root.GetProperty("icmsRate").GetDouble());
        Assert.Equal(33.33, root.GetProperty("icmsReduction").GetDouble());
        Assert.Equal(18, root.GetProperty("icmsStRate").GetDouble());
        Assert.Equal(35, root.GetProperty("icmsStMva").GetDouble());
        Assert.Equal(10, root.GetProperty("icmsStReduction").GetDouble());
        Assert.Equal("50", root.GetProperty("ipiCst").GetString());
        Assert.Equal(5, root.GetProperty("ipiRate").GetDouble());
        Assert.Equal("30", root.GetProperty("departmentId").GetString());
        Assert.Equal("Mercearia", root.GetProperty("departmentName").GetString());
        Assert.Equal("40", root.GetProperty("brandId").GetString());
        Assert.Equal("Marca A", root.GetProperty("brandName").GetString());
        Assert.Equal(8.5, root.GetProperty("averageCost").GetDouble());
        Assert.Equal(7.25, root.GetProperty("lastPurchasePrice").GetDouble());
        Assert.Equal(5405, root.GetProperty("nuCfop").GetInt32());
        Assert.Equal(2, root.GetProperty("storageOrigin").GetInt32());
        Assert.Single(_repository.PriceHistory);
        Assert.Equal("tester", _repository.PriceHistory[0].User);
        Assert.Equal(11.0, _repository.PriceHistory[0].NewPrice);
        Assert.Equal(10.5, _repository.PriceHistory[0].OldPrice);

        using var samePrice = await updater.PutAsJsonAsync(
            "/api/v1/products/101",
            new { name = "Alpha Updated", classification = "1", type = 2, price = 11.0004 });
        Assert.Equal(HttpStatusCode.OK, samePrice.StatusCode);
        Assert.Single(_repository.PriceHistory);

        using var unknownGroup = await updater.PutAsJsonAsync(
            "/api/v1/products/101",
            new { name = "Alpha", classification = "1", type = 2, groupId = "999" });
        Assert.Equal(HttpStatusCode.BadRequest, unknownGroup.StatusCode);

        using var otherCompany = await updater.PutAsJsonAsync(
            "/api/v1/products/201",
            new { name = "Alpha", classification = "1", type = 2 });
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/products/abc",
            new { name = "Alpha", classification = "1", type = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesProductAndMapsInUseAndNotFound()
    {
        using var deleter = CreateAuthorizedClient(ProductEndpoint.DeleteProductTag);

        using var first = await deleter.DeleteAsync("/api/v1/products/101");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/products/101");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        _repository.InUseProductId = 102;
        using var inUse = await deleter.DeleteAsync("/api/v1/products/102");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "PRODUCT_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await deleter.DeleteAsync("/api/v1/products/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var viewer = _factory.CreateClient();
        viewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));
        using var list = await viewer.GetAsync("/api/v1/products");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var lookups = await viewer.GetAsync("/api/v1/products/lookups");
        Assert.Equal(HttpStatusCode.Forbidden, lookups.StatusCode);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(ProductEndpoint.CreateProductTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync(
            "/api/v1/products",
            ValidPayload("Sem ator"));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task BarcodesListAddAndDeleteMirrorLegacyDuplicateRule()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var updater = CreateAuthorizedClient(ProductEndpoint.UpdateProductTag);

        using var list = await viewer.GetAsync("/api/v1/products/101/barcodes");
        var listBody = await list.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listJson = JsonDocument.Parse(listBody);
        Assert.Equal(1, listJson.RootElement.GetArrayLength());
        Assert.Equal("9001", listJson.RootElement[0].GetProperty("id").GetString());
        Assert.Equal("7891234567890", listJson.RootElement[0].GetProperty("code").GetString());

        using var otherCompany = await viewer.GetAsync("/api/v1/products/201/barcodes");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        using var invalidProduct = await viewer.GetAsync("/api/v1/products/abc/barcodes");
        Assert.Equal(HttpStatusCode.BadRequest, invalidProduct.StatusCode);

        using var viewerCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/101/barcodes",
            new { code = "7899999999999" });
        Assert.Equal(HttpStatusCode.Forbidden, viewerCreate.StatusCode);
        using var viewerDelete = await viewer.DeleteAsync("/api/v1/products/101/barcodes/9001");
        Assert.Equal(HttpStatusCode.Forbidden, viewerDelete.StatusCode);

        foreach (var payload in new object[]
                 {
                     new { code = (string?)null },
                     new { code = "   " },
                     new { code = new string('9', 51) }
                 })
        {
            using var invalid = await updater.PostAsJsonAsync("/api/v1/products/101/barcodes", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await updater.PostAsJsonAsync(
            "/api/v1/products/101/barcodes",
            new { code = " 7899999999999 " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("9002", createdJson.RootElement.GetProperty("id").GetString());

        using var afterCreate = await viewer.GetAsync("/api/v1/products/101/barcodes");
        using var afterCreateJson = JsonDocument.Parse(await afterCreate.Content.ReadAsStringAsync());
        Assert.Equal(2, afterCreateJson.RootElement.GetArrayLength());
        Assert.Equal("7891234567890", afterCreateJson.RootElement[0].GetProperty("code").GetString());
        Assert.Equal("7899999999999", afterCreateJson.RootElement[1].GetProperty("code").GetString());

        using var detail = await viewer.GetAsync("/api/v1/products/101");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(2, detailJson.RootElement.GetProperty("barcodes").GetArrayLength());
        Assert.Equal(
            "7899999999999",
            detailJson.RootElement.GetProperty("barcodes")[1].GetString());

        using var duplicate = await updater.PostAsJsonAsync(
            "/api/v1/products/101/barcodes",
            new { code = "7891234567890" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains(
            "BARCODE_IN_USE",
            await duplicate.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        // ExisteCdBarra legado: a duplicidade só é bloqueada contra produto ativo
        // (STPRODUTO = 1), então produtos inativos aceitam códigos repetidos.
        using var inactive = await updater.PostAsJsonAsync(
            "/api/v1/products/102/barcodes",
            new { code = "7890000000001" });
        Assert.Equal(HttpStatusCode.Created, inactive.StatusCode);
        using var inactiveAgain = await updater.PostAsJsonAsync(
            "/api/v1/products/102/barcodes",
            new { code = "7890000000001" });
        Assert.Equal(HttpStatusCode.Created, inactiveAgain.StatusCode);
        using var activeWithInactiveCode = await updater.PostAsJsonAsync(
            "/api/v1/products/101/barcodes",
            new { code = "7890000000001" });
        Assert.Equal(HttpStatusCode.Created, activeWithInactiveCode.StatusCode);

        using var unknownProduct = await updater.PostAsJsonAsync(
            "/api/v1/products/999/barcodes",
            new { code = "7891111111111" });
        Assert.Equal(HttpStatusCode.NotFound, unknownProduct.StatusCode);

        using var removed = await updater.DeleteAsync("/api/v1/products/101/barcodes/9002");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using var removedAgain = await updater.DeleteAsync("/api/v1/products/101/barcodes/9002");
        Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
        Assert.Contains(
            "BARCODE_NOT_FOUND",
            await removedAgain.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var fromOtherProduct = await updater.DeleteAsync("/api/v1/products/102/barcodes/9001");
        Assert.Equal(HttpStatusCode.NotFound, fromOtherProduct.StatusCode);
        using var removeFromUnknownProduct = await updater.DeleteAsync(
            "/api/v1/products/999/barcodes/9001");
        Assert.Equal(HttpStatusCode.NotFound, removeFromUnknownProduct.StatusCode);
        Assert.Contains(
            "PRODUCT_NOT_FOUND",
            await removeFromUnknownProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var invalidBarcodeId = await updater.DeleteAsync("/api/v1/products/101/barcodes/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidBarcodeId.StatusCode);
    }

    [Fact]
    public async Task PhotosListServeContentAndSupportCreateUpdateDelete()
    {
        byte[] jpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x02, 0x03];
        byte[] updatedBytes = [0xFF, 0xD8, 0xFF, 0xE1, 0x09];
        var jpegBase64 = Convert.ToBase64String(jpegBytes);
        var updatedBase64 = Convert.ToBase64String(updatedBytes);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var updater = CreateAuthorizedClient(ProductEndpoint.UpdateProductTag);

        using var list = await viewer.GetAsync("/api/v1/products/101/photos");
        var listBody = await list.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listJson = JsonDocument.Parse(listBody);
        Assert.Equal(1, listJson.RootElement.GetArrayLength());
        var first = listJson.RootElement[0];
        Assert.Equal("9100", first.GetProperty("id").GetString());
        Assert.Equal("Frente", first.GetProperty("description").GetString());
        Assert.NotEqual(JsonValueKind.Null, first.GetProperty("createdAt").ValueKind);
        Assert.Equal(3, first.EnumerateObject().Count());

        using var otherCompany = await viewer.GetAsync("/api/v1/products/201/photos");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        using var invalidProduct = await viewer.GetAsync("/api/v1/products/abc/photos");
        Assert.Equal(HttpStatusCode.BadRequest, invalidProduct.StatusCode);

        using var content = await viewer.GetAsync("/api/v1/products/101/photos/9100/content");
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal("image/jpeg", content.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x01 },
            await content.Content.ReadAsByteArrayAsync());
        Assert.True(content.Headers.CacheControl?.NoStore);

        using var missingPhotoContent = await viewer.GetAsync(
            "/api/v1/products/101/photos/9999/content");
        Assert.Equal(HttpStatusCode.NotFound, missingPhotoContent.StatusCode);
        Assert.Contains(
            "PHOTO_NOT_FOUND",
            await missingPhotoContent.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var otherProductPhoto = await viewer.GetAsync(
            "/api/v1/products/102/photos/9100/content");
        Assert.Equal(HttpStatusCode.NotFound, otherProductPhoto.StatusCode);
        using var otherCompanyPhoto = await viewer.GetAsync(
            "/api/v1/products/201/photos/9100/content");
        Assert.Equal(HttpStatusCode.NotFound, otherCompanyPhoto.StatusCode);
        Assert.Contains(
            "PRODUCT_NOT_FOUND",
            await otherCompanyPhoto.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var invalidPhotoId = await viewer.GetAsync(
            "/api/v1/products/101/photos/abc/content");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPhotoId.StatusCode);

        using var viewerCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/101/photos",
            new { contentBase64 = jpegBase64 });
        Assert.Equal(HttpStatusCode.Forbidden, viewerCreate.StatusCode);
        using var viewerUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/products/101/photos/9100",
            new { description = "Negado" });
        Assert.Equal(HttpStatusCode.Forbidden, viewerUpdate.StatusCode);
        using var viewerDelete = await viewer.DeleteAsync("/api/v1/products/101/photos/9100");
        Assert.Equal(HttpStatusCode.Forbidden, viewerDelete.StatusCode);

        foreach (var payload in new object[]
                 {
                     new { contentBase64 = (string?)null },
                     new { contentBase64 = "not-base64" },
                     new { contentBase64 = Convert.ToBase64String(new byte[] { 0x89, 0x50, 0x4E, 0x47 }) },
                     new { description = new string('d', 256), contentBase64 = jpegBase64 }
                 })
        {
            using var invalid = await updater.PostAsJsonAsync("/api/v1/products/101/photos", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await updater.PostAsJsonAsync(
            "/api/v1/products/101/photos",
            new { description = "  Lateral  ", contentBase64 = "data:image/jpeg;base64," + jpegBase64 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("9101", createdJson.RootElement.GetProperty("id").GetString());

        using var unknownProduct = await updater.PostAsJsonAsync(
            "/api/v1/products/999/photos",
            new { contentBase64 = jpegBase64 });
        Assert.Equal(HttpStatusCode.NotFound, unknownProduct.StatusCode);

        using var emptyUpdate = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/9101",
            new { });
        Assert.Equal(HttpStatusCode.BadRequest, emptyUpdate.StatusCode);
        using var invalidUpdateImage = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/9101",
            new { contentBase64 = "xyz" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdateImage.StatusCode);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/9101",
            new { description = "Traseira", contentBase64 = updatedBase64 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("9101", updatedJson.RootElement.GetProperty("id").GetString());

        using var descriptionOnly = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/9101",
            new { description = "Traseira 2" });
        Assert.Equal(HttpStatusCode.OK, descriptionOnly.StatusCode);
        using var clearedDescription = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/9101",
            new { description = "" });
        Assert.Equal(HttpStatusCode.OK, clearedDescription.StatusCode);

        using var afterUpdate = await viewer.GetAsync("/api/v1/products/101/photos");
        using var afterUpdateJson = JsonDocument.Parse(await afterUpdate.Content.ReadAsStringAsync());
        Assert.Equal(2, afterUpdateJson.RootElement.GetArrayLength());
        Assert.Equal("9101", afterUpdateJson.RootElement[0].GetProperty("id").GetString());
        Assert.Equal(
            JsonValueKind.Null,
            afterUpdateJson.RootElement[0].GetProperty("description").ValueKind);
        Assert.Equal("Frente", afterUpdateJson.RootElement[1].GetProperty("description").GetString());

        using var updatedContent = await viewer.GetAsync("/api/v1/products/101/photos/9101/content");
        Assert.Equal(updatedBytes, await updatedContent.Content.ReadAsByteArrayAsync());

        using var removed = await updater.DeleteAsync("/api/v1/products/101/photos/9101");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using var removedAgain = await updater.DeleteAsync("/api/v1/products/101/photos/9101");
        Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
        Assert.Contains(
            "PHOTO_NOT_FOUND",
            await removedAgain.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var updateRemoved = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/9101",
            new { description = "Sumiu" });
        Assert.Equal(HttpStatusCode.NotFound, updateRemoved.StatusCode);
        using var fromOtherProduct = await updater.DeleteAsync("/api/v1/products/102/photos/9100");
        Assert.Equal(HttpStatusCode.NotFound, fromOtherProduct.StatusCode);
        using var removeFromUnknownProduct = await updater.DeleteAsync(
            "/api/v1/products/999/photos/9100");
        Assert.Equal(HttpStatusCode.NotFound, removeFromUnknownProduct.StatusCode);
        Assert.Contains(
            "PRODUCT_NOT_FOUND",
            await removeFromUnknownProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var invalidUpdateId = await updater.PutAsJsonAsync(
            "/api/v1/products/101/photos/abc",
            new { description = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdateId.StatusCode);
    }

    [Fact]
    public async Task StockMovementsPriceHistoryAndClientPricesAreScopedAndOrdered()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var movements = await viewer.GetAsync("/api/v1/products/101/stock-movements");
        var movementsBody = await movements.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, movements.StatusCode);
        using var movementsJson = JsonDocument.Parse(movementsBody);
        Assert.Equal(2, movementsJson.RootElement.GetArrayLength());
        var latestMovement = movementsJson.RootElement[0];
        Assert.Equal("7002", latestMovement.GetProperty("id").GetString());
        Assert.Equal(2, latestMovement.GetProperty("type").GetInt32());
        Assert.Equal("Venda 000010", latestMovement.GetProperty("description").GetString());
        Assert.Equal(2.5, latestMovement.GetProperty("quantity").GetDouble());
        Assert.Equal("Almoxarifado", latestMovement.GetProperty("stockName").GetString());
        Assert.Equal("tester", latestMovement.GetProperty("userName").GetString());
        Assert.NotEqual(JsonValueKind.Null, latestMovement.GetProperty("movedAt").ValueKind);
        var olderMovement = movementsJson.RootElement[1];
        Assert.Equal("7001", olderMovement.GetProperty("id").GetString());
        Assert.Equal(1, olderMovement.GetProperty("type").GetInt32());
        Assert.DoesNotContain("senha", movementsBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", movementsBody, StringComparison.OrdinalIgnoreCase);

        using var history = await viewer.GetAsync("/api/v1/products/101/price-history");
        var historyBody = await history.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        using var historyJson = JsonDocument.Parse(historyBody);
        Assert.Equal(2, historyJson.RootElement.GetArrayLength());
        var latestPrice = historyJson.RootElement[0];
        Assert.Equal("8001", latestPrice.GetProperty("id").GetString());
        Assert.Equal(10.5, latestPrice.GetProperty("newPrice").GetDouble());
        Assert.Equal(9.5, latestPrice.GetProperty("oldPrice").GetDouble());
        Assert.Equal("tester", latestPrice.GetProperty("userName").GetString());
        Assert.NotEqual(JsonValueKind.Null, latestPrice.GetProperty("changedAt").ValueKind);
        Assert.Equal("8000", historyJson.RootElement[1].GetProperty("id").GetString());

        using var clientPrices = await viewer.GetAsync("/api/v1/products/101/client-prices");
        var clientPricesBody = await clientPrices.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, clientPrices.StatusCode);
        using var clientPricesJson = JsonDocument.Parse(clientPricesBody);
        Assert.Equal(2, clientPricesJson.RootElement.GetArrayLength());
        var firstClientPrice = clientPricesJson.RootElement[0];
        Assert.Equal("9502", firstClientPrice.GetProperty("id").GetString());
        Assert.Equal("501", firstClientPrice.GetProperty("clientId").GetString());
        Assert.Equal("Cliente A", firstClientPrice.GetProperty("clientName").GetString());
        Assert.Equal(2, firstClientPrice.GetProperty("differenceType").GetInt32());
        Assert.Equal(2, firstClientPrice.GetProperty("valueType").GetInt32());
        Assert.Equal(5, firstClientPrice.GetProperty("value").GetDouble());
        Assert.Equal("tester", firstClientPrice.GetProperty("userName").GetString());
        Assert.NotEqual(JsonValueKind.Null, firstClientPrice.GetProperty("createdAt").ValueKind);
        Assert.Equal(
            "Cliente B",
            clientPricesJson.RootElement[1].GetProperty("clientName").GetString());

        foreach (var path in new[]
                 {
                     "/api/v1/products/201/stock-movements",
                     "/api/v1/products/201/price-history",
                     "/api/v1/products/201/client-prices"
                 })
        {
            using var otherCompany = await viewer.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        }

        foreach (var path in new[]
                 {
                     "/api/v1/products/abc/stock-movements",
                     "/api/v1/products/abc/price-history",
                     "/api/v1/products/abc/client-prices"
                 })
        {
            using var invalid = await viewer.GetAsync(path);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        foreach (var path in new[]
                 {
                     "/api/v1/products/102/stock-movements",
                     "/api/v1/products/102/price-history",
                     "/api/v1/products/102/client-prices"
                 })
        {
            using var empty = await viewer.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            using var emptyJson = JsonDocument.Parse(await empty.Content.ReadAsStringAsync());
            Assert.Equal(0, emptyJson.RootElement.GetArrayLength());
        }
    }

    [Fact]
    public async Task ClientPricesCanBeAddedAndDeletedWithLegacyDiscountRules()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var updater = CreateAuthorizedClient(ProductEndpoint.UpdateProductTag);

        using var lookups = await viewer.GetAsync("/api/v1/products/101/client-lookups");
        var lookupsBody = await lookups.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);
        using var lookupsJson = JsonDocument.Parse(lookupsBody);
        Assert.Equal(3, lookupsJson.RootElement.GetArrayLength());
        Assert.Equal("501", lookupsJson.RootElement[0].GetProperty("id").GetString());
        Assert.Equal("Cliente A", lookupsJson.RootElement[0].GetProperty("name").GetString());
        Assert.Equal("Cliente C", lookupsJson.RootElement[2].GetProperty("name").GetString());
        Assert.DoesNotContain("cpf", lookupsBody, StringComparison.OrdinalIgnoreCase);

        using var lookupsOtherCompany = await viewer.GetAsync(
            "/api/v1/products/201/client-lookups");
        Assert.Equal(HttpStatusCode.NotFound, lookupsOtherCompany.StatusCode);
        using var lookupsInvalid = await viewer.GetAsync("/api/v1/products/abc/client-lookups");
        Assert.Equal(HttpStatusCode.BadRequest, lookupsInvalid.StatusCode);

        using var viewerCreate = await viewer.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "503", differenceType = 1, valueType = 1, value = 10d });
        Assert.Equal(HttpStatusCode.Forbidden, viewerCreate.StatusCode);
        using var viewerDelete = await viewer.DeleteAsync(
            "/api/v1/products/101/client-prices/9501");
        Assert.Equal(HttpStatusCode.Forbidden, viewerDelete.StatusCode);

        foreach (var payload in new object[]
                 {
                     new { clientId = (string?)null, differenceType = 1, valueType = 1, value = 10d },
                     new { clientId = "abc", differenceType = 1, valueType = 1, value = 10d },
                     new { clientId = "503", differenceType = 3, valueType = 1, value = 10d },
                     new { clientId = "503", differenceType = 1, valueType = 0, value = 10d },
                     new { clientId = "503", differenceType = 1, valueType = 1, value = -1d },
                     new { clientId = "503", differenceType = 1, valueType = 1, value = (double?)null }
                 })
        {
            using var invalid = await updater.PostAsJsonAsync(
                "/api/v1/products/101/client-prices",
                payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await updater.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "503", differenceType = 1, valueType = 1, value = 10d });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("9601", createdJson.RootElement.GetProperty("id").GetString());

        using var afterCreate = await viewer.GetAsync("/api/v1/products/101/client-prices");
        using var afterCreateJson = JsonDocument.Parse(await afterCreate.Content.ReadAsStringAsync());
        Assert.Equal(3, afterCreateJson.RootElement.GetArrayLength());
        var added = afterCreateJson.RootElement[2];
        Assert.Equal("9601", added.GetProperty("id").GetString());
        Assert.Equal("503", added.GetProperty("clientId").GetString());
        Assert.Equal("Cliente C", added.GetProperty("clientName").GetString());
        Assert.Equal(1, added.GetProperty("differenceType").GetInt32());
        Assert.Equal(1, added.GetProperty("valueType").GetInt32());
        Assert.Equal(10, added.GetProperty("value").GetDouble());
        Assert.Equal("tester", added.GetProperty("userName").GetString());
        Assert.NotEqual(JsonValueKind.Null, added.GetProperty("createdAt").ValueKind);

        using var unknownClient = await updater.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "999", differenceType = 1, valueType = 1, value = 10d });
        Assert.Equal(HttpStatusCode.BadRequest, unknownClient.StatusCode);
        Assert.Contains(
            "clientId",
            await unknownClient.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        // Regras legadas de desconto: percentual < 100 e valor < preço do produto (10.5).
        using var percentualDiscount = await updater.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "503", differenceType = 1, valueType = 1, value = 100d });
        Assert.Equal(HttpStatusCode.BadRequest, percentualDiscount.StatusCode);
        Assert.Contains(
            "value",
            await percentualDiscount.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var valueDiscount = await updater.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "503", differenceType = 1, valueType = 2, value = 10.5d });
        Assert.Equal(HttpStatusCode.BadRequest, valueDiscount.StatusCode);
        using var allowedDiscount = await updater.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "503", differenceType = 1, valueType = 2, value = 10d });
        Assert.Equal(HttpStatusCode.Created, allowedDiscount.StatusCode);
        using var increase = await updater.PostAsJsonAsync(
            "/api/v1/products/101/client-prices",
            new { clientId = "502", differenceType = 2, valueType = 1, value = 150d });
        Assert.Equal(HttpStatusCode.Created, increase.StatusCode);

        using var otherCompany = await updater.PostAsJsonAsync(
            "/api/v1/products/201/client-prices",
            new { clientId = "503", differenceType = 1, valueType = 1, value = 10d });
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var removed = await updater.DeleteAsync("/api/v1/products/101/client-prices/9601");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using var removedAgain = await updater.DeleteAsync(
            "/api/v1/products/101/client-prices/9601");
        Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
        Assert.Contains(
            "CLIENT_PRICE_NOT_FOUND",
            await removedAgain.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var fromOtherProduct = await updater.DeleteAsync(
            "/api/v1/products/102/client-prices/9501");
        Assert.Equal(HttpStatusCode.NotFound, fromOtherProduct.StatusCode);
        using var fromUnknownProduct = await updater.DeleteAsync(
            "/api/v1/products/999/client-prices/9501");
        Assert.Equal(HttpStatusCode.NotFound, fromUnknownProduct.StatusCode);
        Assert.Contains(
            "PRODUCT_NOT_FOUND",
            await fromUnknownProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        using var invalidId = await updater.DeleteAsync("/api/v1/products/101/client-prices/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public void ProductQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlProductRepository.SelectPageSql,
            MySqlProductRepository.CountSql,
            MySqlProductRepository.SelectByIdSql,
            MySqlProductRepository.SelectBarcodesSql,
            MySqlProductRepository.SelectUnitsSql,
            MySqlProductRepository.SelectCompanyTaxRegimeSql,
            MySqlProductRepository.SelectCstSql,
            MySqlProductRepository.SelectCsosnSql,
            MySqlProductRepository.SelectDepartmentsSql,
            MySqlProductRepository.SelectBrandsSql,
            MySqlProductRepository.SelectCfopSalesSql,
            MySqlProductRepository.SelectProductForUpdateSql,
            MySqlProductRepository.SelectNextCodeSql,
            MySqlProductRepository.SelectUuidShortSql,
            MySqlProductRepository.GroupExistsSql,
            MySqlProductRepository.SubGroupExistsSql,
            MySqlProductRepository.DepartmentExistsSql,
            MySqlProductRepository.BrandExistsSql,
            MySqlProductRepository.ProductExistsSql,
            MySqlProductRepository.SelectBarcodeListSql,
            MySqlProductRepository.SelectPhotoListSql,
            MySqlProductRepository.SelectPhotoContentSql,
            MySqlProductRepository.SelectPhotoForUpdateSql,
            MySqlProductRepository.SelectStockMovementsSql,
            MySqlProductRepository.SelectPriceHistorySql,
            MySqlProductRepository.SelectClientPricesSql,
            MySqlProductRepository.SelectProductPriceSql,
            MySqlProductRepository.ActiveClientExistsSql,
            MySqlProductRepository.SelectActiveClientsSql
        ];

        foreach (var statement in readStatements)
        {
            var withoutLock = statement.Replace("FOR UPDATE", string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", withoutLock, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlProductRepository.InsertSql,
            MySqlProductRepository.UpdateSql,
            MySqlProductRepository.DeleteSql,
            MySqlProductRepository.InsertPriceHistorySql,
            MySqlProductRepository.InsertBarcodeSql,
            MySqlProductRepository.DeleteBarcodeSql,
            MySqlProductRepository.InsertPhotoSql,
            MySqlProductRepository.UpdatePhotoDescriptionSql,
            MySqlProductRepository.UpdatePhotoContentSql,
            MySqlProductRepository.DeletePhotoSql,
            MySqlProductRepository.InsertClientPriceSql,
            MySqlProductRepository.DeleteClientPriceSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("p.IDEMPRESA = @companyId", MySqlProductRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("prod_barra", MySqlProductRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY p.IDPRODUTO DESC, p.CDPRODUTO DESC", MySqlProductRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlProductRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("@productId", MySqlProductRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("p.IDEMPRESA = @companyId", MySqlProductRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("MAX(CAST(CDPRODUTO AS UNSIGNED))", MySqlProductRepository.SelectNextCodeSql, StringComparison.Ordinal);
        Assert.Contains("FROM unidade WHERE STATIVO = 1", MySqlProductRepository.SelectUnitsSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY DSSIGLA", MySqlProductRepository.SelectUnitsSql, StringComparison.Ordinal);
        Assert.Contains("IDEMPRESA = @companyId", MySqlProductRepository.DeleteSql, StringComparison.Ordinal);
        Assert.Contains("prod_preco", MySqlProductRepository.InsertPriceHistorySql, StringComparison.Ordinal);
        Assert.Contains("PCIBPTFED", MySqlProductRepository.UpdateSql, StringComparison.Ordinal);
        Assert.Contains("STESTOQUE", MySqlProductRepository.InsertSql, StringComparison.Ordinal);
        Assert.Contains("SELECT CRT FROM empresa WHERE IDEMPRESA = @companyId", MySqlProductRepository.SelectCompanyTaxRegimeSql, StringComparison.Ordinal);
        Assert.Contains("FROM cst ORDER BY CST", MySqlProductRepository.SelectCstSql, StringComparison.Ordinal);
        Assert.Contains("FROM csosn ORDER BY CST", MySqlProductRepository.SelectCsosnSql, StringComparison.Ordinal);
        foreach (var column in new[]
                 {
                     "DSICMS_CST", "PCICMS_ALIQ", "PCICMS_REDUCBC", "PCICMSST_ALIQ",
                     "PCICMSST_MVA", "PCICMSST_REDUCBC", "DSIPI_CST", "PCIPI_ALIQ",
                     "DSPIS_CST", "PCPIS_ALIQ", "DSCOFINS_CST", "PCCOFINS_ALIQ"
                 })
        {
            Assert.Contains(column, MySqlProductRepository.SelectByIdSql, StringComparison.Ordinal);
            Assert.Contains(column, MySqlProductRepository.InsertSql, StringComparison.Ordinal);
            Assert.Contains(column, MySqlProductRepository.UpdateSql, StringComparison.Ordinal);
        }

        foreach (var column in new[] { "VLCUSTOMEDIO", "NUCFOP", "STORIGEMPROD" })
        {
            Assert.Contains(column, MySqlProductRepository.InsertSql, StringComparison.Ordinal);
            Assert.Contains(column, MySqlProductRepository.UpdateSql, StringComparison.Ordinal);
        }

        Assert.Contains("p.NUCFOP", MySqlProductRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("p.STORIGEMPROD", MySqlProductRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("p.VLULTIMACOMPRA", MySqlProductRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.DoesNotContain("VLULTIMACOMPRA", MySqlProductRepository.InsertSql, StringComparison.Ordinal);
        Assert.DoesNotContain("VLULTIMACOMPRA", MySqlProductRepository.UpdateSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_departamento", MySqlProductRepository.SelectDepartmentsSql, StringComparison.Ordinal);
        Assert.Contains("IDEMPRESA = @companyId AND STDEP = 1 ORDER BY NMDEP", MySqlProductRepository.SelectDepartmentsSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_marca", MySqlProductRepository.SelectBrandsSql, StringComparison.Ordinal);
        Assert.Contains("IDEMPRESA = @companyId AND STMARCA = 1 ORDER BY NMMARCA", MySqlProductRepository.SelectBrandsSql, StringComparison.Ordinal);
        Assert.Contains("FROM cfop WHERE TPCFOP = 'S' ORDER BY CDCFOP", MySqlProductRepository.SelectCfopSalesSql, StringComparison.Ordinal);

        Assert.Contains("FROM produto WHERE IDPRODUTO = @productId", MySqlProductRepository.ProductExistsSql, StringComparison.Ordinal);
        Assert.Contains("IDEMPRESA = @companyId", MySqlProductRepository.ProductExistsSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_barra", MySqlProductRepository.SelectBarcodeListSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY CDBARRA", MySqlProductRepository.SelectBarcodeListSql, StringComparison.Ordinal);
        Assert.Contains("p.STPRODUTO = 1", MySqlProductRepository.BarcodeInUseSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN produto AS p", MySqlProductRepository.BarcodeInUseSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_foto", MySqlProductRepository.SelectPhotoListSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY DSFOTO", MySqlProductRepository.SelectPhotoListSql, StringComparison.Ordinal);
        Assert.Contains("SELECT FOTO FROM prod_foto", MySqlProductRepository.SelectPhotoContentSql, StringComparison.Ordinal);
        Assert.Contains("DTHRCADFOTO", MySqlProductRepository.InsertPhotoSql, StringComparison.Ordinal);
        Assert.Contains("NOW()", MySqlProductRepository.InsertPhotoSql, StringComparison.Ordinal);
        Assert.Contains("@productId", MySqlProductRepository.DeleteBarcodeSql, StringComparison.Ordinal);
        Assert.Contains("@productId", MySqlProductRepository.DeletePhotoSql, StringComparison.Ordinal);
        Assert.Contains("@content", MySqlProductRepository.UpdatePhotoContentSql, StringComparison.Ordinal);
        Assert.DoesNotContain("@content", MySqlProductRepository.UpdatePhotoDescriptionSql, StringComparison.Ordinal);

        Assert.Contains("FROM estoquehst AS h", MySqlProductRepository.SelectStockMovementsSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN estoque AS e", MySqlProductRepository.SelectStockMovementsSql, StringComparison.Ordinal);
        Assert.Contains("p.IDEMPRESA = @companyId", MySqlProductRepository.SelectStockMovementsSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY h.DTHRHST DESC", MySqlProductRepository.SelectStockMovementsSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_preco AS pp", MySqlProductRepository.SelectPriceHistorySql, StringComparison.Ordinal);
        Assert.Contains("p.IDEMPRESA = @companyId", MySqlProductRepository.SelectPriceHistorySql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY pp.DTPROD_PRECO DESC", MySqlProductRepository.SelectPriceHistorySql, StringComparison.Ordinal);
        Assert.Contains("FROM cli_preco AS cp", MySqlProductRepository.SelectClientPricesSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN cliente AS c", MySqlProductRepository.SelectClientPricesSql, StringComparison.Ordinal);
        Assert.Contains("p.IDEMPRESA = @companyId", MySqlProductRepository.SelectClientPricesSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.NMCLIENTE", MySqlProductRepository.SelectClientPricesSql, StringComparison.Ordinal);

        Assert.Contains("SELECT NUPRECO FROM produto", MySqlProductRepository.SelectProductPriceSql, StringComparison.Ordinal);
        Assert.Contains("IDEMPRESA = @companyId", MySqlProductRepository.SelectProductPriceSql, StringComparison.Ordinal);
        Assert.Contains("STCLIENTE = 1", MySqlProductRepository.ActiveClientExistsSql, StringComparison.Ordinal);
        Assert.Contains("FROM cliente WHERE STCLIENTE = 1 ORDER BY NMCLIENTE", MySqlProductRepository.SelectActiveClientsSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO cli_preco", MySqlProductRepository.InsertClientPriceSql, StringComparison.Ordinal);
        Assert.Contains("DTHRCAD", MySqlProductRepository.InsertClientPriceSql, StringComparison.Ordinal);
        Assert.Contains("NOW()", MySqlProductRepository.InsertClientPriceSql, StringComparison.Ordinal);
        Assert.Contains("@productId", MySqlProductRepository.DeleteClientPriceSql, StringComparison.Ordinal);

        Assert.True(ProductEndpoint.IsJpeg([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.False(ProductEndpoint.IsJpeg([0x89, 0x50, 0x4E, 0x47]));
        Assert.False(ProductEndpoint.IsJpeg(Array.Empty<byte>()));
        Assert.Equal(50, ProductEndpoint.MaximumBarcodeLength);
        Assert.Equal(255, ProductEndpoint.MaximumPhotoDescriptionLength);
        Assert.Equal(5 * 1024 * 1024, ProductEndpoint.MaximumPhotoBytes);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlProductRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlProductRepository.BuildSearchPattern("  "));
        Assert.Equal(12.346, MySqlProductRepository.RoundPrice(12.3456));
        Assert.Equal(12.346, MySqlProductRepository.RoundPrice(12.3455));
        Assert.Equal(5.5, MySqlProductRepository.RoundPercentage(5.5));
        Assert.Equal(5.51, MySqlProductRepository.RoundPercentage(5.505));
        Assert.Equal(1, MySqlProductRepository.DefaultActiveStatus);
        Assert.Equal(2, MySqlProductRepository.DefaultProductType);
        Assert.Equal("1", MySqlProductRepository.DefaultClassification);
        Assert.Equal(1, MySqlProductRepository.DefaultStockReturns);
        Assert.Equal(0, MySqlProductRepository.DefaultScale);
    }

    private static object ValidPayload(string name) =>
        new { name, classification = "2", type = 2, price = 9.99 };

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
