using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Cash;
using Agilium.Manager.Application.Cash;
using Agilium.Manager.Infrastructure.Cash;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class CashApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestCashRepository _repository;

    public CashApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestCashRepository)_factory.Services
            .GetRequiredService<ICashRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryCashEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/cash-registers");
        using var detail = await client.GetAsync("/api/v1/cash-registers/9001");
        using var sales = await client.GetAsync("/api/v1/cash-registers/9001/sales");
        using var movements = await client.GetAsync("/api/v1/cash-registers/9001/movements");
        using var coins = await client.GetAsync("/api/v1/cash-registers/9001/coins");
        using var shifts = await client.GetAsync("/api/v1/shifts");
        using var openShift = await client.GetAsync("/api/v1/shifts/open");
        using var openShiftPost = await client.PostAsync("/api/v1/shifts/open", null);
        using var closeShiftPost = await client.PostAsync(
            "/api/v1/shifts/9101/close",
            JsonContent.Create(new { observations = (string?)null }));
        using var coinCorrection = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/9001/coins/6002/correction",
            new { correctedAmount = 10m });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, sales.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, movements.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, coins.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, shifts.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, openShift.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, openShiftPost.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, closeShiftPost.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, coinCorrection.StatusCode);
    }

    [Fact]
    public async Task ReadsRequireActorClaims()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(includeActorClaims: false));

        using var list = await client.GetAsync("/api/v1/cash-registers");
        using var shifts = await client.GetAsync("/api/v1/shifts");
        using var openShift = await client.GetAsync("/api/v1/shifts/open");

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, shifts.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, openShift.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await openShift.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListsCashRegistersOfTheCompanyWithLegacyOrderAndLabels()
    {
        using var client = CreateAuthorizedClient();

        using var response = await client.GetAsync("/api/v1/cash-registers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(2, body.GetProperty("totalCount").GetInt64());
        var items = body.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal([2392, 2391], items.Select(item => item.GetProperty("number").GetInt32()).ToArray());
        var first = items[0];
        Assert.Equal(
            [
                "id", "number", "status", "operatorName", "shiftNumber", "pointOfSaleName",
                "openedAt", "openingAmount", "closedAt", "closingAmount"
            ],
            first.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("open", first.GetProperty("status").GetString());
        Assert.Equal("Ana", first.GetProperty("operatorName").GetString());
        Assert.Equal(12, first.GetProperty("shiftNumber").GetInt32());
        Assert.Equal("PDV 01", first.GetProperty("pointOfSaleName").GetString());
        Assert.Equal(100m, first.GetProperty("openingAmount").GetDecimal());
        Assert.Equal(550.75m, first.GetProperty("closingAmount").GetDecimal());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("closedAt").ValueKind);

        var second = items[1];
        Assert.Equal("closed", second.GetProperty("status").GetString());
        Assert.Equal(320.10m, second.GetProperty("closingAmount").GetDecimal());
    }

    [Fact]
    public async Task FiltersCashRegistersByStatusAndSearch()
    {
        using var client = CreateAuthorizedClient();

        using var open = await client.GetAsync("/api/v1/cash-registers?status=open");
        var openBody = await open.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, openBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(2392, openBody.GetProperty("items")[0].GetProperty("number").GetInt32());

        using var closed = await client.GetAsync("/api/v1/cash-registers?status=closed");
        var closedBody = await closed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, closedBody.GetProperty("totalCount").GetInt64());
        Assert.Equal("Bruno", closedBody.GetProperty("items")[0].GetProperty("operatorName").GetString());

        using var byOperator = await client.GetAsync("/api/v1/cash-registers?search=bruno");
        var operatorBody = await byOperator.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, operatorBody.GetProperty("totalCount").GetInt64());

        using var byNumber = await client.GetAsync("/api/v1/cash-registers?search=2392");
        var numberBody = await byNumber.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, numberBody.GetProperty("totalCount").GetInt64());
    }

    [Theory]
    [InlineData("/api/v1/cash-registers?page=0")]
    [InlineData("/api/v1/cash-registers?pageSize=101")]
    [InlineData("/api/v1/cash-registers?status=invalid")]
    [InlineData("/api/v1/cash-registers?search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("/api/v1/shifts?dateFrom=31-12-2026")]
    [InlineData("/api/v1/shifts?dateFrom=2026-12-02&dateTo=2026-12-01")]
    [InlineData("/api/v1/cash-registers/9001/sales?pageSize=101")]
    public async Task RejectsInvalidQueryParameters(string url)
    {
        using var client = CreateAuthorizedClient();

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReturnsCashRegisterDetailAndRejectsUnknownIdentifiers()
    {
        using var client = CreateAuthorizedClient();

        using var found = await client.GetAsync("/api/v1/cash-registers/9001");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var body = await found.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2392, body.GetProperty("number").GetInt32());

        using var missing = await client.GetAsync("/api/v1/cash-registers/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "CASH_REGISTER_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var otherCompany = await client.GetAsync("/api/v1/cash-registers/9003");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var invalid = await client.GetAsync("/api/v1/cash-registers/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task SalesSublistReturnsLegacyColumnsPerCashRegister()
    {
        using var client = CreateAuthorizedClient();

        using var response = await client.GetAsync("/api/v1/cash-registers/9001/sales");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(2, body.GetProperty("totalCount").GetInt64());
        var first = body.GetProperty("items")[0];
        Assert.Equal(
            [
                "id", "number", "soldAt", "amount", "additionAmount", "discountAmount",
                "totalAmount", "status", "customerName", "customerDocument"
            ],
            first.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(1, first.GetProperty("number").GetInt32());
        Assert.Equal(100m, first.GetProperty("amount").GetDecimal());
        Assert.Equal(5m, first.GetProperty("additionAmount").GetDecimal());
        Assert.Equal(0m, first.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(105m, first.GetProperty("totalAmount").GetDecimal());
        Assert.Equal("active", first.GetProperty("status").GetString());
        Assert.Equal("Cliente Um", first.GetProperty("customerName").GetString());

        var second = body.GetProperty("items")[1];
        Assert.Equal("cancelled", second.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("customerName").ValueKind);

        using var secondPage = await client.GetAsync(
            "/api/v1/cash-registers/9001/sales?page=2&pageSize=1");
        var secondPageBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, secondPageBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, secondPageBody.GetProperty("items")[0].GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task MovementsAndCoinsSublistsReturnLegacyColumns()
    {
        using var client = CreateAuthorizedClient();

        using var movements = await client.GetAsync("/api/v1/cash-registers/9001/movements");
        Assert.Equal(HttpStatusCode.OK, movements.StatusCode);
        var movementsBody = await movements.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, movementsBody.GetProperty("totalCount").GetInt64());
        var firstMovement = movementsBody.GetProperty("items")[0];
        Assert.Equal(
            ["id", "type", "description", "amount", "status"],
            firstMovement.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("sangria", firstMovement.GetProperty("type").GetString());
        Assert.Equal("Retirada", firstMovement.GetProperty("description").GetString());
        Assert.Equal(100m, firstMovement.GetProperty("amount").GetDecimal());
        Assert.Equal("active", firstMovement.GetProperty("status").GetString());
        Assert.Equal(
            "suprimento",
            movementsBody.GetProperty("items")[1].GetProperty("type").GetString());

        using var coins = await client.GetAsync("/api/v1/cash-registers/9001/coins");
        Assert.Equal(HttpStatusCode.OK, coins.StatusCode);
        var coinsBody = await coins.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, coinsBody.GetProperty("totalCount").GetInt64());
        var firstCoin = coinsBody.GetProperty("items")[0];
        Assert.Equal(
            [
                "id", "currencyName", "originalAmount", "correctedAmount",
                "correctionUserName", "correctedAt"
            ],
            firstCoin.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("DINHEIRO", firstCoin.GetProperty("currencyName").GetString());
        Assert.Equal(300m, firstCoin.GetProperty("originalAmount").GetDecimal());
        Assert.Equal(305.5m, firstCoin.GetProperty("correctedAmount").GetDecimal());
        Assert.Equal("ana", firstCoin.GetProperty("correctionUserName").GetString());

        var secondCoin = coinsBody.GetProperty("items")[1];
        Assert.Equal(JsonValueKind.Null, secondCoin.GetProperty("correctedAmount").ValueKind);
        Assert.Equal(JsonValueKind.Null, secondCoin.GetProperty("correctedAt").ValueKind);
    }

    [Fact]
    public async Task CorrectsTheCoinClosingValueAndReturnsTheUpdatedCoin()
    {
        using var client = CreateAuthorizedClient(permissions: ["TAG:1011", "TAG:2158"]);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/9001/coins/6002/correction",
            new { correctedAmount = 250.755m });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            [
                "id", "currencyName", "originalAmount", "correctedAmount",
                "correctionUserName", "correctedAt"
            ],
            body.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("6002", body.GetProperty("id").GetString());
        Assert.Equal("PIX", body.GetProperty("currencyName").GetString());
        Assert.Equal(250.75m, body.GetProperty("originalAmount").GetDecimal());
        Assert.Equal(250.76m, body.GetProperty("correctedAmount").GetDecimal());
        Assert.Equal("tester", body.GetProperty("correctionUserName").GetString());
        Assert.Equal(
            "2026-12-28T10:30:00",
            body.GetProperty("correctedAt").GetString());

        using var coins = await client.GetAsync("/api/v1/cash-registers/9001/coins");
        var coinsBody = await coins.Content.ReadFromJsonAsync<JsonElement>();
        var corrected = coinsBody.GetProperty("items")[1];
        Assert.Equal(250.76m, corrected.GetProperty("correctedAmount").GetDecimal());
        Assert.Equal("tester", corrected.GetProperty("correctionUserName").GetString());
    }

    [Fact]
    public async Task CoinCorrectionRequiresTheCorrectionTagAndTheActorClaims()
    {
        using var withoutTag = CreateAuthorizedClient(permissions: ["TAG:1011"]);
        using (var forbidden = await withoutTag.PostAsJsonAsync(
                   "/api/v1/cash-registers/9001/coins/6002/correction",
                   new { correctedAmount = 10m }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        using var withoutActor = CreateAuthorizedClient(
            includeActorClaims: false,
            permissions: ["TAG:2158"]);
        using var actorFailure = await withoutActor.PostAsJsonAsync(
            "/api/v1/cash-registers/9001/coins/6002/correction",
            new { correctedAmount = 10m });
        Assert.Equal(HttpStatusCode.Forbidden, actorFailure.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await actorFailure.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/api/v1/cash-registers/9001/coins/6002/correction", "{\"correctedAmount\":null}", "correctedAmount")]
    [InlineData("/api/v1/cash-registers/9001/coins/6002/correction", "{}", "correctedAmount")]
    [InlineData("/api/v1/cash-registers/9001/coins/6002/correction", "{\"correctedAmount\":-0.01}", "correctedAmount")]
    [InlineData("/api/v1/cash-registers/9001/coins/6002/correction", "{\"correctedAmount\":1000000000}", "correctedAmount")]
    public async Task CoinCorrectionRejectsInvalidAmounts(string url, string payload, string field)
    {
        using var client = CreateAuthorizedClient(permissions: ["TAG:2158"]);

        using var response = await client.PostAsync(
            url,
            new StringContent(payload, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            field,
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task CoinCorrectionRejectsUnknownCashRegistersCoinsAndIdentifiers()
    {
        using var client = CreateAuthorizedClient(permissions: ["TAG:2158"]);

        using var missingCash = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/999/coins/6002/correction",
            new { correctedAmount = 10m });
        Assert.Equal(HttpStatusCode.NotFound, missingCash.StatusCode);
        Assert.Contains(
            "CASH_REGISTER_NOT_FOUND",
            await missingCash.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var otherCompany = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/9003/coins/6003/correction",
            new { correctedAmount = 10m });
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var missingCoin = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/9001/coins/6003/correction",
            new { correctedAmount = 10m });
        Assert.Equal(HttpStatusCode.NotFound, missingCoin.StatusCode);
        Assert.Contains(
            "CASH_COIN_NOT_FOUND",
            await missingCoin.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidCash = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/abc/coins/6002/correction",
            new { correctedAmount = 10m });
        Assert.Equal(HttpStatusCode.BadRequest, invalidCash.StatusCode);

        using var invalidCoin = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/9001/coins/abc/correction",
            new { correctedAmount = 10m });
        Assert.Equal(HttpStatusCode.BadRequest, invalidCoin.StatusCode);
    }

    [Fact]
    public async Task SublistsRejectCashRegistersFromOtherCompanies()
    {
        using var client = CreateAuthorizedClient();

        foreach (var path in new[] { "sales", "movements", "coins" })
        {
            using var otherCompany = await client.GetAsync($"/api/v1/cash-registers/9003/{path}");
            Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

            using var missing = await client.GetAsync($"/api/v1/cash-registers/999/{path}");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

            using var invalid = await client.GetAsync($"/api/v1/cash-registers/abc/{path}");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task ListsShiftsOfTheCompanyWithLegacyColumnsAndDateFilter()
    {
        using var client = CreateAuthorizedClient();

        using var response = await client.GetAsync("/api/v1/shifts");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(2, body.GetProperty("totalCount").GetInt64());
        var first = body.GetProperty("items")[0];
        Assert.Equal(
            [
                "id", "number", "date", "openedAt", "closedAt", "companyName", "openedBy",
                "closedBy", "notes"
            ],
            first.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(12, first.GetProperty("number").GetInt32());
        Assert.Equal("2026-12-27", first.GetProperty("date").GetString());
        Assert.Equal("Empresa Teste", first.GetProperty("companyName").GetString());
        Assert.Equal("ana", first.GetProperty("openedBy").GetString());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("closedBy").ValueKind);

        using var byDate = await client.GetAsync("/api/v1/shifts?dateFrom=2026-12-26&dateTo=2026-12-26");
        var dateBody = await byDate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, dateBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(11, dateBody.GetProperty("items")[0].GetProperty("number").GetInt32());
        Assert.Equal("bruno", dateBody.GetProperty("items")[0].GetProperty("closedBy").GetString());

        using var bySearch = await client.GetAsync("/api/v1/shifts?search=manual");
        var searchBody = await bySearch.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, searchBody.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task ReturnsTheOpenShiftOfTheCompany()
    {
        using var client = CreateAuthorizedClient();

        using var response = await client.GetAsync("/api/v1/shifts/open");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("9101", body.GetProperty("id").GetString());
        Assert.Equal(12, body.GetProperty("number").GetInt32());
        Assert.Equal("Empresa Teste", body.GetProperty("companyName").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("closedAt").ValueKind);
    }

    [Fact]
    public async Task ClosingTheOpenShiftRemovesItFromTheOpenShiftEndpoint()
    {
        using var client = CreateAuthorizedClient(
            includeActorClaims: true,
            permissions: ["TAG:1011", "TAG:2136"]);

        using var closed = await client.PostAsJsonAsync(
            "/api/v1/shifts/9101/close",
            new { observations = "  Fechamento manual  " });
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        var closedBody = await closed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("9101", closedBody.GetProperty("id").GetString());
        Assert.Equal(12, closedBody.GetProperty("number").GetInt32());

        using var open = await client.GetAsync("/api/v1/shifts/open");
        Assert.Equal(HttpStatusCode.NotFound, open.StatusCode);
        Assert.Contains(
            "SHIFT_NOT_OPEN",
            await open.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var shifts = await client.GetAsync("/api/v1/shifts");
        var shiftsBody = await shifts.Content.ReadFromJsonAsync<JsonElement>();
        var first = shiftsBody.GetProperty("items")[0];
        Assert.Equal("9101", first.GetProperty("id").GetString());
        Assert.Equal("tester", first.GetProperty("closedBy").GetString());
        Assert.Equal("Fechamento manual", first.GetProperty("notes").GetString());
        Assert.NotEqual(JsonValueKind.Null, first.GetProperty("closedAt").ValueKind);
    }

    [Fact]
    public async Task OpeningShiftRequiresTheOpenShiftPermissionTag()
    {
        using var withoutTag = CreateAuthorizedClient(permissions: ["TAG:2136"]);
        using (var forbidden = await withoutTag.PostAsync("/api/v1/shifts/open", null))
        {
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        }

        using var client = CreateAuthorizedClient(permissions: ["TAG:1011", "TAG:2135"]);

        using var alreadyOpen = await client.PostAsync("/api/v1/shifts/open", null);
        Assert.Equal(HttpStatusCode.Conflict, alreadyOpen.StatusCode);
        Assert.Contains(
            "SHIFT_ALREADY_OPEN",
            await alreadyOpen.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var closeClient = CreateAuthorizedClient(permissions: ["TAG:2136"]);
        using var close = await closeClient.PostAsJsonAsync(
            "/api/v1/shifts/9101/close",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);

        using var opened = await client.PostAsync("/api/v1/shifts/open", null);
        Assert.Equal(HttpStatusCode.Created, opened.StatusCode);
        var body = await opened.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, body.GetProperty("number").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("id").GetString()));

        using var open = await client.GetAsync("/api/v1/shifts/open");
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        var openBody = await open.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(body.GetProperty("id").GetString(), openBody.GetProperty("id").GetString());
        Assert.Equal(1, openBody.GetProperty("number").GetInt32());
        Assert.Equal("tester", openBody.GetProperty("openedBy").GetString());
    }

    [Fact]
    public async Task ShiftWritesRequireThePermissionTagAndTheActorClaims()
    {
        using var openWithoutActor = CreateAuthorizedClient(
            includeActorClaims: false,
            permissions: ["TAG:2135"]);
        using (var open = await openWithoutActor.PostAsync("/api/v1/shifts/open", null))
        {
            Assert.Equal(HttpStatusCode.Forbidden, open.StatusCode);
            Assert.Contains(
                "ACTOR_NOT_IDENTIFIED",
                await open.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }

        using var closeWithoutActor = CreateAuthorizedClient(
            includeActorClaims: false,
            permissions: ["TAG:2136"]);
        using (var close = await closeWithoutActor.PostAsJsonAsync(
                   "/api/v1/shifts/9101/close",
                   new { observations = (string?)null }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, close.StatusCode);
            Assert.Contains(
                "ACTOR_NOT_IDENTIFIED",
                await close.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }

        using var withoutCloseTag = CreateAuthorizedClient(permissions: ["TAG:2135"]);
        using var forbidden = await withoutCloseTag.PostAsJsonAsync(
            "/api/v1/shifts/9101/close",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task ClosingShiftIsBlockedWhileACashRegisterIsOpen()
    {
        _repository.OpenCashShiftIds.Add("9101");
        using var client = CreateAuthorizedClient(permissions: ["TAG:1011", "TAG:2136"]);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/shifts/9101/close",
            new { observations = (string?)null });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(
            "SHIFT_HAS_OPEN_CASH",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var open = await client.GetAsync("/api/v1/shifts/open");
        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
    }

    [Fact]
    public async Task ClosingShiftRejectsClosedUnknownAndForeignShifts()
    {
        using var client = CreateAuthorizedClient(permissions: ["TAG:2136"]);

        using var alreadyClosed = await client.PostAsJsonAsync(
            "/api/v1/shifts/9102/close",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.Conflict, alreadyClosed.StatusCode);
        Assert.Contains(
            "SHIFT_ALREADY_CLOSED",
            await alreadyClosed.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PostAsJsonAsync(
            "/api/v1/shifts/999/close",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "SHIFT_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var otherCompany = await client.PostAsJsonAsync(
            "/api/v1/shifts/9103/close",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var invalid = await client.PostAsJsonAsync(
            "/api/v1/shifts/abc/close",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ClosingShiftValidatesTheObservationLength()
    {
        using var client = CreateAuthorizedClient(permissions: ["TAG:1011", "TAG:2136"]);

        using var tooLong = await client.PostAsJsonAsync(
            "/api/v1/shifts/9101/close",
            new { observations = new string('a', 256) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains(
            "observations",
            await tooLong.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var atLimit = await client.PostAsJsonAsync(
            "/api/v1/shifts/9101/close",
            new { observations = new string('a', 255) });
        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);

        using var blank = await client.GetAsync("/api/v1/shifts");
        var body = await blank.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            new string('a', 255),
            body.GetProperty("items")[0].GetProperty("notes").GetString());
    }

    [Fact]
    public void ShiftWritesStayParameterized()
    {
        Assert.StartsWith("SELECT", MySqlCashRepository.ShiftOpenSql, StringComparison.Ordinal);
        Assert.Contains("WHERE T.IDEMPRESA = @companyId AND T.DTHRFIM IS NULL", MySqlCashRepository.ShiftOpenSql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlCashRepository.SelectOpenShiftForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", MySqlCashRepository.SelectOpenShiftForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("AND DTTURNO = CURDATE()", MySqlCashRepository.SelectNextShiftNumberSql, StringComparison.Ordinal);
        Assert.Contains("COALESCE(MAX(NUTURNO), 0)", MySqlCashRepository.SelectNextShiftNumberSql, StringComparison.Ordinal);
        Assert.StartsWith("INSERT INTO turno", MySqlCashRepository.InsertShiftSql, StringComparison.Ordinal);
        Assert.Contains("@userId", MySqlCashRepository.InsertShiftSql, StringComparison.Ordinal);
        Assert.Contains("@number", MySqlCashRepository.InsertShiftSql, StringComparison.Ordinal);
        Assert.StartsWith("UPDATE turno", MySqlCashRepository.CloseShiftSql, StringComparison.Ordinal);
        Assert.Contains("@observations", MySqlCashRepository.CloseShiftSql, StringComparison.Ordinal);
        Assert.Contains("((STCAIXA = 1) OR (DTHRFECH IS NULL))", MySqlCashRepository.CountOpenCashForShiftSql, StringComparison.Ordinal);
        Assert.Contains("AND IDEMPRESA = @companyId AND IDTURNO = @shiftId", MySqlCashRepository.CountOpenCashForShiftSql, StringComparison.Ordinal);

        Assert.Equal("TAG:2135", CashEndpoint.OpenShiftTag);
        Assert.Equal("TAG:2136", CashEndpoint.CloseShiftTag);
        Assert.Equal("CanOpenShifts", CashEndpoint.OpenShiftPolicy);
        Assert.Equal("CanCloseShifts", CashEndpoint.CloseShiftPolicy);
        Assert.Equal(255, CashEndpoint.MaximumObservationLength);

        Assert.Equal(
            "{\"error\":\"SHIFT_ALREADY_OPEN\"}",
            ErrorOf(CashEndpoint.MapShiftWriteResult(new ShiftWriteResult(ShiftWriteOutcome.AlreadyOpen))));
        Assert.Equal(
            "{\"error\":\"SHIFT_NOT_FOUND\"}",
            ErrorOf(CashEndpoint.MapShiftWriteResult(new ShiftWriteResult(ShiftWriteOutcome.NotFound))));
        Assert.Equal(
            "{\"error\":\"SHIFT_ALREADY_CLOSED\"}",
            ErrorOf(CashEndpoint.MapShiftWriteResult(new ShiftWriteResult(ShiftWriteOutcome.AlreadyClosed))));
        Assert.Equal(
            "{\"error\":\"SHIFT_HAS_OPEN_CASH\"}",
            ErrorOf(CashEndpoint.MapShiftWriteResult(new ShiftWriteResult(ShiftWriteOutcome.HasOpenCash))));
    }

    private static string? ErrorOf(IResult result) =>
        (result as IValueHttpResult)?.Value is { } value
            ? JsonSerializer.Serialize(value)
            : null;

    [Fact]
    public void CoinCorrectionWritesStayParameterizedAndCompanyScoped()
    {
        Assert.StartsWith("SELECT", MySqlCashRepository.CoinForCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("cm.IDCAIXA_MOEDA = @coinId", MySqlCashRepository.CoinForCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("cm.IDCAIXA = @cashRegisterId", MySqlCashRepository.CoinForCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("c.IDEMPRESA = @companyId", MySqlCashRepository.CoinForCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", MySqlCashRepository.CoinForCorrectionSql, StringComparison.Ordinal);

        Assert.StartsWith("UPDATE caixa_moeda", MySqlCashRepository.UpdateCoinCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("VLMOEDACORRECAO = @correctedAmount", MySqlCashRepository.UpdateCoinCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("IDUSUARIOCORRECAO = @userId", MySqlCashRepository.UpdateCoinCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("DTHRCORRECAO = NOW()", MySqlCashRepository.UpdateCoinCorrectionSql, StringComparison.Ordinal);
        Assert.Contains("WHERE IDCAIXA_MOEDA = @coinId AND IDCAIXA = @cashRegisterId", MySqlCashRepository.UpdateCoinCorrectionSql, StringComparison.Ordinal);

        Assert.StartsWith("SELECT", MySqlCashRepository.CoinByIdSql, StringComparison.Ordinal);
        Assert.Contains("@coinId", MySqlCashRepository.CoinByIdSql, StringComparison.Ordinal);
        Assert.DoesNotContain("INSERT", MySqlCashRepository.CoinByIdSql, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("TAG:2158", CashEndpoint.CorrectCoinsTag);
        Assert.Equal("CanCorrectCashRegisterCoins", CashEndpoint.CorrectCoinsPolicy);
        Assert.Equal(999_999_999.99m, CashEndpoint.MaximumCorrectedAmount);

        Assert.Equal(
            "{\"error\":\"CASH_COIN_NOT_FOUND\"}",
            ErrorOf(CashEndpoint.MapCoinCorrectionResult(
                new CashCoinCorrectionResult(CashCoinCorrectionOutcome.CoinNotFound))));
        Assert.Equal(
            "{\"error\":\"CASH_REGISTER_NOT_FOUND\"}",
            ErrorOf(CashEndpoint.MapCoinCorrectionResult(
                new CashCoinCorrectionResult(CashCoinCorrectionOutcome.CashRegisterNotFound))));
        Assert.Equal(
            "{\"error\":\"CASH_WRITE_CONFLICT\"}",
            ErrorOf(CashEndpoint.MapCoinCorrectionResult(
                new CashCoinCorrectionResult(CashCoinCorrectionOutcome.Conflict))));
    }

    [Fact]
    public void CashQueriesStayReadOnlyAndParameterized()
    {
        foreach (var sql in new[]
                 {
                     MySqlCashRepository.CashRegisterSelectSql,
                     MySqlCashRepository.CashRegisterCountSql,
                     MySqlCashRepository.CashRegisterByIdSql,
                     MySqlCashRepository.CashRegisterExistsSql,
                     MySqlCashRepository.SalesSql,
                     MySqlCashRepository.SalesCountSql,
                     MySqlCashRepository.MovementsSql,
                     MySqlCashRepository.MovementsCountSql,
                     MySqlCashRepository.CoinsSql,
                     MySqlCashRepository.CoinsCountSql,
                     MySqlCashRepository.ShiftSelectSql,
                     MySqlCashRepository.ShiftCountSql
                 })
        {
            Assert.StartsWith("SELECT", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("@companyId", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", sql, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("WHERE c.IDEMPRESA = @companyId", MySqlCashRepository.CashRegisterCountSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.SQCAIXA DESC, f.NMFUNC", MySqlCashRepository.CashRegisterSelectSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN turno AS t ON t.IDTURNO = c.IDTURNO", MySqlCashRepository.CashRegisterSelectSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN pdv AS p ON p.IDPDV = c.IDPDV", MySqlCashRepository.CashRegisterSelectSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC", MySqlCashRepository.CashRegisterSelectSql, StringComparison.Ordinal);
        Assert.Contains("AND v.STVENDA = 1", MySqlCashRepository.CashRegisterAmountExpression, StringComparison.Ordinal);
        Assert.Contains("ORDER BY v.SQVENDA", MySqlCashRepository.SalesSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY cm.VLMOEDAORIGINAL DESC", MySqlCashRepository.CoinsSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY T.DTHRINI DESC, T.DTHRFIM DESC", MySqlCashRepository.ShiftSelectSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN empresa AS E ON T.IDEMPRESA = E.IDEMPRESA", MySqlCashRepository.ShiftSelectSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN ca_usuarios AS USUINI", MySqlCashRepository.ShiftSelectSql, StringComparison.Ordinal);

        Assert.Equal("sangria", MySqlCashRepository.MapMovementType(1));
        Assert.Equal("suprimento", MySqlCashRepository.MapMovementType(2));
        Assert.Equal("unknown", MySqlCashRepository.MapMovementType(null));
        Assert.Equal("%a\\%\\_\\\\b%", MySqlCashRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlCashRepository.BuildSearchPattern("  "));

        var query = CashEndpoint.TryBuildCashRegisterQuery(" 2392 ", "open", 1, 20, out var errors);
        Assert.Empty(errors);
        Assert.NotNull(query);
        Assert.Equal("2392", query!.Search);
        Assert.Equal(1, query.Status);

        Assert.Null(CashEndpoint.TryBuildCashRegisterQuery(null, "invalid", 1, 20, out var statusErrors));
        Assert.Contains("status", statusErrors.Keys);

        var shiftQuery = CashEndpoint.TryBuildShiftQuery("ana", "2026-12-01", "2026-12-31", 1, 20, out var shiftErrors);
        Assert.Empty(shiftErrors);
        Assert.Equal(new DateOnly(2026, 12, 1), shiftQuery!.DateFrom);
        Assert.Equal(new DateOnly(2026, 12, 31), shiftQuery.DateTo);
        Assert.Null(CashEndpoint.TryBuildShiftQuery(null, "2026-12-02", "2026-12-01", 1, 20, out var rangeErrors));
        Assert.Contains("dateTo", rangeErrors.Keys);

        Assert.Equal("TAG:2156", CashEndpoint.ViewCashRegisterTag);
        Assert.Equal("TAG:2157", CashEndpoint.ExportCashRegisterTag);
        Assert.Equal("TAG:2064", CashEndpoint.ViewShiftTag);
        Assert.Equal("TAG:2065", CashEndpoint.ExportShiftTag);
    }

    private HttpClient CreateAuthorizedClient(
        bool includeActorClaims = true,
        params string[] permissions)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(includeActorClaims, permissions));
        return client;
    }

    private static string CreateToken(bool includeActorClaims = true, params string[] permissions)
    {
        var granted = permissions.Length == 0 ? ["TAG:1011"] : permissions;
        var claims = granted
            .Select(permission => new Claim("permission", permission))
            .ToList();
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
