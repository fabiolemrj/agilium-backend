using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.PDV.API.Sale;
using Agilium.PDV.Application.Sale;
using Agilium.PDV.Infrastructure.Sale;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Pdv.Tests;

public sealed class SaleApiTests : IClassFixture<PdvApiFactory>
{
    private readonly PdvApiFactory _factory;
    private readonly TestSaleRepository _repository;

    public SaleApiTests(PdvApiFactory factory)
    {
        _factory = factory;
        _repository = (TestSaleRepository)_factory.Services
            .GetRequiredService<ISaleRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorized()
    {
        using var client = _factory.CreateClient();

        using var lookups = await client.GetAsync("/api/v1/pdv/venda/lookups");
        using var detail = await client.GetAsync("/api/v1/pdv/venda/500");
        using var complete = await client.PostAsJsonAsync("/api/v1/pdv/venda", new { });
        using var cancel = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = "Cancelamento por erro de digitacao" });

        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, complete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, cancel.StatusCode);
    }

    [Fact]
    public async Task EndpointsRequirePdvApplicationAndExactTags()
    {
        using var managerLookups = CreateAuthorizedClient("MANAGER", SaleEndpoint.CompleteSaleTag);
        using var wrongApp = await managerLookups.GetAsync("/api/v1/pdv/venda/lookups");
        Assert.Equal(HttpStatusCode.Forbidden, wrongApp.StatusCode);

        using var productOnly = CreateAuthorizedClient("PDV", "TAG:2146");
        using var lookupsDenied = await productOnly.GetAsync("/api/v1/pdv/venda/lookups");
        Assert.Equal(HttpStatusCode.Forbidden, lookupsDenied.StatusCode);

        using var numberDenied = await productOnly.GetAsync("/api/v1/pdv/venda/numero/12");
        Assert.Equal(HttpStatusCode.Forbidden, numberDenied.StatusCode);

        using var cancelView = CreateAuthorizedClient("PDV", SaleEndpoint.CancelSaleTag);
        using var lookups = await cancelView.GetAsync("/api/v1/pdv/venda/lookups");
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);

        using var cancelClient = CreateAuthorizedClient("PDV", SaleEndpoint.CancelSaleTag);
        using var completeDenied = await cancelClient.PostAsJsonAsync(
            "/api/v1/pdv/venda",
            ValidPayload());
        Assert.Equal(HttpStatusCode.Forbidden, completeDenied.StatusCode);

        using var completeClient = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);
        using var cancelDenied = await completeClient.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = "Cancelamento por erro de digitacao" });
        Assert.Equal(HttpStatusCode.Forbidden, cancelDenied.StatusCode);
    }

    [Fact]
    public async Task ActorClaimsAreRequired()
    {
        using var client = CreateAuthorizedClient(
            "PDV",
            new[] { SaleEndpoint.CompleteSaleTag },
            includeActorClaims: false);

        using var lookups = await client.GetAsync("/api/v1/pdv/venda/lookups");
        Assert.Equal(HttpStatusCode.Forbidden, lookups.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await lookups.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var complete = await client.PostAsJsonAsync("/api/v1/pdv/venda", ValidPayload());
        Assert.Equal(HttpStatusCode.Forbidden, complete.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await complete.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task CompleteSaleValidatesPayloadBeforeCallingRepository()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        var invalidPayloads = new (string Field, object Payload)[]
        {
            ("items", new
            {
                items = Array.Empty<object>(),
                payments = new[] { new { currencyId = 101, amount = 10m } }
            }),
            ("payments", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = Array.Empty<object>()
            }),
            ("items[0].productId", new
            {
                items = new[] { new { productId = 0, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } }
            }),
            ("items[0].quantity", new
            {
                items = new[] { new { productId = 402, quantity = 0m } },
                payments = new[] { new { currencyId = 101, amount = 10m } }
            }),
            ("items[0].quantity", new
            {
                items = new[] { new { productId = 402, quantity = 1.2345m } },
                payments = new[] { new { currencyId = 101, amount = 10m } }
            }),
            ("payments[0].currencyId", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 0, amount = 10m } }
            }),
            ("payments[0].amount", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 0m } }
            }),
            ("payments[0].installments", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m, installments = 100 } }
            }),
            ("payments[0].nsu", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[]
                {
                    new { currencyId = 101, amount = 10m, nsu = new string('9', 21) }
                }
            }),
            ("payments[0].voucherId", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m, voucherId = 0L } }
            }),
            ("discount", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } },
                increase = 1m,
                discount = 1m
            }),
            ("increase", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } },
                increase = -1m
            }),
            ("customerId", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } },
                customerId = 0L
            }),
            ("customerDocument", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } },
                customerDocument = new string('1', 21)
            }),
            ("observations", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } },
                observations = new string('a', 501)
            }),
            ("machineName", new
            {
                items = new[] { new { productId = 402, quantity = 1m } },
                payments = new[] { new { currencyId = 101, amount = 10m } },
                machineName = new string('m', 101)
            }),
            ("items", new
            {
                items = Enumerable.Range(0, 201)
                    .Select(index => new { productId = 402 + index, quantity = 1m })
                    .ToArray(),
                payments = new[] { new { currencyId = 101, amount = 10m } }
            })
        };

        foreach (var (field, payload) in invalidPayloads)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/pdv/venda", payload);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(field, body, StringComparison.Ordinal);
        }

        Assert.Null(_repository.LastCommand);
    }

    [Fact]
    public async Task CompleteSaleReturnsCreatedAndPassesNormalizedCommand()
    {
        using var client = CreateAuthorizedClient(
            "PDV",
            new[] { SaleEndpoint.CompleteSaleTag },
            includeUserName: true);

        using var response = await client.PostAsJsonAsync("/api/v1/pdv/venda", new
        {
            customerId = 77L,
            customerDocument = "  12345678901  ",
            observations = "  Sem gelo  ",
            mirror = "CUPOM",
            machineName = "  caixa-01  ",
            items = new[]
            {
                new { productId = 402L, quantity = 2m },
                new { productId = 401L, quantity = 0.5m }
            },
            payments = new[]
            {
                new
                {
                    currencyId = 101L,
                    amount = 30m,
                    nsu = "   ",
                    installments = 3,
                    voucherId = (long?)null
                },
                new
                {
                    currencyId = 102L,
                    amount = 0.5m,
                    nsu = " 000123 ",
                    installments = 1,
                    voucherId = (long?)55L
                }
            }
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("500", json.RootElement.GetProperty("saleId").GetString());
        Assert.Equal(12, json.RootElement.GetProperty("number").GetInt32());
        Assert.Equal(25.9m, json.RootElement.GetProperty("total").GetDecimal());
        Assert.Equal(4.1m, json.RootElement.GetProperty("change").GetDecimal());

        var command = _repository.LastCommand;
        Assert.NotNull(command);
        Assert.Equal(1, _repository.LastCompanyId);
        Assert.Equal(9, _repository.LastUserId);
        Assert.Equal("FABIO", _repository.LastUserName);
        Assert.Equal(77, command!.CustomerId);
        Assert.Equal("12345678901", command.CustomerDocument);
        Assert.Equal("Sem gelo", command.Observations);
        Assert.Equal("CUPOM", command.Mirror);
        Assert.Equal("caixa-01", command.MachineName);
        Assert.Equal(2, command.Items.Count);
        Assert.Equal(402, command.Items[0].ProductId);
        Assert.Equal(2m, command.Items[0].Quantity);
        Assert.Equal(2, command.Payments.Count);
        Assert.Null(command.Payments[0].Nsu);
        Assert.Equal(3, command.Payments[0].Installments);
        Assert.Null(command.Payments[0].VoucherId);
        Assert.Equal("000123", command.Payments[1].Nsu);
        Assert.Equal(55, command.Payments[1].VoucherId);
    }

    [Fact]
    public async Task IncreaseAndDiscountRequireTheirTags()
    {
        using var completeOnly = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        using var increaseDenied = await completeOnly.PostAsJsonAsync(
            "/api/v1/pdv/venda",
            PayloadWithIncrease(2m));
        Assert.Equal(HttpStatusCode.Forbidden, increaseDenied.StatusCode);
        Assert.Contains(
            "INCREASE_NOT_ALLOWED",
            await increaseDenied.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var discountDenied = await completeOnly.PostAsJsonAsync(
            "/api/v1/pdv/venda",
            PayloadWithDiscount(2m));
        Assert.Equal(HttpStatusCode.Forbidden, discountDenied.StatusCode);
        Assert.Contains(
            "DISCOUNT_NOT_ALLOWED",
            await discountDenied.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var withIncrease = CreateAuthorizedClient(
            "PDV",
            new[] { SaleEndpoint.CompleteSaleTag, SaleEndpoint.IncreaseTag });
        using var increaseAllowed = await withIncrease.PostAsJsonAsync(
            "/api/v1/pdv/venda",
            PayloadWithIncrease(2m));
        Assert.Equal(HttpStatusCode.Created, increaseAllowed.StatusCode);
        Assert.Equal(2m, _repository.LastCommand!.Increase);

        using var withDiscount = CreateAuthorizedClient(
            "PDV",
            new[] { SaleEndpoint.CompleteSaleTag, SaleEndpoint.DiscountTag });
        using var discountAllowed = await withDiscount.PostAsJsonAsync(
            "/api/v1/pdv/venda",
            PayloadWithDiscount(2m));
        Assert.Equal(HttpStatusCode.Created, discountAllowed.StatusCode);
        Assert.Equal(2m, _repository.LastCommand!.Discount);
    }

    [Theory]
    [InlineData(SaleCompleteOutcome.CashNotOpen, HttpStatusCode.Conflict, "CASH_NOT_OPEN")]
    [InlineData(SaleCompleteOutcome.MachineMismatch, HttpStatusCode.Conflict, "CASH_OPENED_ON_ANOTHER_MACHINE")]
    [InlineData(SaleCompleteOutcome.StockNotAssociated, HttpStatusCode.Conflict, "PDV_WITHOUT_STOCK")]
    [InlineData(SaleCompleteOutcome.FiscalEmissionRequired, HttpStatusCode.Conflict, "FISCAL_EMISSION_REQUIRED")]
    [InlineData(SaleCompleteOutcome.CustomerNotFound, HttpStatusCode.Conflict, "CUSTOMER_NOT_FOUND")]
    [InlineData(SaleCompleteOutcome.ProductNotFound, HttpStatusCode.Conflict, "PRODUCT_NOT_FOUND")]
    [InlineData(SaleCompleteOutcome.ProductInactive, HttpStatusCode.Conflict, "PRODUCT_INACTIVE")]
    [InlineData(SaleCompleteOutcome.InsufficientStock, HttpStatusCode.Conflict, "INSUFFICIENT_STOCK")]
    [InlineData(SaleCompleteOutcome.DiscountExceedsSaleTotal, HttpStatusCode.BadRequest, "discount")]
    [InlineData(SaleCompleteOutcome.CurrencyNotFound, HttpStatusCode.Conflict, "CURRENCY_NOT_FOUND")]
    [InlineData(SaleCompleteOutcome.CurrencyInactive, HttpStatusCode.Conflict, "CURRENCY_INACTIVE")]
    [InlineData(SaleCompleteOutcome.VoucherNotFound, HttpStatusCode.Conflict, "VOUCHER_NOT_FOUND")]
    [InlineData(SaleCompleteOutcome.VoucherNotActive, HttpStatusCode.Conflict, "VOUCHER_NOT_ACTIVE")]
    [InlineData(SaleCompleteOutcome.InsufficientPayment, HttpStatusCode.Conflict, "INSUFFICIENT_PAYMENT")]
    [InlineData(SaleCompleteOutcome.ChangeNotAllowed, HttpStatusCode.Conflict, "CHANGE_NOT_ALLOWED")]
    public async Task CompleteSaleMapsRepositoryOutcomes(
        SaleCompleteOutcome outcome,
        HttpStatusCode expectedStatus,
        string expectedBody)
    {
        _repository.CompleteOutcome = outcome;
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        using var response = await client.PostAsJsonAsync("/api/v1/pdv/venda", ValidPayload());
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Contains(expectedBody, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CompleteSaleIncludesOutcomeDetails()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        _repository.CompleteOutcome = SaleCompleteOutcome.MachineMismatch;
        using var machine = await client.PostAsJsonAsync("/api/v1/pdv/venda", ValidPayload());
        Assert.Contains(
            "DESKTOP-75MMA79",
            await machine.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.CompleteOutcome = SaleCompleteOutcome.InsufficientStock;
        using var stock = await client.PostAsJsonAsync("/api/v1/pdv/venda", ValidPayload());
        var stockBody = await stock.Content.ReadAsStringAsync();
        Assert.Contains("\"availableQuantity\":1.5", stockBody, StringComparison.Ordinal);
        Assert.Contains("\"productId\":\"402\"", stockBody, StringComparison.Ordinal);

        _repository.CompleteOutcome = SaleCompleteOutcome.InsufficientPayment;
        using var payment = await client.PostAsJsonAsync("/api/v1/pdv/venda", ValidPayload());
        Assert.Contains(
            "\"total\":25.9",
            await payment.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.CompleteOutcome = SaleCompleteOutcome.ChangeNotAllowed;
        using var change = await client.PostAsJsonAsync("/api/v1/pdv/venda", ValidPayload());
        Assert.Contains(
            "\"change\":4.1",
            await change.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProductSearchReturnsMatchesOrEmptyQuery()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        using var empty = await client.GetAsync("/api/v1/pdv/venda/produtos?q=");
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal("[]", await empty.Content.ReadAsStringAsync());

        using var found = await client.GetAsync("/api/v1/pdv/venda/produtos?q=000002");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetArrayLength());
        var product = json.RootElement[0];
        Assert.Equal("402", product.GetProperty("productId").GetString());
        Assert.Equal("000002", product.GetProperty("code").GetString());
        Assert.Equal("Açúcar", product.GetProperty("name").GetString());
        Assert.Equal("Simples", product.GetProperty("typeLabel").GetString());
        Assert.Equal(5m, product.GetProperty("price").GetDecimal());
        Assert.Equal(40m, product.GetProperty("stockQuantity").GetDecimal());
        Assert.Equal("000002", _repository.LastSearchQuery);
        Assert.Equal(9, _repository.LastStockUserId);

        using var combo = await client.GetAsync("/api/v1/pdv/venda/produtos?q=combo");
        using var comboJson = JsonDocument.Parse(await combo.Content.ReadAsStringAsync());
        var components = comboJson.RootElement[0].GetProperty("components");
        Assert.Equal(1, components.GetArrayLength());
        Assert.Equal("401", components[0].GetProperty("productId").GetString());
        Assert.Equal(2m, components[0].GetProperty("quantity").GetDecimal());

        using var tooLong = await client.GetAsync(
            $"/api/v1/pdv/venda/produtos?q={new string('a', 51)}");
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task CustomerSearchReturnsMatchesOrEmptyQuery()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        using var empty = await client.GetAsync("/api/v1/pdv/venda/clientes?q=");
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal("[]", await empty.Content.ReadAsStringAsync());

        using var found = await client.GetAsync("/api/v1/pdv/venda/clientes?q=12345678901");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetArrayLength());
        Assert.Equal("77", json.RootElement[0].GetProperty("customerId").GetString());
        Assert.Equal("Cliente Teste", json.RootElement[0].GetProperty("name").GetString());
        Assert.Equal("12345678901", json.RootElement[0].GetProperty("document").GetString());
    }

    [Fact]
    public async Task VoucherLookupReturnsVoucherOrNotFound()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        using var missingCode = await client.GetAsync("/api/v1/pdv/venda/vale");
        Assert.Equal(HttpStatusCode.BadRequest, missingCode.StatusCode);

        using var found = await client.GetAsync("/api/v1/pdv/venda/vale?code=2612277658");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        Assert.Equal("55", json.RootElement.GetProperty("voucherId").GetString());
        Assert.Equal("000002", json.RootElement.GetProperty("code").GetString());
        Assert.Equal(21.5m, json.RootElement.GetProperty("value").GetDecimal());
        Assert.Equal(SaleRules.VoucherStatusActive, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("2612277658", _repository.LastVoucherCode);

        using var notFound = await client.GetAsync("/api/v1/pdv/venda/vale?code=invalido");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Contains(
            "VOUCHER_NOT_FOUND",
            await notFound.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task SearchEndpointsRequirePdvViewTagAndActor()
    {
        using var unrelated = CreateAuthorizedClient("PDV", "TAG:2146");
        using var denied = await unrelated.GetAsync("/api/v1/pdv/venda/produtos?q=000002");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var noActor = CreateAuthorizedClient(
            "PDV",
            new[] { SaleEndpoint.CompleteSaleTag },
            includeActorClaims: false);
        using var forbidden = await noActor.GetAsync("/api/v1/pdv/venda/clientes?q=abc");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await forbidden.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookupsReturnsCurrenciesAndFlags()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CompleteSaleTag);

        using var response = await client.GetAsync("/api/v1/pdv/venda/lookups");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("currencies").GetArrayLength());
        Assert.Equal("DINHEIRO", root.GetProperty("currencies")[0].GetProperty("name").GetString());
        Assert.True(root.GetProperty("currencies")[0].GetProperty("allowsChange").GetBoolean());
        Assert.Equal("F3", root.GetProperty("currencies")[0].GetProperty("shortcut").GetString());
        Assert.Equal("#008000", root.GetProperty("currencies")[0].GetProperty("buttonColor").GetString());
        Assert.Equal("#ffffff", root.GetProperty("currencies")[0].GetProperty("fontColor").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("currencies")[1].GetProperty("shortcut").ValueKind);
        Assert.Equal("#ff0000", root.GetProperty("currencies")[1].GetProperty("buttonColor").GetString());
        Assert.False(root.GetProperty("currencies")[1].GetProperty("allowsChange").GetBoolean());
        Assert.True(root.GetProperty("negativeStockAllowed").GetBoolean());
        Assert.False(root.GetProperty("fiscalEmissionRequired").GetBoolean());
        Assert.Equal(1, _repository.LastCompanyId);
    }

    [Fact]
    public async Task SaleDetailReturnsContentOrNotFound()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CancelSaleTag);

        using var found = await client.GetAsync("/api/v1/pdv/venda/500");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("500", root.GetProperty("saleId").GetString());
        Assert.Equal(12, root.GetProperty("number").GetInt32());
        Assert.Equal("Cliente Teste", root.GetProperty("customerName").GetString());
        Assert.Equal(1, root.GetProperty("items").GetArrayLength());
        Assert.Equal(1, root.GetProperty("payments").GetArrayLength());
        Assert.Equal(500, _repository.LastSaleId);

        _repository.Detail = null;
        using var missing = await client.GetAsync("/api/v1/pdv/venda/499");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "SALE_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/pdv/venda/0");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task SaleDetailByNumberLooksUpTheSequentialInTheOpenCash()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CancelSaleTag);

        using var found = await client.GetAsync("/api/v1/pdv/venda/numero/12");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("500", root.GetProperty("saleId").GetString());
        Assert.Equal(12, root.GetProperty("number").GetInt32());
        Assert.Equal("Cliente Teste", root.GetProperty("customerName").GetString());
        Assert.Equal(12, _repository.LastNumber);
        Assert.Equal(1, _repository.LastCompanyId);
        Assert.NotNull(_repository.LastUserId);

        _repository.LookupOutcome = SaleNumberLookupOutcome.NotFound;
        using var missing = await client.GetAsync("/api/v1/pdv/venda/numero/13");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var missingBody = await missing.Content.ReadAsStringAsync();
        Assert.Contains("SALE_NOT_FOUND", missingBody, StringComparison.Ordinal);
        Assert.Contains("\"number\":13", missingBody, StringComparison.Ordinal);

        _repository.LookupOutcome = SaleNumberLookupOutcome.CashNotOpen;
        using var noCash = await client.GetAsync("/api/v1/pdv/venda/numero/12");
        Assert.Equal(HttpStatusCode.Conflict, noCash.StatusCode);
        Assert.Contains(
            "CASH_NOT_OPEN",
            await noCash.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/pdv/venda/numero/0");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using var anonymous = _factory.CreateClient();
        using var unauthorized = await anonymous.GetAsync("/api/v1/pdv/venda/numero/12");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    [Fact]
    public async Task CancelSaleValidatesReasonAndMapsOutcomes()
    {
        using var client = CreateAuthorizedClient("PDV", SaleEndpoint.CancelSaleTag);

        using var tooShort = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = "curta demais" });
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);

        using var tooLong = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = new string('a', 501) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        using var invalidSale = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/0/cancelar",
            new { reason = "Cancelamento por erro de digitacao" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidSale.StatusCode);

        using var cancelled = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = "  Cancelamento por erro de digitacao  " });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        using var json = JsonDocument.Parse(await cancelled.Content.ReadAsStringAsync());
        Assert.Equal("500", json.RootElement.GetProperty("saleId").GetString());
        Assert.Equal("cancelled", json.RootElement.GetProperty("status").GetString());
        Assert.Equal("Cancelamento por erro de digitacao", _repository.LastReason);
        Assert.Equal(9, _repository.LastUserId);
        Assert.Equal(500, _repository.LastSaleId);

        _repository.CancelOutcome = SaleCancelOutcome.NotFound;
        using var notFound = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/499/cancelar",
            new { reason = "Cancelamento por erro de digitacao" });
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Contains(
            "SALE_NOT_FOUND",
            await notFound.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.CancelOutcome = SaleCancelOutcome.NotCancellable;
        using var notCancellable = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = "Cancelamento por erro de digitacao" });
        Assert.Equal(HttpStatusCode.Conflict, notCancellable.StatusCode);
        Assert.Contains(
            "SALE_NOT_CANCELLABLE",
            await notCancellable.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.CancelOutcome = SaleCancelOutcome.HasFiscalDocument;
        using var fiscal = await client.PostAsJsonAsync(
            "/api/v1/pdv/venda/500/cancelar",
            new { reason = "Cancelamento por erro de digitacao" });
        Assert.Equal(HttpStatusCode.Conflict, fiscal.StatusCode);
        var fiscalBody = await fiscal.Content.ReadAsStringAsync();
        Assert.Contains("SALE_HAS_FISCAL_DOCUMENT", fiscalBody, StringComparison.Ordinal);
        Assert.Contains("\"fiscalDocumentType\":1", fiscalBody, StringComparison.Ordinal);
    }

    [Fact]
    public void RepositorySqlConstantsMatchLegacyTables()
    {
        Assert.Contains("FROM caixa AS C", MySqlSaleRepository.SelectOpenCashSql, StringComparison.Ordinal);
        Assert.Contains("F.IDUSUARIO = @userId", MySqlSaleRepository.SelectOpenCashSql, StringComparison.Ordinal);
        Assert.Contains("P.IDESTOQUE", MySqlSaleRepository.SelectOpenCashSql, StringComparison.Ordinal);
        Assert.Contains("MAX(SQVENDA)", MySqlSaleRepository.SelectNextSaleNumberSql, StringComparison.Ordinal);
        Assert.Contains("FROM moeda", MySqlSaleRepository.SelectCurrenciesSql, StringComparison.Ordinal);
        Assert.Contains("FROM produto WHERE IDPRODUTO = @productId AND IDEMPRESA = @companyId", MySqlSaleRepository.SelectProductSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_composicao AS PC", MySqlSaleRepository.SelectCompositionSql, StringComparison.Ordinal);
        Assert.Contains("FROM estoque_prod", MySqlSaleRepository.SelectStockQuantitySql, StringComparison.Ordinal);
        Assert.Contains("FROM vale", MySqlSaleRepository.SelectVoucherSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO tmp_venda ", MySqlSaleRepository.InsertTmpSaleSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO tmp_venda_item", MySqlSaleRepository.InsertTmpSaleItemSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO tmp_venda_moeda", MySqlSaleRepository.InsertTmpSalePaymentSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO tmp_venda_espelho", MySqlSaleRepository.InsertTmpSaleMirrorSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO venda SELECT TMP.* FROM tmp_venda", MySqlSaleRepository.CopySaleSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO venda_item SELECT TMP.* FROM tmp_venda_item", MySqlSaleRepository.CopySaleItemsSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO venda_espelho SELECT TMP.* FROM tmp_venda_espelho", MySqlSaleRepository.CopySaleMirrorSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO venda_moeda SELECT TMP.* FROM tmp_venda_moeda", MySqlSaleRepository.CopySalePaymentsSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO estoque_prod", MySqlSaleRepository.InsertStockProductSql, StringComparison.Ordinal);
        Assert.Contains("NUQTD = NUQTD - @quantity", MySqlSaleRepository.DecreaseStockProductSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO estoquehst", MySqlSaleRepository.InsertStockHistorySql, StringComparison.Ordinal);
        Assert.Contains("UPDATE vale SET STVALE = @usedStatus", MySqlSaleRepository.UseVouchersSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM tmp_venda_moeda", MySqlSaleRepository.DeleteTmpSalePaymentsSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM tmp_venda_espelho", MySqlSaleRepository.DeleteTmpSaleMirrorSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM tmp_venda_item", MySqlSaleRepository.DeleteTmpSaleItemsSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM tmp_venda ", MySqlSaleRepository.DeleteTmpSaleSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN caixa AS C ON C.IDCAIXA = V.IDCAIXA", MySqlSaleRepository.SelectSaleForCancelSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN venda_fiscal AS VF", MySqlSaleRepository.SelectSaleFiscalSql, StringComparison.Ordinal);
        Assert.Contains("SET STVENDA = @cancelledStatus", MySqlSaleRepository.CancelSaleSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO venda_cancel", MySqlSaleRepository.InsertSaleCancellationSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN cliente AS CLI", MySqlSaleRepository.SelectSaleDetailSql, StringComparison.Ordinal);
        Assert.Contains("FROM venda_moeda AS VM", MySqlSaleRepository.SelectSalePaymentDetailSql, StringComparison.Ordinal);
        Assert.Contains("FROM produto AS P", MySqlSaleRepository.SelectProductSearchSql, StringComparison.Ordinal);
        Assert.Contains("FROM prod_barra AS PB", MySqlSaleRepository.SelectProductSearchSql, StringComparison.Ordinal);
        Assert.Contains("FROM estoque_prod AS EP", MySqlSaleRepository.SelectProductSearchSql, StringComparison.Ordinal);
        Assert.Contains("P.STPRODUTO = 1", MySqlSaleRepository.SelectProductSearchSql, StringComparison.Ordinal);
        Assert.Contains("FROM cliente AS C", MySqlSaleRepository.SelectCustomerSearchSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN clientepf AS PF", MySqlSaleRepository.SelectCustomerSearchSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN clientepj AS PJ", MySqlSaleRepository.SelectCustomerSearchSql, StringComparison.Ordinal);
        Assert.Contains("FROM vale", MySqlSaleRepository.SelectVoucherByCodeSql, StringComparison.Ordinal);
        Assert.Contains("CDBARRA = @code OR CDVALE = @code", MySqlSaleRepository.SelectVoucherByCodeSql, StringComparison.Ordinal);
        Assert.Contains("F.IDUSUARIO = @userId", MySqlSaleRepository.SelectOpenCashIdSql, StringComparison.Ordinal);
        Assert.Contains("C.IDEMPRESA = @companyId", MySqlSaleRepository.SelectOpenCashIdSql, StringComparison.Ordinal);
        Assert.Contains("V.IDCAIXA = @cashId", MySqlSaleRepository.SelectSaleIdByNumberSql, StringComparison.Ordinal);
        Assert.Contains("V.SQVENDA = @number", MySqlSaleRepository.SelectSaleIdByNumberSql, StringComparison.Ordinal);
        Assert.Equal(20, SaleRules.SearchResultLimit);
        Assert.Equal(50, SaleRules.MaximumSearchQueryLength);

        Assert.Contains("COR_BOTAO", MySqlSaleRepository.SelectCurrenciesSql, StringComparison.Ordinal);
        Assert.Contains("COR_FONTE", MySqlSaleRepository.SelectCurrenciesSql, StringComparison.Ordinal);
        Assert.Contains("TECLA_ATALHO", MySqlSaleRepository.SelectCurrenciesSql, StringComparison.Ordinal);
        Assert.Equal("#008000", MySqlSaleRepository.LegacyColorToHex("clGreen"));
        Assert.Equal("#000080", MySqlSaleRepository.LegacyColorToHex(" clNavy "));
        Assert.Equal("#ff6600", MySqlSaleRepository.LegacyColorToHex("$000066FF"));
        Assert.Equal("#00ccff", MySqlSaleRepository.LegacyColorToHex("$00FFCC00"));
        Assert.Null(MySqlSaleRepository.LegacyColorToHex(null));
        Assert.Null(MySqlSaleRepository.LegacyColorToHex("clDesconhecida"));
        Assert.Null(MySqlSaleRepository.LegacyColorToHex("$00"));
        Assert.Equal("#f0f0f0", MySqlSaleRepository.DefaultButtonColor);
        Assert.Equal("#000000", MySqlSaleRepository.DefaultFontColor);

        Assert.Equal(0, SaleRules.CancelledSaleStatus);
        Assert.Equal(3, SaleRules.CancelledEmissionStatus);
        Assert.Equal(2, SaleRules.VoucherStatusUsed);
        Assert.Equal("Composto", MySqlSaleRepository.ProductTypeLabel("2"));
        Assert.Equal("Combo", MySqlSaleRepository.ProductTypeLabel("3"));
        Assert.Equal("Indefinido", MySqlSaleRepository.ProductTypeLabel(null));
        Assert.True(MySqlSaleRepository.IsConfigValue(" s ", "S"));
        Assert.False(MySqlSaleRepository.IsConfigValue(null, "S"));
    }

    [Fact]
    public void DiscountDistributionMatchesLegacyRules()
    {
        var lines = new List<MySqlSaleRepository.SaleLine>
        {
            Line(10m),
            Line(20m)
        };

        MySqlSaleRepository.DistributeIncreaseAndDiscount(lines, 0m, 4m);

        Assert.Equal(4m, lines[0].Discount);
        Assert.Equal(0m, lines[1].Discount);
        Assert.Equal(6m, lines[0].Total);
        Assert.Equal(20m, lines[1].Total);

        lines = [Line(10m), Line(20m)];
        MySqlSaleRepository.DistributeIncreaseAndDiscount(lines, 0m, 15m);

        Assert.Equal(9.99m, lines[0].Discount);
        Assert.Equal(5.01m, lines[1].Discount);
        Assert.Equal(0.01m, lines[0].Total);
        Assert.Equal(14.99m, lines[1].Total);

        lines = [Line(10m), Line(20m)];
        MySqlSaleRepository.DistributeIncreaseAndDiscount(lines, 3.5m, 0m);

        Assert.Equal(3.5m, lines[0].Increase);
        Assert.Equal(0m, lines[1].Increase);
        Assert.Equal(13.5m, lines[0].Total);
        Assert.Equal(20m, lines[1].Total);

        lines = [Line(10m)];
        MySqlSaleRepository.DistributeIncreaseAndDiscount(lines, 0m, 0m);
        Assert.Equal(0m, lines[0].Discount);
        Assert.Equal(10m, lines[0].Total);
    }

    private static MySqlSaleRepository.SaleLine Line(decimal amount) =>
        new(1, "Produto", amount, 1m, 0m, 0m, 0m, 0m, 0m)
        {
            Amount = amount,
            Total = amount
        };

    private static object ValidPayload() => new
    {
        items = new[] { new { productId = 402L, quantity = 1m } },
        payments = new[] { new { currencyId = 101L, amount = 10m } }
    };

    private static object PayloadWithIncrease(decimal increase) => new
    {
        items = new[] { new { productId = 402L, quantity = 1m } },
        payments = new[] { new { currencyId = 101L, amount = 10m } },
        increase
    };

    private static object PayloadWithDiscount(decimal discount) => new
    {
        items = new[] { new { productId = 402L, quantity = 1m } },
        payments = new[] { new { currencyId = 101L, amount = 10m } },
        discount
    };

    private HttpClient CreateAuthorizedClient(
        string application,
        string permission) =>
        CreateAuthorizedClient(
            application,
            new[] { permission },
            includeActorClaims: true,
            includeUserName: false);

    private HttpClient CreateAuthorizedClient(
        string application,
        string[] permissions,
        bool includeActorClaims = true,
        bool includeUserName = false)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(application, permissions, includeActorClaims, includeUserName));
        return client;
    }

    private static string CreateToken(
        string application,
        string[] permissions,
        bool includeActorClaims,
        bool includeUserName = false)
    {
        var claims = new List<Claim> { new("application", application) };
        foreach (var permission in permissions)
        {
            claims.Add(new Claim("permission", permission));
        }

        if (includeActorClaims)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
            claims.Add(new Claim("company_id", "1"));
        }

        if (includeUserName)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.UniqueName, "FABIO"));
        }

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(PdvApiFactory.TestSigningKey));
        var token = new JwtSecurityToken(
            PdvApiFactory.TestIssuer,
            PdvApiFactory.TestAudience,
            claims,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class SaleUnconfiguredApiTests : IClassFixture<PdvUnconfiguredApiFactory>
{
    private readonly PdvUnconfiguredApiFactory _factory;

    public SaleUnconfiguredApiTests(PdvUnconfiguredApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SaleEndpointsReturn503WhenLegacyConnectionIsMissing()
    {
        var claims = new[]
        {
            new Claim("application", "PDV"),
            new Claim("permission", SaleEndpoint.CompleteSaleTag),
            new Claim(JwtRegisteredClaimNames.Sub, "9"),
            new Claim("company_id", "1")
        };
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(PdvApiFactory.TestSigningKey));
        var token = new JwtSecurityToken(
            PdvApiFactory.TestIssuer,
            PdvApiFactory.TestAudience,
            claims,
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            new JwtSecurityTokenHandler().WriteToken(token));

        using var lookups = await client.GetAsync("/api/v1/pdv/venda/lookups");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, lookups.StatusCode);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await lookups.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }
}
