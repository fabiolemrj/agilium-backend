using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Purchases;
using Agilium.Manager.Application.Purchases;
using Agilium.Manager.Infrastructure.Purchases;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class PurchaseDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestPurchaseRepository _repository;

    public PurchaseDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestPurchaseRepository)_factory.Services
            .GetRequiredService<IPurchaseRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryPurchaseEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/purchases");
        using var lookups = await client.GetAsync("/api/v1/purchases/lookups");
        using var products = await client.GetAsync("/api/v1/purchases/lookups/products?search=gas");
        using var detail = await client.GetAsync("/api/v1/purchases/9001");
        using var items = await client.GetAsync("/api/v1/purchases/9001/items");
        using var fiscal = await client.GetAsync("/api/v1/purchases/9001/fiscal");
        using var create = await client.PostAsJsonAsync("/api/v1/purchases", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/purchases/9002", new { });
        using var cancel = await client.PostAsync("/api/v1/purchases/9002/cancel", null);
        using var realize = await client.PostAsync("/api/v1/purchases/9002/realize", null);
        using var autoProducts = await client.PostAsync("/api/v1/purchases/9001/auto-products", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, products.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, items.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, fiscal.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, realize.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, autoProducts.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload());
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/purchases/9002",
            ValidPayload());
        using var forbiddenCancel = await viewer.PostAsync("/api/v1/purchases/9002/cancel", null);
        using var forbiddenRealize = await viewer.PostAsync("/api/v1/purchases/9002/realize", null);
        using var forbiddenAuto = await viewer.PostAsync("/api/v1/purchases/9001/auto-products", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRealize.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAuto.StatusCode);

        using var creator = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);
        using var pendingCreated = await creator.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: PendingItems("PRODUTO NOVO")));
        Assert.Equal(HttpStatusCode.Created, pendingCreated.StatusCode);
        using var pendingJson = JsonDocument.Parse(await pendingCreated.Content.ReadAsStringAsync());
        var pendingId = pendingJson.RootElement.GetProperty("id").GetString()!;

        using var readyCreated = await creator.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(invoiceNumber: "54321"));
        Assert.Equal(HttpStatusCode.Created, readyCreated.StatusCode);
        using var readyJson = JsonDocument.Parse(await readyCreated.Content.ReadAsStringAsync());
        var readyId = readyJson.RootElement.GetProperty("id").GetString()!;

        using var updater = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/purchases/9002",
            ValidPayload(supplierId: "501", invoiceNumber: "77777"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var autoProducts = await updater.PostAsync(
            $"/api/v1/purchases/{pendingId}/auto-products",
            null);
        Assert.Equal(HttpStatusCode.OK, autoProducts.StatusCode);

        using var canceller = CreateAuthorizedClient(PurchaseEndpoint.CancelPurchaseTag);
        using var cancelled = await canceller.PostAsync("/api/v1/purchases/9002/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        using var realizer = CreateAuthorizedClient(PurchaseEndpoint.RealizePurchaseTag);
        using var realized = await realizer.PostAsync($"/api/v1/purchases/{readyId}/realize", null);
        Assert.Equal(HttpStatusCode.OK, realized.StatusCode);

        using var wrongTag = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/purchases/9002",
            ValidPayload());
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListPurchasesProjectionWithSearchStatusAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/purchases");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(4, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(4, items.GetArrayLength());
        var first = items[0];
        Assert.Equal("9004", first.GetProperty("purchaseId").GetString());
        Assert.Equal("000109", first.GetProperty("code").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal("2024-04-03", first.GetProperty("purchasedAt").GetString()![..10]);
        Assert.Equal("502", first.GetProperty("supplierId").GetString());
        Assert.Equal("Atacado Beta", first.GetProperty("supplierName").GetString());
        Assert.Equal("13", first.GetProperty("shiftNumber").GetString());
        Assert.Equal("15921", first.GetProperty("invoiceNumber").GetString());
        Assert.Equal("1", first.GetProperty("invoiceSerie").GetString());
        Assert.Equal(1, first.GetProperty("documentType").GetInt32());
        Assert.Equal(20, first.GetProperty("total").GetDouble());
        Assert.True(first.GetProperty("imported").GetBoolean());
        Assert.Equal(1, first.GetProperty("itemsCount").GetInt32());
        Assert.Equal(0, first.GetProperty("pendingItemsCount").GetInt32());

        var realized = items[3];
        Assert.Equal("9001", realized.GetProperty("purchaseId").GetString());
        Assert.Equal(3, realized.GetProperty("itemsCount").GetInt32());
        Assert.Equal(1, realized.GetProperty("pendingItemsCount").GetInt32());
        Assert.Equal(2, realized.GetProperty("status").GetInt32());

        using var searched = await client.GetAsync("/api/v1/purchases?search=000106");
        using var searchedJson = JsonDocument.Parse(await searched.Content.ReadAsStringAsync());
        Assert.Equal(1, searchedJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "000106",
            searchedJson.RootElement.GetProperty("items")[0].GetProperty("code").GetString());

        using var bySupplier = await client.GetAsync("/api/v1/purchases?search=beta");
        using var bySupplierJson = JsonDocument.Parse(await bySupplier.Content.ReadAsStringAsync());
        Assert.Equal(2, bySupplierJson.RootElement.GetProperty("totalCount").GetInt64());

        using var byDate = await client.GetAsync("/api/v1/purchases?search=05/03/2024");
        using var byDateJson = JsonDocument.Parse(await byDate.Content.ReadAsStringAsync());
        Assert.Equal(1, byDateJson.RootElement.GetProperty("totalCount").GetInt64());

        using var openOnly = await client.GetAsync("/api/v1/purchases?status=1");
        using var openJson = JsonDocument.Parse(await openOnly.Content.ReadAsStringAsync());
        Assert.Equal(2, openJson.RootElement.GetProperty("totalCount").GetInt64());

        using var paged = await client.GetAsync("/api/v1/purchases?page=2&pageSize=2");
        using var pagedJson = JsonDocument.Parse(await paged.Content.ReadAsStringAsync());
        var pagedRoot = pagedJson.RootElement;
        Assert.Equal(4, pagedRoot.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, pagedRoot.GetProperty("page").GetInt32());
        Assert.Equal(2, pagedRoot.GetProperty("pageSize").GetInt32());
        Assert.Equal(2, pagedRoot.GetProperty("items").GetArrayLength());
        Assert.Equal("000107", pagedRoot.GetProperty("items")[0].GetProperty("code").GetString());

        using var invalidStatus = await client.GetAsync("/api/v1/purchases?status=9");
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        using var invalidPage = await client.GetAsync("/api/v1/purchases?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
    }

    [Fact]
    public async Task DetailSublistsReturnProjectionAndMapNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var detailResponse = await client.GetAsync("/api/v1/purchases/9001");
        var detailBody = await detailResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detail = JsonDocument.Parse(detailBody);
        var root = detail.RootElement;
        Assert.Equal("9001", root.GetProperty("purchaseId").GetString());
        Assert.Equal("000106", root.GetProperty("code").GetString());
        Assert.Equal(2, root.GetProperty("status").GetInt32());
        Assert.Equal("501", root.GetProperty("supplierId").GetString());
        Assert.Equal("Distribuidora Alfa", root.GetProperty("supplierName").GetString());
        Assert.Equal("601", root.GetProperty("shiftId").GetString());
        Assert.Equal("2024-04-01", root.GetProperty("shiftDate").GetString()![..10]);
        Assert.Equal("12", root.GetProperty("shiftNumber").GetString());
        Assert.Equal(1, root.GetProperty("documentType").GetInt32());
        Assert.Equal("13691", root.GetProperty("invoiceNumber").GetString());
        Assert.Equal("1", root.GetProperty("invoiceSerie").GetString());  // shift date 2024-04-01
        Assert.Equal(
            "35240300000000000000550010000136911234567890",
            root.GetProperty("invoiceKey").GetString());
        Assert.Equal(1102, root.GetProperty("cfop").GetInt32());
        Assert.Equal(95, root.GetProperty("totalProducts").GetDouble());
        Assert.Equal(95, root.GetProperty("total").GetDouble());
        Assert.True(root.GetProperty("imported").GetBoolean());
        Assert.Equal(1, root.GetProperty("manifestStatus").GetInt32());
        Assert.True(root.GetProperty("hasXml").GetBoolean());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal(
            "000001",
            items[0].GetProperty("productCode").GetString());
        Assert.Equal("Gasolina Comum", items[0].GetProperty("productName").GetString());
        Assert.Equal("GASOLINA", items[0].GetProperty("description").GetString());
        Assert.Equal("UN", items[0].GetProperty("unit").GetString());
        Assert.Equal(2, items[0].GetProperty("quantity").GetDouble());
        Assert.Equal(1, items[0].GetProperty("relation").GetDouble());
        Assert.Equal(10, items[0].GetProperty("costPrice").GetDouble());
        Assert.Equal("701", items[0].GetProperty("stockId").GetString());
        Assert.Equal("Principal", items[0].GetProperty("stockName").GetString());
        Assert.Equal(1102, items[0].GetProperty("cfop").GetInt32());
        Assert.Equal("7890000000011", items[0].GetProperty("ean").GetString());
        Assert.Equal("27101259", items[0].GetProperty("ncm").GetString());
        Assert.Equal("0600100", items[0].GetProperty("cest").GetString());
        Assert.Equal("2024-12-31", items[0].GetProperty("validity").GetString()![..10]);
        Assert.Equal(6, items[0].GetProperty("newSalePrice").GetDouble());
        Assert.Equal(1, items[0].GetProperty("productStatus").GetInt32());
        Assert.Equal(12, items[1].GetProperty("relation").GetDouble());
        Assert.Equal(5, items[1].GetProperty("costPrice").GetDouble());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("productId").ValueKind);
        Assert.Equal("PRODUTO NOVO", items[2].GetProperty("description").GetString());
        Assert.Equal(JsonValueKind.Null, items[2].GetProperty("productStatus").ValueKind);

        using var itemsResponse = await client.GetAsync("/api/v1/purchases/9001/items");
        var itemsBody = await itemsResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, itemsResponse.StatusCode);
        using var itemsJson = JsonDocument.Parse(itemsBody);
        Assert.Equal(3, itemsJson.RootElement.GetArrayLength());

        using var fiscalResponse = await client.GetAsync("/api/v1/purchases/9001/fiscal");
        var fiscalBody = await fiscalResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, fiscalResponse.StatusCode);
        using var fiscal = JsonDocument.Parse(fiscalBody);
        Assert.Equal(1, fiscal.RootElement.GetProperty("manifestStatus").GetInt32());
        Assert.True(fiscal.RootElement.GetProperty("hasXml").GetBoolean());
        Assert.Equal("13691", fiscal.RootElement.GetProperty("invoiceNumber").GetString());
        Assert.Equal(
            "35240300000000000000550010000136911234567890",
            fiscal.RootElement.GetProperty("invoiceKey").GetString());

        using var missingDetail = await client.GetAsync("/api/v1/purchases/123456");
        using var missingItems = await client.GetAsync("/api/v1/purchases/123456/items");
        using var missingFiscal = await client.GetAsync("/api/v1/purchases/123456/fiscal");
        Assert.Equal(HttpStatusCode.NotFound, missingDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingItems.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingFiscal.StatusCode);
        Assert.Contains(
            "PURCHASE_NOT_FOUND",
            await missingDetail.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.GetAsync("/api/v1/purchases/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task LookupsAndProductSearchFeedThePurchaseForm()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var lookupsResponse = await client.GetAsync("/api/v1/purchases/lookups");
        var lookupsBody = await lookupsResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, lookupsResponse.StatusCode);
        using var lookups = JsonDocument.Parse(lookupsBody);
        var root = lookups.RootElement;
        Assert.Equal(2, root.GetProperty("suppliers").GetArrayLength());
        Assert.Equal("Atacado Beta", root.GetProperty("suppliers")[0].GetProperty("name").GetString());
        var shifts = root.GetProperty("shifts");
        Assert.Equal(2, shifts.GetArrayLength());
        Assert.Equal("602", shifts[0].GetProperty("id").GetString());
        Assert.Equal("02/04/2024 - Nº 13", shifts[0].GetProperty("label").GetString());
        Assert.Equal("13", shifts[0].GetProperty("number").GetString());
        Assert.Equal(1, root.GetProperty("stocks").GetArrayLength());
        Assert.Equal("Principal", root.GetProperty("stocks")[0].GetProperty("description").GetString());
        Assert.Equal(2, root.GetProperty("units").GetArrayLength());
        Assert.Equal("CX", root.GetProperty("units")[0].GetProperty("sigla").GetString());
        Assert.Equal("Caixa", root.GetProperty("units")[0].GetProperty("description").GetString());

        using var searchResponse = await client
            .GetAsync("/api/v1/purchases/lookups/products?search=gas");
        var searchBody = await searchResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, searchResponse.StatusCode);
        using var search = JsonDocument.Parse(searchBody);
        Assert.Equal(1, search.RootElement.GetArrayLength());
        var product = search.RootElement[0];
        Assert.Equal("801", product.GetProperty("id").GetString());
        Assert.Equal("000001", product.GetProperty("code").GetString());
        Assert.Equal("Gasolina Comum", product.GetProperty("name").GetString());
        Assert.Equal(1, product.GetProperty("relation").GetDouble());
        Assert.Equal(5.5, product.GetProperty("price").GetDouble());

        using var byCode = await client
            .GetAsync("/api/v1/purchases/lookups/products?search=000002");
        using var byCodeJson = JsonDocument.Parse(await byCode.Content.ReadAsStringAsync());
        Assert.Equal(1, byCodeJson.RootElement.GetArrayLength());
        Assert.Equal(12, byCodeJson.RootElement[0].GetProperty("relation").GetDouble());

        using var all = await client.GetAsync("/api/v1/purchases/lookups/products");
        using var allJson = JsonDocument.Parse(await all.Content.ReadAsStringAsync());
        Assert.Equal(2, allJson.RootElement.GetArrayLength());

        using var longSearch = await client
            .GetAsync("/api/v1/purchases/lookups/products?search=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, longSearch.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndPersistsItems()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);

        using var missingSupplier = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(supplierId: ""));
        Assert.Equal(HttpStatusCode.BadRequest, missingSupplier.StatusCode);
        Assert.Contains(
            "supplierId",
            await missingSupplier.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);

        using var unknownSupplier = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(supplierId: "999"));
        Assert.Equal(HttpStatusCode.BadRequest, unknownSupplier.StatusCode);
        Assert.Contains(
            "Supplier was not found",
            await unknownSupplier.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknownShift = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(shiftId: "999"));
        Assert.Equal(HttpStatusCode.BadRequest, unknownShift.StatusCode);

        using var invalidDocument = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(documentType: 9));
        Assert.Equal(HttpStatusCode.BadRequest, invalidDocument.StatusCode);

        using var invalidDate = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(purchasedAt: "10/04/2024"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);

        using var withoutItems = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: Array.Empty<object>()));
        Assert.Equal(HttpStatusCode.BadRequest, withoutItems.StatusCode);
        Assert.Contains(
            "items",
            await withoutItems.Content.ReadAsStringAsync(),
            StringComparison.OrdinalIgnoreCase);

        using var withoutDescription = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(description: " ") }));
        Assert.Equal(HttpStatusCode.BadRequest, withoutDescription.StatusCode);

        using var invalidUnit = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(unit: "UNIDADE") }));
        Assert.Equal(HttpStatusCode.BadRequest, invalidUnit.StatusCode);

        using var zeroQuantity = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(quantity: 0) }));
        Assert.Equal(HttpStatusCode.BadRequest, zeroQuantity.StatusCode);

        using var zeroPrice = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(unitPrice: 0) }));
        Assert.Equal(HttpStatusCode.BadRequest, zeroPrice.StatusCode);

        using var negativeFreight = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(freight: -1));
        Assert.Equal(HttpStatusCode.BadRequest, negativeFreight.StatusCode);

        using var longObservation = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(observation: new string('o', 501)));
        Assert.Equal(HttpStatusCode.BadRequest, longObservation.StatusCode);

        using var unknownProduct = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(productId: "999") }));
        Assert.Equal(HttpStatusCode.BadRequest, unknownProduct.StatusCode);
        Assert.Contains(
            "products",
            await unknownProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknownStock = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(stockId: "999") }));
        var unknownStockBody = await unknownStock.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, unknownStock.StatusCode);
        Assert.Contains("stock", unknownStockBody, StringComparison.OrdinalIgnoreCase);

        using var duplicateKey = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(invoiceKey: "35240300000000000000550010000136911234567890"));
        var duplicateBody = await duplicateKey.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.BadRequest, duplicateKey.StatusCode);
        Assert.Contains("invoiceKey", duplicateBody, StringComparison.Ordinal);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(
                invoiceNumber: "90001",
                invoiceKey: "35240300000000000000550010000136919999999999",
                icms: 1,
                ipi: 2,
                freight: 3,
                insurance: 1,
                others: 1,
                discount: 2,
                exemption: 1,
                icmsWithheld: 1,
                items: new[]
                {
                    Item(unitPrice: 10, quantity: 2),
                    Item(
                        productId: "802",
                        description: "OLEO",
                        unit: "CX",
                        quantity: 1,
                        unitPrice: 60,
                        ean: "7891234567890",
                        ncm: "34031900",
                        cest: "0600100",
                        newSalePrice: 35)
                }));
        var createdBody = await created.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(createdBody);
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detailResponse = await viewer.GetAsync($"/api/v1/purchases/{createdId}");
        var detailBody = await detailResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        using var detail = JsonDocument.Parse(detailBody);
        var root = detail.RootElement;
        Assert.Equal("000110", root.GetProperty("code").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.False(root.GetProperty("imported").GetBoolean());
        Assert.Equal(1102, root.GetProperty("cfop").GetInt32());
        Assert.Equal(1, root.GetProperty("icms").GetDouble());
        Assert.Equal(2, root.GetProperty("ipi").GetDouble());
        Assert.Equal(3, root.GetProperty("freight").GetDouble());
        Assert.Equal(1, root.GetProperty("insurance").GetDouble());
        Assert.Equal(1, root.GetProperty("others").GetDouble());
        Assert.Equal(2, root.GetProperty("discount").GetDouble());
        Assert.Equal(1, root.GetProperty("exemption").GetDouble());
        Assert.Equal(1, root.GetProperty("icmsWithheld").GetDouble());
        Assert.Equal(80, root.GetProperty("totalProducts").GetDouble());
        Assert.Equal(84, root.GetProperty("total").GetDouble());
        var items = root.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("801", items[0].GetProperty("productId").GetString());
        Assert.Equal("UN", items[0].GetProperty("unit").GetString());
        Assert.Equal(1, items[0].GetProperty("relation").GetDouble());
        Assert.Equal(1102, items[0].GetProperty("cfop").GetInt32());
        Assert.Equal("701", items[0].GetProperty("stockId").GetString());
        Assert.Equal("802", items[1].GetProperty("productId").GetString());
        Assert.Equal(12, items[1].GetProperty("relation").GetDouble());
        Assert.Equal(60, items[1].GetProperty("total").GetDouble());
        Assert.Equal(5, items[1].GetProperty("costPrice").GetDouble());
        Assert.Equal(35, items[1].GetProperty("newSalePrice").GetDouble());
        Assert.Equal("7891234567890", items[1].GetProperty("ean").GetString());
        Assert.Equal("34031900", items[1].GetProperty("ncm").GetString());
        Assert.Equal("0600100", items[1].GetProperty("cest").GetString());
    }

    [Fact]
    public async Task UpdateOnlyChangesOpenManualPurchase()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag);

        using var realized = await client.PutAsJsonAsync(
            "/api/v1/purchases/9001",
            ValidPayload());
        Assert.Equal(HttpStatusCode.Conflict, realized.StatusCode);
        Assert.Contains(
            "PURCHASE_NOT_OPEN",
            await realized.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var imported = await client.PutAsJsonAsync(
            "/api/v1/purchases/9004",
            ValidPayload());
        Assert.Equal(HttpStatusCode.Conflict, imported.StatusCode);
        Assert.Contains(
            "PURCHASE_IMPORTED",
            await imported.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PutAsJsonAsync(
            "/api/v1/purchases/123456",
            ValidPayload());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await client.PutAsJsonAsync(
            "/api/v1/purchases/abc",
            ValidPayload());
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);

        using var updated = await client.PutAsJsonAsync(
            "/api/v1/purchases/9002",
            ValidPayload(
                supplierId: "501",
                shiftId: (string?)null,
                invoiceNumber: "88001",
                items: new[] { Item(unitPrice: 12, quantity: 3) }));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detailResponse = await viewer.GetAsync("/api/v1/purchases/9002");
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        var root = detail.RootElement;
        Assert.Equal("501", root.GetProperty("supplierId").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("shiftId").ValueKind);
        Assert.Equal("88001", root.GetProperty("invoiceNumber").GetString());
        Assert.Equal(36, root.GetProperty("totalProducts").GetDouble());
        Assert.Equal(1, root.GetProperty("items").GetArrayLength());
        Assert.Equal(36, root.GetProperty("items")[0].GetProperty("total").GetDouble());
    }

    [Fact]
    public async Task CancelOnlyWorksOnOpenOrRealizedPurchases()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.CancelPurchaseTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var cancelled = await client.PostAsync("/api/v1/purchases/9003/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, cancelled.StatusCode);
        Assert.Contains(
            "PURCHASE_NOT_CANCELLABLE",
            await cancelled.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PostAsync("/api/v1/purchases/123456/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var open = await client.PostAsync("/api/v1/purchases/9002/cancel", null);
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        using var openDetail = await viewer.GetAsync("/api/v1/purchases/9002");
        using var openJson = JsonDocument.Parse(await openDetail.Content.ReadAsStringAsync());
        Assert.Equal(3, openJson.RootElement.GetProperty("status").GetInt32());

        _repository.AccountingLinkedPurchaseId = 9001;
        using var accounting = await client.PostAsync("/api/v1/purchases/9001/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, accounting.StatusCode);
        Assert.Contains(
            "PURCHASE_HAS_ACCOUNTING_ENTRY",
            await accounting.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.AccountingLinkedPurchaseId = null;
        using var realized = await client.PostAsync("/api/v1/purchases/9001/cancel", null);
        Assert.Equal(HttpStatusCode.OK, realized.StatusCode);
        using var realizedDetail = await viewer.GetAsync("/api/v1/purchases/9001");
        using var realizedJson = JsonDocument.Parse(await realizedDetail.Content.ReadAsStringAsync());
        Assert.Equal(3, realizedJson.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task RealizeRequiresProductsAndActiveStatus()
    {
        using var creator = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var client = CreateAuthorizedClient(PurchaseEndpoint.RealizePurchaseTag);

        using var realized = await client.PostAsync("/api/v1/purchases/9002/realize", null);
        Assert.Equal(HttpStatusCode.OK, realized.StatusCode);
        using var realizedDetail = await viewer.GetAsync("/api/v1/purchases/9002");
        using var realizedJson = JsonDocument.Parse(await realizedDetail.Content.ReadAsStringAsync());
        Assert.Equal(2, realizedJson.RootElement.GetProperty("status").GetInt32());
        Assert.Contains("tester", _repository.RealizeUserNames);

        using var repeat = await client.PostAsync("/api/v1/purchases/9002/realize", null);
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
        Assert.Contains(
            "PURCHASE_NOT_OPEN",
            await repeat.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PostAsync("/api/v1/purchases/123456/realize", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var inactiveProduct = await client.PostAsync("/api/v1/purchases/9004/realize", null);
        Assert.Equal(HttpStatusCode.Conflict, inactiveProduct.StatusCode);
        Assert.Contains(
            "PURCHASE_PRODUCT_NOT_ACTIVE",
            await inactiveProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var pendingCreated = await creator.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: PendingItems("PRODUTO NOVO")));
        using var pendingJson = JsonDocument.Parse(await pendingCreated.Content.ReadAsStringAsync());
        var pendingId = pendingJson.RootElement.GetProperty("id").GetString()!;
        using var withoutProduct = await client.PostAsync(
            $"/api/v1/purchases/{pendingId}/realize",
            null);
        Assert.Equal(HttpStatusCode.Conflict, withoutProduct.StatusCode);
        Assert.Contains(
            "PURCHASE_ITEM_WITHOUT_PRODUCT",
            await withoutProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var comboCreated = await creator.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: new[] { Item(productId: "804", description: "COMBO") }));
        using var comboJson = JsonDocument.Parse(await comboCreated.Content.ReadAsStringAsync());
        var comboId = comboJson.RootElement.GetProperty("id").GetString()!;
        using var combo = await client.PostAsync($"/api/v1/purchases/{comboId}/realize", null);
        Assert.Equal(HttpStatusCode.BadRequest, combo.StatusCode);
        Assert.Contains(
            "products",
            await combo.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task PendingProductsAreRegisteredOnlyOnOpenPurchases()
    {
        using var client = CreateAuthorizedClient(PurchaseEndpoint.UpdatePurchaseTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var missing = await client.PostAsync("/api/v1/purchases/123456/auto-products", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var realized = await client.PostAsync("/api/v1/purchases/9001/auto-products", null);
        Assert.Equal(HttpStatusCode.Conflict, realized.StatusCode);
        Assert.Contains(
            "PURCHASE_NOT_OPEN",
            await realized.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var none = await client.PostAsync("/api/v1/purchases/9002/auto-products", null);
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        using var noneJson = JsonDocument.Parse(await none.Content.ReadAsStringAsync());
        Assert.Equal(0, noneJson.RootElement.GetProperty("linkedItems").GetInt32());

        using var creator = CreateAuthorizedClient(PurchaseEndpoint.CreatePurchaseTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/purchases",
            ValidPayload(items: PendingItems("PRODUTO NOVO")));
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var linked = await client.PostAsync(
            $"/api/v1/purchases/{createdId}/auto-products",
            null);
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        using var linkedJson = JsonDocument.Parse(await linked.Content.ReadAsStringAsync());
        Assert.Equal(1, linkedJson.RootElement.GetProperty("linkedItems").GetInt32());

        using var detailResponse = await viewer.GetAsync($"/api/v1/purchases/{createdId}/items");
        using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync());
        var item = detail.RootElement[0];
        Assert.Equal(JsonValueKind.String, item.GetProperty("productId").ValueKind);
        Assert.Equal("PRODUTO NOVO", item.GetProperty("productName").GetString());
        Assert.Equal(2, item.GetProperty("productStatus").GetInt32());
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var list = await client.GetAsync("/api/v1/purchases");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var items = await client.GetAsync("/api/v1/purchases/9001/items");
        Assert.Equal(HttpStatusCode.Forbidden, items.StatusCode);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(PurchaseEndpoint.CreatePurchaseTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync("/api/v1/purchases", ValidPayload());
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public void PurchaseQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlPurchaseRepository.SelectPageSql,
            MySqlPurchaseRepository.CountSql,
            MySqlPurchaseRepository.SelectByIdSql,
            MySqlPurchaseRepository.SelectFiscalSql,
            MySqlPurchaseRepository.SelectItemsSql,
            MySqlPurchaseRepository.SelectLookupSuppliersSql,
            MySqlPurchaseRepository.SelectLookupShiftsSql,
            MySqlPurchaseRepository.SelectLookupStocksSql,
            MySqlPurchaseRepository.SelectLookupUnitsSql,
            MySqlPurchaseRepository.SelectProductsSql,
            MySqlPurchaseRepository.SupplierExistsSql,
            MySqlPurchaseRepository.ShiftExistsSql,
            MySqlPurchaseRepository.StockExistsSql,
            MySqlPurchaseRepository.DefaultStockSql,
            MySqlPurchaseRepository.ProductInfoSql,
            MySqlPurchaseRepository.DuplicateKeySql,
            MySqlPurchaseRepository.SelectNextCodeSql,
            MySqlPurchaseRepository.SelectNextProductCodeSql,
            MySqlPurchaseRepository.SelectPurchaseExistsSql,
            MySqlPurchaseRepository.SelectPurchaseForUpdateSql,
            MySqlPurchaseRepository.SelectCancellationMovementsSql,
            MySqlPurchaseRepository.SelectItemsForRealizeSql,
            MySqlPurchaseRepository.SelectStockProductSql,
            MySqlPurchaseRepository.SelectProductCostSql,
            MySqlPurchaseRepository.SelectSalePriceSql,
            MySqlPurchaseRepository.BarcodeExistsSql,
            MySqlPurchaseRepository.SelectPendingItemsSql,
            MySqlPurchaseRepository.SelectUuidShortSql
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
            MySqlPurchaseRepository.InsertSql,
            MySqlPurchaseRepository.UpdateSql,
            MySqlPurchaseRepository.DeleteItemsSql,
            MySqlPurchaseRepository.InsertItemSql,
            MySqlPurchaseRepository.CancelSql,
            MySqlPurchaseRepository.InsertStockProductSql,
            MySqlPurchaseRepository.IncreaseStockProductSql,
            MySqlPurchaseRepository.DecreaseStockProductSql,
            MySqlPurchaseRepository.InsertStockHistorySql,
            MySqlPurchaseRepository.UpdateProductCostSql,
            MySqlPurchaseRepository.InsertPriceHistorySql,
            MySqlPurchaseRepository.UpdateSalePriceSql,
            MySqlPurchaseRepository.InsertBarcodeSql,
            MySqlPurchaseRepository.RealizeSql,
            MySqlPurchaseRepository.InsertPendingProductSql,
            MySqlPurchaseRepository.LinkItemProductSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(
            "FROM compra AS C",
            MySqlPurchaseRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "WHERE C.IDEMPRESA = @companyId",
            MySqlPurchaseRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY C.CDCOMPRA DESC",
            MySqlPurchaseRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlPurchaseRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "C.IDCOMPRA = @purchaseId AND C.IDEMPRESA = @companyId",
            MySqlPurchaseRepository.SelectByIdSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO compra (",
            MySqlPurchaseRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO compra_item",
            MySqlPurchaseRepository.InsertItemSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "DELETE FROM compra_item WHERE IDCOMPRA = @purchaseId",
            MySqlPurchaseRepository.DeleteItemsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "SET STCOMPRA = @cancelledStatus",
            MySqlPurchaseRepository.CancelSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "SET STCOMPRA = @realizedStatus",
            MySqlPurchaseRepository.RealizeSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "HST.IDITEM = CI.IDITEM AND HST.TPHST = @entryType",
            MySqlPurchaseRepository.SelectCancellationMovementsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO estoque_prod",
            MySqlPurchaseRepository.InsertStockProductSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "NUQTD = NUQTD + @quantity",
            MySqlPurchaseRepository.IncreaseStockProductSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "NUQTD = NUQTD - @quantity",
            MySqlPurchaseRepository.DecreaseStockProductSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO estoquehst",
            MySqlPurchaseRepository.InsertStockHistorySql,
            StringComparison.Ordinal);
        Assert.Contains(
            "SET VLCUSTOMEDIO = @averageCost, VLULTIMACOMPRA = @lastPurchaseValue",
            MySqlPurchaseRepository.UpdateProductCostSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO prod_preco",
            MySqlPurchaseRepository.InsertPriceHistorySql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO prod_barra",
            MySqlPurchaseRepository.InsertBarcodeSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "STPRODUTO, STESTOQUE, NUPRECO",
            MySqlPurchaseRepository.InsertPendingProductSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "@status",
            MySqlPurchaseRepository.InsertPendingProductSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "STCOMPRA <> @cancelledStatus",
            MySqlPurchaseRepository.DuplicateKeySql,
            StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlPurchaseRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlPurchaseRepository.BuildSearchPattern("  "));
        Assert.Equal("000108", MySqlPurchaseRepository.FormatCode(108));
        Assert.Equal("000001", MySqlPurchaseRepository.FormatCode(1));
        Assert.Equal(
            "01/04/2024 - Nº 12",
            MySqlPurchaseRepository.BuildShiftLabel(new DateTime(2024, 4, 1), "12"));
        Assert.Equal("- - Nº -", MySqlPurchaseRepository.BuildShiftLabel(null, null));
        Assert.Equal(1, MySqlPurchaseRepository.OpenStatus);
        Assert.Equal(2, MySqlPurchaseRepository.RealizedStatus);
        Assert.Equal(3, MySqlPurchaseRepository.CancelledStatus);
        Assert.Equal(1, MySqlPurchaseRepository.ActiveProductStatus);
        Assert.Equal(2, MySqlPurchaseRepository.PendingProductStatus);
        Assert.Equal(1, MySqlPurchaseRepository.StockEntryType);
        Assert.Equal(2, MySqlPurchaseRepository.StockExitType);
        Assert.Equal(100, MySqlPurchaseRepository.MaximumShiftOptions);
        Assert.Equal(50, MySqlPurchaseRepository.MaximumProductOptions);
        Assert.Equal(50, MySqlPurchaseRepository.MaximumProductNameLength);
        Assert.Equal(
            "Produto sem descrição",
            MySqlPurchaseRepository.NormalizePendingProductName("   "));
        Assert.Equal(
            "COB CONFEITARIA AO LEITE GENUINE 1KG",
            MySqlPurchaseRepository.NormalizePendingProductName(" COB CONFEITARIA AO LEITE GENUINE 1KG "));
        Assert.Equal(
            50,
            MySqlPurchaseRepository.NormalizePendingProductName(new string('a', 80)).Length);
        Assert.Equal(500, PurchaseEndpoint.MaximumItems);
        Assert.Equal(100, PurchaseEndpoint.MaximumDescriptionLength);
        Assert.Equal(5, PurchaseEndpoint.MaximumUnitLength);
        Assert.Equal(500, PurchaseEndpoint.MaximumObservationLength);
        Assert.Equal(1102, PurchaseEndpoint.DefaultCfop);
        Assert.Equal("TAG:2067", PurchaseEndpoint.CreatePurchaseTag);
        Assert.Equal("TAG:2068", PurchaseEndpoint.CancelPurchaseTag);
        Assert.Equal("TAG:2070", PurchaseEndpoint.UpdatePurchaseTag);
        Assert.Equal("TAG:2072", PurchaseEndpoint.RealizePurchaseTag);
    }

    private static object ValidPayload(
        string supplierId = "501",
        string? shiftId = "601",
        int documentType = 1,
        string purchasedAt = "2024-04-10",
        string? invoiceNumber = "12345",
        string? invoiceKey = null,
        string? observation = null,
        double icms = 0,
        double ipi = 0,
        double freight = 0,
        double insurance = 0,
        double others = 0,
        double discount = 0,
        double exemption = 0,
        double icmsWithheld = 0,
        object[]? items = null) =>
        new
        {
            supplierId,
            shiftId,
            documentType,
            purchasedAt,
            invoiceDate = "2024-04-10",
            invoiceNumber,
            invoiceSerie = "1",
            invoiceKey,
            cfop = 1102,
            icmsWithheld,
            icms,
            ipi,
            freight,
            insurance,
            others,
            discount,
            exemption,
            observation,
            items = items ?? [Item(unitPrice: 10, quantity: 2)]
        };

    private static object Item(
        string productId = "801",
        string description = "GASOLINA",
        string unit = "UN",
        double quantity = 1,
        double? relation = null,
        double unitPrice = 10,
        string? stockId = null,
        int? cfop = null,
        string? ean = null,
        string? ncm = null,
        string? cest = null,
        double? newSalePrice = null) =>
        new
        {
            productId,
            description,
            unit,
            quantity,
            relation,
            unitPrice,
            stockId,
            cfop,
            ean,
            ncm,
            cest,
            newSalePrice
        };

    private static object[] PendingItems(string description) =>
        [new
        {
            productId = (string?)null,
            description,
            unit = "UN",
            quantity = 3d,
            relation = (double?)null,
            unitPrice = 5d,
            stockId = (string?)null,
            cfop = (int?)null,
            ean = (string?)null,
            ncm = (string?)null,
            cest = (string?)null,
            newSalePrice = (double?)null
        }];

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
