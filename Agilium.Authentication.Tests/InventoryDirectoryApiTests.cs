using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Inventory;
using Agilium.Manager.Application.Inventory;
using Agilium.Manager.Infrastructure.Inventory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class InventoryDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestInventoryRepository _repository;

    public InventoryDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestInventoryRepository)_factory.Services
            .GetRequiredService<IInventoryRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryInventoryEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/inventory");
        using var detail = await client.GetAsync("/api/v1/inventory/601");
        using var products = await client.GetAsync("/api/v1/inventory/601/products");
        using var movements = await client.GetAsync("/api/v1/inventory/601/movements");
        using var composition = await client.GetAsync("/api/v1/inventory/601/composition");
        using var create = await client.PostAsJsonAsync("/api/v1/inventory", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/inventory/601", new { });
        using var delete = await client.DeleteAsync("/api/v1/inventory/601");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, products.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, movements.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, composition.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/inventory",
            ValidPayload("Tanque 02"));
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/inventory/601",
            ValidPayload("Tanque 02"));
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/inventory/601");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(InventoryEndpoint.CreateStockTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/inventory",
            ValidPayload("Tanque 02"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var updater = CreateAuthorizedClient(InventoryEndpoint.UpdateStockTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/inventory/601",
            ValidPayload("Tanque 01"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(InventoryEndpoint.DeleteStockTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/inventory/603");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(InventoryEndpoint.UpdateStockTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/inventory/602",
            ValidPayload("Almoxarifado Central"));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithSearchStatusTypeAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/inventory");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("602", items[0].GetProperty("stockId").GetString());
        Assert.Equal("Almoxarifado Central", items[0].GetProperty("description").GetString());
        Assert.Equal(2, items[0].GetProperty("type").GetInt32());
        Assert.Equal(0, items[0].GetProperty("productCount").GetInt64());
        Assert.Equal("601", items[2].GetProperty("stockId").GetString());
        Assert.Equal(1, items[2].GetProperty("type").GetInt32());
        Assert.Equal(15000, items[2].GetProperty("capacity").GetDouble());
        Assert.Equal(1, items[2].GetProperty("status").GetInt32());
        Assert.Equal(2, items[2].GetProperty("productCount").GetInt64());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);

        using var search = await client.GetAsync("/api/v1/inventory?search=tanque");
        using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "Tanque 01",
            searchJson.RootElement.GetProperty("items")[0].GetProperty("description").GetString());

        using var inactive = await client.GetAsync("/api/v1/inventory?status=0");
        using var inactiveJson = JsonDocument.Parse(await inactive.Content.ReadAsStringAsync());
        Assert.Equal(1, inactiveJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "Estoque Inativo",
            inactiveJson.RootElement.GetProperty("items")[0].GetProperty("description").GetString());

        using var tanks = await client.GetAsync("/api/v1/inventory?type=1");
        using var tanksJson = JsonDocument.Parse(await tanks.Content.ReadAsStringAsync());
        Assert.Equal(1, tanksJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "Tanque 01",
            tanksJson.RootElement.GetProperty("items")[0].GetProperty("description").GetString());

        using var secondPage = await client.GetAsync("/api/v1/inventory?page=2&pageSize=2");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(3, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, secondPageJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "Tanque 01",
            secondPageJson.RootElement.GetProperty("items")[0].GetProperty("description").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=2",
                     "?type=3",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/inventory" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailReturnsStockAndMapsNotFoundAndInvalidId()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/inventory/601");
        var body = await found.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("601", json.RootElement.GetProperty("stockId").GetString());
        Assert.Equal("Tanque 01", json.RootElement.GetProperty("description").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("type").GetInt32());
        Assert.Equal(15000, json.RootElement.GetProperty("capacity").GetDouble());
        Assert.Equal(1, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(2, json.RootElement.GetProperty("productCount").GetInt64());

        using var missing = await client.GetAsync("/api/v1/inventory/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "INVENTORY_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/inventory/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndAppliesDefaults()
    {
        using var creator = CreateAuthorizedClient(InventoryEndpoint.CreateStockTag);

        foreach (var payload in new object[]
                 {
                     new { description = (string?)null },
                     new { description = "   " },
                     new { description = new string('d', 51) },
                     new { description = "Tanque", type = 3 },
                     new { description = "Tanque", status = 2 },
                     new { description = "Tanque", capacity = -1 },
                     new { description = "Tanque", capacity = 10_000_000 }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/inventory", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/inventory",
            new { description = "  Tanque 02  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("605", createdJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/inventory/605");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("Tanque 02", root.GetProperty("description").GetString());
        Assert.Equal(1, root.GetProperty("type").GetInt32());
        Assert.Equal(0, root.GetProperty("capacity").GetDouble());
        Assert.Equal(1, root.GetProperty("status").GetInt32());

        using var explicitValues = await creator.PostAsJsonAsync(
            "/api/v1/inventory",
            new { description = "Depósito", type = 2, capacity = 120.5, status = 0 });
        Assert.Equal(HttpStatusCode.Created, explicitValues.StatusCode);
        using var explicitDetail = await viewer.GetAsync("/api/v1/inventory/606");
        using var explicitJson = JsonDocument.Parse(await explicitDetail.Content.ReadAsStringAsync());
        Assert.Equal(2, explicitJson.RootElement.GetProperty("type").GetInt32());
        Assert.Equal(120.5, explicitJson.RootElement.GetProperty("capacity").GetDouble());
        Assert.Equal(0, explicitJson.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task UpdatePersistsChangesAndKeepsOmittedFields()
    {
        using var updater = CreateAuthorizedClient(InventoryEndpoint.UpdateStockTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/inventory/602",
            new { description = "Almoxarifado Central B", capacity = 500.25 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("602", updatedJson.RootElement.GetProperty("id").GetString());

        using var afterUpdate = await viewer.GetAsync("/api/v1/inventory/602");
        using var afterJson = JsonDocument.Parse(await afterUpdate.Content.ReadAsStringAsync());
        var root = afterJson.RootElement;
        Assert.Equal("Almoxarifado Central B", root.GetProperty("description").GetString());
        Assert.Equal(2, root.GetProperty("type").GetInt32());
        Assert.Equal(500.25, root.GetProperty("capacity").GetDouble());
        Assert.Equal(1, root.GetProperty("status").GetInt32());

        using var deactivated = await updater.PutAsJsonAsync(
            "/api/v1/inventory/601",
            new { description = "Tanque 01", status = 0 });
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        using var deactivatedDetail = await viewer.GetAsync("/api/v1/inventory/601");
        using var deactivatedJson = JsonDocument.Parse(
            await deactivatedDetail.Content.ReadAsStringAsync());
        Assert.Equal(1, deactivatedJson.RootElement.GetProperty("type").GetInt32());
        Assert.Equal(15000, deactivatedJson.RootElement.GetProperty("capacity").GetDouble());
        Assert.Equal(0, deactivatedJson.RootElement.GetProperty("status").GetInt32());

        using var unknown = await updater.PutAsJsonAsync(
            "/api/v1/inventory/999",
            ValidPayload("Fantasma"));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/inventory/abc",
            ValidPayload("Tanque 01"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);

        using var invalidPayload = await updater.PutAsJsonAsync(
            "/api/v1/inventory/601",
            new { description = "Tanque 01", type = 9 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPayload.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesStockAndMapsInUseAndNotFound()
    {
        using var deleter = CreateAuthorizedClient(InventoryEndpoint.DeleteStockTag);

        using var first = await deleter.DeleteAsync("/api/v1/inventory/603");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/inventory/603");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        _repository.InUseStockId = 601;
        using var inUse = await deleter.DeleteAsync("/api/v1/inventory/601");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "INVENTORY_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await deleter.DeleteAsync("/api/v1/inventory/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task SublistEndpointsReturnPagedProjectionAndMapNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var products = await client.GetAsync("/api/v1/inventory/601/products");
        Assert.Equal(HttpStatusCode.OK, products.StatusCode);
        using var productsJson = JsonDocument.Parse(await products.Content.ReadAsStringAsync());
        var productPage = productsJson.RootElement;
        Assert.Equal(1, productPage.GetProperty("page").GetInt32());
        Assert.Equal(50, productPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, productPage.GetProperty("totalCount").GetInt64());
        var productItems = productPage.GetProperty("items");
        Assert.Equal(2, productItems.GetArrayLength());
        Assert.Equal("1001", productItems[0].GetProperty("productId").GetString());
        Assert.Equal("000001", productItems[0].GetProperty("code").GetString());
        Assert.Equal("Gasolina Comum", productItems[0].GetProperty("name").GetString());
        Assert.Equal(12000.5, productItems[0].GetProperty("quantity").GetDouble());
        Assert.Equal(5.1, productItems[0].GetProperty("averageCost").GetDouble());
        Assert.Equal(5, productItems[0].GetProperty("lastPurchasePrice").GetDouble());

        using var filtered = await client.GetAsync("/api/v1/inventory/601/products?search=etanol");
        using var filteredJson = JsonDocument.Parse(await filtered.Content.ReadAsStringAsync());
        Assert.Equal(1, filteredJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "Etanol Hidratado",
            filteredJson.RootElement.GetProperty("items")[0].GetProperty("name").GetString());

        using var secondProduct = await client.GetAsync(
            "/api/v1/inventory/601/products?page=2&pageSize=1");
        using var secondProductJson = JsonDocument.Parse(
            await secondProduct.Content.ReadAsStringAsync());
        Assert.Equal(2, secondProductJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, secondProductJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "Etanol Hidratado",
            secondProductJson.RootElement.GetProperty("items")[0].GetProperty("name").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalidProducts = await client.GetAsync(
                "/api/v1/inventory/601/products" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalidProducts.StatusCode);
        }

        using var invalidMovements = await client.GetAsync("/api/v1/inventory/601/movements?pageSize=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalidMovements.StatusCode);

        using var movements = await client.GetAsync("/api/v1/inventory/601/movements");
        Assert.Equal(HttpStatusCode.OK, movements.StatusCode);
        using var movementsJson = JsonDocument.Parse(await movements.Content.ReadAsStringAsync());
        var movementPage = movementsJson.RootElement;
        Assert.Equal(2, movementPage.GetProperty("totalCount").GetInt64());
        var movementItems = movementPage.GetProperty("items");
        Assert.Equal(2, movementItems.GetArrayLength());
        Assert.Equal("701", movementItems[0].GetProperty("id").GetString());
        Assert.Equal("000001", movementItems[0].GetProperty("productCode").GetString());
        Assert.Equal("Gasolina Comum", movementItems[0].GetProperty("productName").GetString());
        Assert.Equal(1, movementItems[0].GetProperty("type").GetInt32());
        Assert.Equal(1000, movementItems[0].GetProperty("quantity").GetDouble());
        Assert.Equal("tester", movementItems[0].GetProperty("userName").GetString());
        Assert.Equal("Compra inicial", movementItems[0].GetProperty("description").GetString());
        Assert.Equal(2, movementItems[1].GetProperty("type").GetInt32());

        using var composition = await client.GetAsync("/api/v1/inventory/601/composition");
        Assert.Equal(HttpStatusCode.OK, composition.StatusCode);
        using var compositionJson = JsonDocument.Parse(
            await composition.Content.ReadAsStringAsync());
        var compositionPage = compositionJson.RootElement;
        Assert.Equal(1, compositionPage.GetProperty("totalCount").GetInt64());
        var compositionItems = compositionPage.GetProperty("items");
        Assert.Equal(1, compositionItems.GetArrayLength());
        Assert.Equal("000010", compositionItems[0].GetProperty("productCode").GetString());
        Assert.Equal("Kit Revisão", compositionItems[0].GetProperty("productName").GetString());
        Assert.Equal("000011", compositionItems[0].GetProperty("componentCode").GetString());
        Assert.Equal("Óleo 5W30", compositionItems[0].GetProperty("componentName").GetString());
        Assert.Equal(2, compositionItems[0].GetProperty("quantity").GetDouble());
        Assert.Equal(45.5, compositionItems[0].GetProperty("price").GetDouble());

        foreach (var empty in new[] { "products", "movements", "composition" })
        {
            using var ok = await client.GetAsync($"/api/v1/inventory/602/{empty}");
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            using var emptyJson = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
            Assert.Equal(0, emptyJson.RootElement.GetProperty("items").GetArrayLength());
            Assert.Equal(0, emptyJson.RootElement.GetProperty("totalCount").GetInt64());

            using var missing = await client.GetAsync($"/api/v1/inventory/999/{empty}");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Contains(
                "INVENTORY_NOT_FOUND",
                await missing.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);

            using var invalid = await client.GetAsync($"/api/v1/inventory/abc/{empty}");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var list = await client.GetAsync("/api/v1/inventory");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var products = await client.GetAsync("/api/v1/inventory/601/products");
        Assert.Equal(HttpStatusCode.Forbidden, products.StatusCode);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(InventoryEndpoint.CreateStockTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync(
            "/api/v1/inventory",
            ValidPayload("Tanque 02"));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public void InventoryQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlInventoryRepository.SelectPageSql,
            MySqlInventoryRepository.CountSql,
            MySqlInventoryRepository.SelectByIdSql,
            MySqlInventoryRepository.SelectForUpdateSql,
            MySqlInventoryRepository.SelectStockExistsSql,
            MySqlInventoryRepository.StockInUseSql,
            MySqlInventoryRepository.SelectUuidShortSql,
            MySqlInventoryRepository.SelectProductsSql,
            MySqlInventoryRepository.CountProductsSql,
            MySqlInventoryRepository.SelectMovementsSql,
            MySqlInventoryRepository.CountMovementsSql,
            MySqlInventoryRepository.SelectCompositionSql,
            MySqlInventoryRepository.CountCompositionSql
        ];

        foreach (var statement in readStatements)
        {
            var withoutLock = statement.Replace(
                "FOR UPDATE",
                string.Empty,
                StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", withoutLock, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlInventoryRepository.InsertSql,
            MySqlInventoryRepository.UpdateSql,
            MySqlInventoryRepository.DeleteSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM estoque AS e", MySqlInventoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("WHERE e.IDEMPRESA = @companyId", MySqlInventoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY e.DSESTOQUE", MySqlInventoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlInventoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("IDESTOQUE = @stockId AND e.IDEMPRESA = @companyId", MySqlInventoryRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("FROM estoque_prod WHERE IDESTOQUE = @stockId", MySqlInventoryRepository.StockInUseSql, StringComparison.Ordinal);
        Assert.Contains("FROM estoquehst WHERE IDESTOQUE = @stockId", MySqlInventoryRepository.StockInUseSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_composicao WHERE IDESTOQUE = @stockId", MySqlInventoryRepository.StockInUseSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO estoque", MySqlInventoryRepository.InsertSql, StringComparison.Ordinal);
        Assert.Contains("UPDATE estoque SET", MySqlInventoryRepository.UpdateSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM estoque WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId", MySqlInventoryRepository.DeleteSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN produto AS p ON p.IDPRODUTO = ep.IDPRODUTO", MySqlInventoryRepository.SelectProductsSql, StringComparison.Ordinal);
        Assert.Contains("p.NMPRODUTO LIKE @pattern OR p.CDPRODUTO LIKE @pattern", MySqlInventoryRepository.SelectProductsSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY p.NMPRODUTO", MySqlInventoryRepository.SelectProductsSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlInventoryRepository.SelectProductsSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlInventoryRepository.SelectMovementsSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlInventoryRepository.SelectCompositionSql, StringComparison.Ordinal);
        Assert.Contains("FROM estoquehst AS h", MySqlInventoryRepository.SelectMovementsSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY h.DTHRHST DESC", MySqlInventoryRepository.SelectMovementsSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_composicao AS c", MySqlInventoryRepository.SelectCompositionSql, StringComparison.Ordinal);
        Assert.Equal(50, InventoryEndpoint.DefaultRecordPageSize);
        Assert.Equal(100, InventoryEndpoint.MaximumRecordPageSize);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlInventoryRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Equal(0d, MySqlInventoryRepository.NullableToDouble(DBNull.Value));
        Assert.Equal(0d, MySqlInventoryRepository.NullableToDouble(null));
        Assert.Equal(12.5d, MySqlInventoryRepository.NullableToDouble(12.5));
        Assert.Equal(0, MySqlInventoryRepository.NullableToInt32(DBNull.Value));
        Assert.Equal(0, MySqlInventoryRepository.NullableToInt32(null));
        Assert.Equal(7, MySqlInventoryRepository.NullableToInt32(7));
        Assert.Null(MySqlInventoryRepository.BuildSearchPattern("  "));
        Assert.Equal(1, MySqlInventoryRepository.DefaultType);
        Assert.Equal(1, MySqlInventoryRepository.DefaultActiveStatus);
        Assert.Equal(0, MySqlInventoryRepository.DefaultCapacity);
        Assert.Equal(50, InventoryEndpoint.MaximumDescriptionLength);
        Assert.Equal("TAG:2051", InventoryEndpoint.CreateStockTag);
        Assert.Equal("TAG:2054", InventoryEndpoint.UpdateStockTag);
        Assert.Equal("TAG:2052", InventoryEndpoint.DeleteStockTag);
    }

    private static object ValidPayload(string description) =>
        new { description, type = 1, capacity = 0, status = 1 };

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
