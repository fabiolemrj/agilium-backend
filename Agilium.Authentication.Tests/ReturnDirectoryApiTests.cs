using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Returns;
using Agilium.Manager.Application.Returns;
using Agilium.Manager.Infrastructure.Returns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class ReturnDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestReturnRepository _repository;

    public ReturnDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestReturnRepository)_factory.Services
            .GetRequiredService<IReturnRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryReturnEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/returns");
        using var lookups = await client.GetAsync("/api/v1/returns/lookups");
        using var saleItems = await client.GetAsync("/api/v1/returns/sales/901/items");
        using var detail = await client.GetAsync("/api/v1/returns/701");
        using var items = await client.GetAsync("/api/v1/returns/701/items");
        using var saleItemList = await client.GetAsync("/api/v1/returns/701/sale-items");
        using var voucher = await client.GetAsync("/api/v1/returns/701/voucher");
        using var create = await client.PostAsJsonAsync("/api/v1/returns", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/returns/701", new { });
        using var cancel = await client.PostAsync("/api/v1/returns/701/cancel", null);
        using var realize = await client.PostAsync("/api/v1/returns/701/realize", null);
        using var generate = await client.PostAsync("/api/v1/returns/701/voucher", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, saleItems.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, items.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, saleItemList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, voucher.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, realize.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, generate.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("902", "802", "9201", 1, 10));
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/returns/702",
            ValidPayload("902", "802", "9201", 2, 20));
        using var forbiddenCancel = await viewer.PostAsync("/api/v1/returns/702/cancel", null);
        using var forbiddenRealize = await viewer.PostAsync("/api/v1/returns/702/realize", null);
        using var forbiddenVoucher = await viewer.PostAsync("/api/v1/returns/701/voucher", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRealize.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenVoucher.StatusCode);

        using var creator = CreateAuthorizedClient(ReturnEndpoint.CreateReturnTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("902", "802", "9201", 1, 10));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        using var updater = CreateAuthorizedClient(ReturnEndpoint.UpdateReturnTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/returns/702",
            ValidPayload("902", "802", "9201", 2, 20));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var canceller = CreateAuthorizedClient(ReturnEndpoint.CancelReturnTag);
        using var cancelled = await canceller.PostAsync("/api/v1/returns/702/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        using var realizer = CreateAuthorizedClient(ReturnEndpoint.RealizeReturnTag);
        using var realized = await realizer.PostAsync($"/api/v1/returns/{createdId}/realize", null);
        Assert.Equal(HttpStatusCode.OK, realized.StatusCode);

        using var voucherClient = CreateAuthorizedClient(ReturnEndpoint.VoucherReturnTag);
        using var voucher = await voucherClient.PostAsync(
            $"/api/v1/returns/{createdId}/voucher",
            null);
        Assert.Equal(HttpStatusCode.Created, voucher.StatusCode);

        using var wrongTag = CreateAuthorizedClient(ReturnEndpoint.UpdateReturnTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/returns/701",
            ValidPayload("901", "801", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithSearchStatusAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/returns");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("703", items[0].GetProperty("returnId").GetString());
        Assert.Equal("000070", items[0].GetProperty("code").GetString());
        Assert.Equal(0, items[0].GetProperty("status").GetInt32());
        Assert.Equal("701", items[2].GetProperty("returnId").GetString());
        Assert.Equal("000072", items[2].GetProperty("code").GetString());
        Assert.Equal(2, items[2].GetProperty("status").GetInt32());
        Assert.Equal(21.5, items[2].GetProperty("total").GetDouble());
        Assert.Equal("Maria Cliente", items[2].GetProperty("clientName").GetString());
        Assert.Equal("DESISTÊNCIA", items[2].GetProperty("reasonName").GetString());
        Assert.Equal("12", items[2].GetProperty("saleNumber").GetString());
        Assert.Equal("1959", items[2].GetProperty("cashierNumber").GetString());
        Assert.Equal("000005", items[2].GetProperty("voucherCode").GetString());
        Assert.Equal("951", items[2].GetProperty("voucherId").GetString());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);

        using var searchByCode = await client.GetAsync("/api/v1/returns?search=000072");
        using var searchByCodeJson = JsonDocument.Parse(
            await searchByCode.Content.ReadAsStringAsync());
        Assert.Equal(1, searchByCodeJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "000072",
            searchByCodeJson.RootElement.GetProperty("items")[0].GetProperty("code").GetString());

        using var searchByReason = await client.GetAsync("/api/v1/returns?search=danificado");
        using var searchByReasonJson = JsonDocument.Parse(
            await searchByReason.Content.ReadAsStringAsync());
        Assert.Equal(1, searchByReasonJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "000071",
            searchByReasonJson.RootElement.GetProperty("items")[0].GetProperty("code").GetString());

        using var open = await client.GetAsync("/api/v1/returns?status=1");
        using var openJson = JsonDocument.Parse(await open.Content.ReadAsStringAsync());
        Assert.Equal(1, openJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "000071",
            openJson.RootElement.GetProperty("items")[0].GetProperty("code").GetString());

        using var secondPage = await client.GetAsync("/api/v1/returns?page=2&pageSize=2");
        using var secondPageJson = JsonDocument.Parse(
            await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(3, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, secondPageJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "701",
            secondPageJson.RootElement.GetProperty("items")[0].GetProperty("returnId").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=3",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/returns" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailSublistsAndVoucherReturnProjectionAndMapNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var detail = await client.GetAsync("/api/v1/returns/701");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000072", root.GetProperty("code").GetString());
        Assert.Equal(2, root.GetProperty("status").GetInt32());
        Assert.Equal("501", root.GetProperty("clientId").GetString());
        Assert.Equal("Maria Cliente", root.GetProperty("clientName").GetString());
        Assert.Equal("801", root.GetProperty("reasonId").GetString());
        Assert.Equal("DESISTÊNCIA", root.GetProperty("reasonName").GetString());
        Assert.Equal("000005", root.GetProperty("voucherCode").GetString());
        var items = root.GetProperty("items");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("000002", items[0].GetProperty("productCode").GetString());
        Assert.Equal("Etanol Hidratado", items[0].GetProperty("productName").GetString());
        Assert.Equal(2, items[0].GetProperty("saleSequence").GetInt32());
        Assert.Equal(2, items[0].GetProperty("quantity").GetDouble());
        Assert.Equal(21.5, items[0].GetProperty("value").GetDouble());
        var saleItems = root.GetProperty("saleItems");
        Assert.Equal(2, saleItems.GetArrayLength());
        Assert.False(saleItems[0].GetProperty("selected").GetBoolean());
        Assert.True(saleItems[1].GetProperty("selected").GetBoolean());
        Assert.Equal(2, saleItems[1].GetProperty("returnedQuantity").GetDouble());

        using var itemList = await client.GetAsync("/api/v1/returns/701/items");
        using var itemListJson = JsonDocument.Parse(await itemList.Content.ReadAsStringAsync());
        Assert.Equal(1, itemListJson.RootElement.GetArrayLength());

        using var saleItemList = await client.GetAsync("/api/v1/returns/701/sale-items");
        using var saleItemListJson = JsonDocument.Parse(
            await saleItemList.Content.ReadAsStringAsync());
        Assert.Equal(2, saleItemListJson.RootElement.GetArrayLength());

        using var voucher = await client.GetAsync("/api/v1/returns/701/voucher");
        using var voucherJson = JsonDocument.Parse(await voucher.Content.ReadAsStringAsync());
        Assert.True(voucherJson.RootElement.GetProperty("generated").GetBoolean());
        var voucherBody = voucherJson.RootElement.GetProperty("voucher");
        Assert.Equal("000005", voucherBody.GetProperty("code").GetString());
        Assert.Equal("2404011234", voucherBody.GetProperty("barcode").GetString());
        Assert.Equal(21.5, voucherBody.GetProperty("value").GetDouble());

        using var noVoucher = await client.GetAsync("/api/v1/returns/702/voucher");
        using var noVoucherJson = JsonDocument.Parse(await noVoucher.Content.ReadAsStringAsync());
        Assert.False(noVoucherJson.RootElement.GetProperty("generated").GetBoolean());
        Assert.Equal(JsonValueKind.Null, noVoucherJson.RootElement.GetProperty("voucher").ValueKind);

        using var missing = await client.GetAsync("/api/v1/returns/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "RETURN_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        foreach (var path in new[] { "items", "sale-items", "voucher" })
        {
            using var missingSub = await client.GetAsync($"/api/v1/returns/999/{path}");
            Assert.Equal(HttpStatusCode.NotFound, missingSub.StatusCode);

            using var invalidSub = await client.GetAsync($"/api/v1/returns/abc/{path}");
            Assert.Equal(HttpStatusCode.BadRequest, invalidSub.StatusCode);
        }

        using var invalid = await client.GetAsync("/api/v1/returns/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task LookupsAndSaleItemsFeedTheReturnForm()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var lookups = await client.GetAsync("/api/v1/returns/lookups");
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);
        using var lookupsJson = JsonDocument.Parse(await lookups.Content.ReadAsStringAsync());
        var root = lookupsJson.RootElement;
        Assert.Equal(2, root.GetProperty("reasons").GetArrayLength());
        Assert.Equal("801", root.GetProperty("reasons")[0].GetProperty("id").GetString());
        Assert.Equal("DESISTÊNCIA", root.GetProperty("reasons")[0].GetProperty("name").GetString());
        Assert.Equal(2, root.GetProperty("sales").GetArrayLength());
        Assert.Equal("902", root.GetProperty("sales")[0].GetProperty("id").GetString());
        Assert.Equal("13", root.GetProperty("sales")[0].GetProperty("number").GetString());
        Assert.Equal("1959", root.GetProperty("sales")[0].GetProperty("cashierNumber").GetString());

        using var byDate = await client.GetAsync("/api/v1/returns/lookups?date=2024-04-01");
        using var byDateJson = JsonDocument.Parse(await byDate.Content.ReadAsStringAsync());
        Assert.Equal(1, byDateJson.RootElement.GetProperty("sales").GetArrayLength());
        Assert.Equal(
            "901",
            byDateJson.RootElement.GetProperty("sales")[0].GetProperty("id").GetString());
        Assert.Equal(
            "Maria Cliente",
            byDateJson.RootElement.GetProperty("sales")[0].GetProperty("clientName").GetString());

        using var invalidDate = await client.GetAsync("/api/v1/returns/lookups?date=01-04-2024");
        Assert.Equal(HttpStatusCode.BadRequest, invalidDate.StatusCode);

        using var saleItems = await client.GetAsync("/api/v1/returns/sales/901/items");
        Assert.Equal(HttpStatusCode.OK, saleItems.StatusCode);
        using var saleItemsJson = JsonDocument.Parse(await saleItems.Content.ReadAsStringAsync());
        var saleItemsBody = saleItemsJson.RootElement;
        Assert.Equal("12", saleItemsBody.GetProperty("sale").GetProperty("number").GetString());
        var saleItemsList = saleItemsBody.GetProperty("items");
        Assert.Equal(1, saleItemsList.GetArrayLength());
        Assert.Equal("9101", saleItemsList[0].GetProperty("saleItemId").GetString());
        Assert.Equal("000001", saleItemsList[0].GetProperty("productCode").GetString());
        Assert.Equal(10, saleItemsList[0].GetProperty("soldQuantity").GetDouble());

        using var missingSale = await client.GetAsync("/api/v1/returns/sales/999/items");
        Assert.Equal(HttpStatusCode.NotFound, missingSale.StatusCode);
        Assert.Contains(
            "RETURN_SALE_NOT_FOUND",
            await missingSale.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidSale = await client.GetAsync("/api/v1/returns/sales/abc/items");
        Assert.Equal(HttpStatusCode.BadRequest, invalidSale.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndPersistsItems()
    {
        using var creator = CreateAuthorizedClient(ReturnEndpoint.CreateReturnTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        foreach (var payload in new object[]
                 {
                     new { saleId = (string?)null, reasonId = "801", items = ValidItems("9101", 1, 10) },
                     new { saleId = "abc", reasonId = "801", items = ValidItems("9101", 1, 10) },
                     new { saleId = "901", reasonId = (string?)null, items = ValidItems("9101", 1, 10) },
                     new { saleId = "901", reasonId = "801", observation = new string('o', 201), items = ValidItems("9101", 1, 10) },
                     new { saleId = "901", reasonId = "801", items = Array.Empty<object>() },
                     new { saleId = "901", reasonId = "801", items = ValidItems("9101", 0, 10) },
                     new { saleId = "901", reasonId = "801", items = ValidItems("9101", 1, -1) }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/returns", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var unknownSale = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("999", "801", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.BadRequest, unknownSale.StatusCode);
        Assert.Contains(
            "saleId",
            await unknownSale.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknownReason = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("901", "999", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.BadRequest, unknownReason.StatusCode);
        Assert.Contains(
            "reasonId",
            await unknownReason.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var foreignItem = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("901", "801", "9201", 1, 10));
        Assert.Equal(HttpStatusCode.BadRequest, foreignItem.StatusCode);

        using var tooMany = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("901", "801", "9101", 11, 10));
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);

        using var duplicated = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            new
            {
                saleId = "901",
                reasonId = "801",
                items = new[]
                {
                    new { saleItemId = "9101", quantity = 1, value = 5 },
                    new { saleItemId = "9101", quantity = 1, value = 5 }
                }
            });
        Assert.Equal(HttpStatusCode.BadRequest, duplicated.StatusCode);

        using var returnedItem = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("901", "801", "9102", 1, 10));
        Assert.Equal(HttpStatusCode.Conflict, returnedItem.StatusCode);
        Assert.Contains(
            "RETURN_ITEM_NOT_ACTIVE",
            await returnedItem.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            new
            {
                saleId = "901",
                reasonId = "801",
                observation = "  Troca de produto  ",
                items = ValidItems("9101", 4, 20)
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("705", createdJson.RootElement.GetProperty("id").GetString());

        using var detail = await viewer.GetAsync("/api/v1/returns/705");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000073", root.GetProperty("code").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal(20, root.GetProperty("total").GetDouble());
        Assert.Equal("Troca de produto", root.GetProperty("observation").GetString());
        Assert.Equal("Maria Cliente", root.GetProperty("clientName").GetString());
        Assert.Equal(1, root.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "000001",
            root.GetProperty("items")[0].GetProperty("productCode").GetString());
        Assert.Equal(4, root.GetProperty("items")[0].GetProperty("quantity").GetDouble());
    }

    [Fact]
    public async Task UpdateOnlyChangesOpenReturn()
    {
        using var updater = CreateAuthorizedClient(ReturnEndpoint.UpdateReturnTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/returns/702",
            new
            {
                saleId = "902",
                reasonId = "802",
                observation = "Atualizada",
                items = ValidItems("9201", 2, 20)
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("702", updatedJson.RootElement.GetProperty("id").GetString());

        using var detail = await viewer.GetAsync("/api/v1/returns/702");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("Atualizada", root.GetProperty("observation").GetString());
        Assert.Equal(20, root.GetProperty("total").GetDouble());
        Assert.Equal(2, root.GetProperty("items")[0].GetProperty("quantity").GetDouble());

        using var realized = await updater.PutAsJsonAsync(
            "/api/v1/returns/701",
            ValidPayload("901", "801", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.Conflict, realized.StatusCode);
        Assert.Contains(
            "RETURN_NOT_OPEN",
            await realized.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknown = await updater.PutAsJsonAsync(
            "/api/v1/returns/999",
            ValidPayload("901", "801", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/returns/abc",
            ValidPayload("901", "801", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);

        using var invalidPayload = await updater.PutAsJsonAsync(
            "/api/v1/returns/702",
            new { saleId = "902", reasonId = "802", items = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPayload.StatusCode);
    }

    [Fact]
    public async Task CancelOnlyWorksOnOpenReturns()
    {
        using var canceller = CreateAuthorizedClient(ReturnEndpoint.CancelReturnTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var cancelled = await canceller.PostAsync("/api/v1/returns/702/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        using var detail = await viewer.GetAsync("/api/v1/returns/702");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(0, detailJson.RootElement.GetProperty("status").GetInt32());

        using var again = await canceller.PostAsync("/api/v1/returns/702/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains(
            "RETURN_NOT_OPEN",
            await again.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var realized = await canceller.PostAsync("/api/v1/returns/701/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, realized.StatusCode);

        using var unknown = await canceller.PostAsync("/api/v1/returns/999/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var invalid = await canceller.PostAsync("/api/v1/returns/abc/cancel", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task RealizeMarksItemsAndBlocksRepeats()
    {
        using var creator = CreateAuthorizedClient(ReturnEndpoint.CreateReturnTag);
        using var realizer = CreateAuthorizedClient(ReturnEndpoint.RealizeReturnTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("902", "802", "9201", 3, 30));
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;

        _repository.WithoutStockReturnId = long.Parse(createdId);
        using var withoutStock = await realizer.PostAsync(
            $"/api/v1/returns/{createdId}/realize",
            null);
        Assert.Equal(HttpStatusCode.Conflict, withoutStock.StatusCode);
        Assert.Contains(
            "RETURN_WITHOUT_STOCK",
            await withoutStock.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        _repository.WithoutStockReturnId = null;

        using var realized = await realizer.PostAsync($"/api/v1/returns/{createdId}/realize", null);
        Assert.Equal(HttpStatusCode.OK, realized.StatusCode);

        using var detail = await viewer.GetAsync($"/api/v1/returns/{createdId}");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(2, detailJson.RootElement.GetProperty("status").GetInt32());
        var saleItems = detailJson.RootElement.GetProperty("saleItems");
        Assert.True(saleItems[0].GetProperty("selected").GetBoolean());
        Assert.Equal(3, saleItems[0].GetProperty("returnedQuantity").GetDouble());

        using var again = await realizer.PostAsync($"/api/v1/returns/{createdId}/realize", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains(
            "RETURN_NOT_OPEN",
            await again.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknown = await realizer.PostAsync("/api/v1/returns/999/realize", null);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var invalid = await realizer.PostAsync("/api/v1/returns/abc/realize", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task VoucherOnlyAfterRealizeAndOnlyOnce()
    {
        using var creator = CreateAuthorizedClient(ReturnEndpoint.CreateReturnTag);
        using var realizer = CreateAuthorizedClient(ReturnEndpoint.RealizeReturnTag);
        using var voucherClient = CreateAuthorizedClient(ReturnEndpoint.VoucherReturnTag);

        using var openReturn = await voucherClient.PostAsync("/api/v1/returns/702/voucher", null);
        Assert.Equal(HttpStatusCode.Conflict, openReturn.StatusCode);
        Assert.Contains(
            "RETURN_NOT_REALIZED",
            await openReturn.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var existing = await voucherClient.PostAsync("/api/v1/returns/701/voucher", null);
        Assert.Equal(HttpStatusCode.Conflict, existing.StatusCode);
        Assert.Contains(
            "RETURN_VOUCHER_EXISTS",
            await existing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("902", "802", "9201", 3, 30));
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var createdId = createdJson.RootElement.GetProperty("id").GetString()!;
        using var realized = await realizer.PostAsync($"/api/v1/returns/{createdId}/realize", null);
        Assert.Equal(HttpStatusCode.OK, realized.StatusCode);

        using var generated = await voucherClient.PostAsync(
            $"/api/v1/returns/{createdId}/voucher",
            null);
        Assert.Equal(HttpStatusCode.Created, generated.StatusCode);
        using var generatedJson = JsonDocument.Parse(await generated.Content.ReadAsStringAsync());
        var voucher = generatedJson.RootElement;
        Assert.Equal("000006", voucher.GetProperty("code").GetString());
        Assert.Equal("2404015678", voucher.GetProperty("barcode").GetString());
        Assert.Equal(30, voucher.GetProperty("value").GetDouble());

        using var twice = await voucherClient.PostAsync(
            $"/api/v1/returns/{createdId}/voucher",
            null);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Contains(
            "RETURN_VOUCHER_EXISTS",
            await twice.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknown = await voucherClient.PostAsync("/api/v1/returns/999/voucher", null);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var invalid = await voucherClient.PostAsync("/api/v1/returns/abc/voucher", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var list = await client.GetAsync("/api/v1/returns");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var items = await client.GetAsync("/api/v1/returns/701/items");
        Assert.Equal(HttpStatusCode.Forbidden, items.StatusCode);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(ReturnEndpoint.CreateReturnTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync(
            "/api/v1/returns",
            ValidPayload("901", "801", "9101", 1, 10));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public void ReturnQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlReturnRepository.SelectPageSql,
            MySqlReturnRepository.CountSql,
            MySqlReturnRepository.SelectByIdSql,
            MySqlReturnRepository.SelectReturnExistsSql,
            MySqlReturnRepository.SelectReturnForUpdateSql,
            MySqlReturnRepository.SelectReturnForRealizeSql,
            MySqlReturnRepository.SelectItemsSql,
            MySqlReturnRepository.SelectReturnSaleItemsSql,
            MySqlReturnRepository.SelectSaleItemsSql,
            MySqlReturnRepository.SelectSaleSql,
            MySqlReturnRepository.SelectReasonsSql,
            MySqlReturnRepository.SelectSaleOptionsSql,
            MySqlReturnRepository.ReasonExistsSql,
            MySqlReturnRepository.SelectSaleItemsForUpdateSql,
            MySqlReturnRepository.SelectNextCodeSql,
            MySqlReturnRepository.SelectNextVoucherCodeSql,
            MySqlReturnRepository.VoucherBarcodeExistsSql,
            MySqlReturnRepository.SelectReturnItemsForRealizeSql,
            MySqlReturnRepository.SelectStockProductSql,
            MySqlReturnRepository.SelectVoucherSql,
            MySqlReturnRepository.SelectUuidShortSql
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
            MySqlReturnRepository.InsertSql,
            MySqlReturnRepository.UpdateSql,
            MySqlReturnRepository.DeleteItemsSql,
            MySqlReturnRepository.InsertItemSql,
            MySqlReturnRepository.CancelSql,
            MySqlReturnRepository.RealizeSql,
            MySqlReturnRepository.InsertStockProductSql,
            MySqlReturnRepository.IncreaseStockProductSql,
            MySqlReturnRepository.InsertStockHistorySql,
            MySqlReturnRepository.MarkSaleItemReturnedSql,
            MySqlReturnRepository.InsertVoucherSql,
            MySqlReturnRepository.LinkVoucherSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM devolucao AS D", MySqlReturnRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("WHERE D.IDEMPRESA = @companyId", MySqlReturnRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY D.DTHRDEV DESC", MySqlReturnRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlReturnRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("IDDEV = @returnId AND D.IDEMPRESA = @companyId", MySqlReturnRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO devolucao", MySqlReturnRepository.InsertSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO devolucao_item", MySqlReturnRepository.InsertItemSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM devolucao_item WHERE IDDEV = @returnId", MySqlReturnRepository.DeleteItemsSql, StringComparison.Ordinal);
        Assert.Contains("SET STDEV = @cancelledStatus", MySqlReturnRepository.CancelSql, StringComparison.Ordinal);
        Assert.Contains("SET STDEV = @realizedStatus", MySqlReturnRepository.RealizeSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO estoque_prod", MySqlReturnRepository.InsertStockProductSql, StringComparison.Ordinal);
        Assert.Contains("NUQTD = NUQTD + @quantity", MySqlReturnRepository.IncreaseStockProductSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO estoquehst", MySqlReturnRepository.InsertStockHistorySql, StringComparison.Ordinal);
        Assert.Contains("SET STITEM = @returnedItemStatus", MySqlReturnRepository.MarkSaleItemReturnedSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO vale", MySqlReturnRepository.InsertVoucherSql, StringComparison.Ordinal);
        Assert.Contains("SET IDVALE = @voucherId", MySqlReturnRepository.LinkVoucherSql, StringComparison.Ordinal);
        Assert.Contains("FROM motivo_devolucao WHERE IDMOTDEV = @reasonId AND IDEMPRESA = @companyId", MySqlReturnRepository.ReasonExistsSql, StringComparison.Ordinal);
        Assert.Contains("C.SQCAIXA DESC, V.SQVENDA DESC", MySqlReturnRepository.SelectSaleOptionsSql, StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlReturnRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlReturnRepository.BuildSearchPattern("  "));
        Assert.Equal("000072", MySqlReturnRepository.FormatCode(72));
        Assert.Equal("000001", MySqlReturnRepository.FormatCode(1));
        Assert.Equal(
            "2404011234",
            MySqlReturnRepository.BuildBarcode(new DateTime(2024, 4, 1), 1234));
        Assert.Equal(1, MySqlReturnRepository.OpenStatus);
        Assert.Equal(0, MySqlReturnRepository.CancelledStatus);
        Assert.Equal(2, MySqlReturnRepository.RealizedStatus);
        Assert.Equal(1, MySqlReturnRepository.SaleItemActiveStatus);
        Assert.Equal(2, MySqlReturnRepository.SaleItemReturnedStatus);
        Assert.Equal(1, MySqlReturnRepository.VoucherExchangeType);
        Assert.Equal(1, MySqlReturnRepository.VoucherActiveStatus);
        Assert.Equal(1, MySqlReturnRepository.StockEntryType);
        Assert.Equal(200, ReturnEndpoint.MaximumObservationLength);
        Assert.Equal("TAG:2168", ReturnEndpoint.CreateReturnTag);
        Assert.Equal("TAG:2171", ReturnEndpoint.UpdateReturnTag);
        Assert.Equal("TAG:2169", ReturnEndpoint.CancelReturnTag);
        Assert.Equal("TAG:2173", ReturnEndpoint.RealizeReturnTag);
        Assert.Equal("TAG:2174", ReturnEndpoint.VoucherReturnTag);
    }

    private static object ValidPayload(
        string saleId,
        string reasonId,
        string saleItemId,
        double quantity,
        double value) =>
        new
        {
            saleId,
            reasonId,
            observation = (string?)null,
            items = ValidItems(saleItemId, quantity, value)
        };

    private static object[] ValidItems(string saleItemId, double quantity, double value) =>
        [new { saleItemId, quantity, value }];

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
