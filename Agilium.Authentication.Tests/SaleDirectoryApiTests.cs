using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Sales;
using Agilium.Manager.Application.Sales;
using Agilium.Manager.Infrastructure.Sales;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class SaleDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestSaleRepository _repository;

    public SaleDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestSaleRepository)_factory.Services.GetRequiredService<ISaleRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEverySaleEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/sales");
        using var detail = await client.GetAsync("/api/v1/sales/9001");
        using var items = await client.GetAsync("/api/v1/sales/9001/items");
        using var payments = await client.GetAsync("/api/v1/sales/9001/payments");
        using var fiscal = await client.GetAsync("/api/v1/sales/9001/fiscal");
        using var receipt = await client.GetAsync("/api/v1/sales/9001/receipt");
        using var cancel = await client.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = "Justificativa longa o suficiente" });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, items.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, payments.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, fiscal.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, receipt.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, cancel.StatusCode);
    }

    [Fact]
    public async Task CancelRequiresExactTagAndUpdatesSale()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = "Cancelamento solicitado pelo cliente" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var wrongTag = CreateAuthorizedClient("TAG:21600");
        using var wrongCancel = await wrongTag.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = "Cancelamento solicitado pelo cliente" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongCancel.StatusCode);

        using var canceller = CreateAuthorizedClient(SaleEndpoint.CancelSaleTag);
        using var cancelled = await canceller.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = "  Cancelamento solicitado pelo cliente  " });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var body = await cancelled.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.Equal("9001", json.RootElement.GetProperty("id").GetString());

        using var detail = await canceller.GetAsync("/api/v1/sales/9001");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal(0, root.GetProperty("status").GetInt32());
        Assert.Equal(3, root.GetProperty("emissionStatus").GetInt32());
        Assert.Equal("tester", root.GetProperty("cancelledBy").GetString());
        Assert.Equal(
            "Cancelamento solicitado pelo cliente",
            root.GetProperty("cancelReason").GetString());
    }

    [Fact]
    public async Task ListReturnsProjectionWithSearchFiltersAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var list = await client.GetAsync("/api/v1/sales");
        var body = await list.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(4, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(4, items.GetArrayLength());
        Assert.Equal("9004", items[0].GetProperty("id").GetString());
        Assert.Equal(4, items[0].GetProperty("number").GetInt32());
        Assert.Equal(1, items[0].GetProperty("emissionStatus").GetInt32());
        Assert.Equal(4184, items[0].GetProperty("fiscalNumber").GetInt32());
        Assert.Equal(1, items[0].GetProperty("fiscalDocumentType").GetInt32());
        Assert.Equal(40, items[0].GetProperty("total").GetDouble());
        Assert.Equal(40, items[0].GetProperty("netTotal").GetDouble());
        Assert.Equal(2392, items[0].GetProperty("registerNumber").GetInt32());
        Assert.Equal(1, items[0].GetProperty("registerStatus").GetInt32());
        Assert.Equal("Ana", items[0].GetProperty("operatorName").GetString());
        Assert.Equal("PDV001", items[0].GetProperty("pointOfSaleName").GetString());

        Assert.Equal("9001", items[3].GetProperty("id").GetString());
        Assert.Equal("Maria da Silva", items[3].GetProperty("customerName").GetString());
        Assert.Equal("12345678909", items[3].GetProperty("customerDocument").GetString());
        Assert.Equal(10, items[3].GetProperty("amount").GetDouble());
        Assert.Equal(1, items[3].GetProperty("increase").GetDouble());
        Assert.Equal(0.5, items[3].GetProperty("discount").GetDouble());
        Assert.Equal(10.5, items[3].GetProperty("total").GetDouble());
        Assert.Equal(10.5, items[3].GetProperty("netTotal").GetDouble());

        using var searchCustomer = await client.GetAsync("/api/v1/sales?search=maria");
        using var searchCustomerJson = JsonDocument.Parse(
            await searchCustomer.Content.ReadAsStringAsync());
        Assert.Equal(1, searchCustomerJson.RootElement.GetProperty("totalCount").GetInt64());

        using var searchFiscal = await client.GetAsync("/api/v1/sales?search=4184");
        using var searchFiscalJson = JsonDocument.Parse(
            await searchFiscal.Content.ReadAsStringAsync());
        Assert.Equal(1, searchFiscalJson.RootElement.GetProperty("totalCount").GetInt64());

        using var searchProduct = await client.GetAsync("/api/v1/sales?search=etanol");
        using var searchProductJson = JsonDocument.Parse(
            await searchProduct.Content.ReadAsStringAsync());
        Assert.Equal(1, searchProductJson.RootElement.GetProperty("totalCount").GetInt64());

        using var searchPdv = await client.GetAsync("/api/v1/sales?search=PDV002");
        using var searchPdvJson = JsonDocument.Parse(await searchPdv.Content.ReadAsStringAsync());
        Assert.Equal(2, searchPdvJson.RootElement.GetProperty("totalCount").GetInt64());

        using var cancelled = await client.GetAsync("/api/v1/sales?status=0");
        using var cancelledJson = JsonDocument.Parse(await cancelled.Content.ReadAsStringAsync());
        Assert.Equal(1, cancelledJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "9003",
            cancelledJson.RootElement.GetProperty("items")[0].GetProperty("id").GetString());

        using var notIssued = await client.GetAsync("/api/v1/sales?emission=0");
        using var notIssuedJson = JsonDocument.Parse(await notIssued.Content.ReadAsStringAsync());
        Assert.Equal(2, notIssuedJson.RootElement.GetProperty("totalCount").GetInt64());

        using var issued = await client.GetAsync("/api/v1/sales?emission=1");
        using var issuedJson = JsonDocument.Parse(await issued.Content.ReadAsStringAsync());
        Assert.Equal(1, issuedJson.RootElement.GetProperty("totalCount").GetInt64());

        using var nfe = await client.GetAsync("/api/v1/sales?documentType=2");
        using var nfeJson = JsonDocument.Parse(await nfe.Content.ReadAsStringAsync());
        Assert.Equal(0, nfeJson.RootElement.GetProperty("totalCount").GetInt64());

        using var period = await client.GetAsync("/api/v1/sales?from=2024-04-02&to=2024-04-03");
        using var periodJson = JsonDocument.Parse(await period.Content.ReadAsStringAsync());
        Assert.Equal(2, periodJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "9003",
            periodJson.RootElement.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.Equal(
            "9002",
            periodJson.RootElement.GetProperty("items")[1].GetProperty("id").GetString());

        using var secondPage = await client.GetAsync("/api/v1/sales?page=2&pageSize=2");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(4, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, secondPageJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "9002",
            secondPageJson.RootElement.GetProperty("items")[0].GetProperty("id").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=2",
                     "?emission=4",
                     "?documentType=3",
                     "?from=01/04/2024",
                     "?to=2024-13-01",
                     "?from=2024-04-05&to=2024-04-01",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/sales" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailReturnsSaleAndMapsNotFoundAndInvalidId()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/sales/9001");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(1, root.GetProperty("number").GetInt32());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal("Maria da Silva", root.GetProperty("customerName").GetString());
        Assert.Equal(10.5, root.GetProperty("total").GetDouble());
        Assert.Equal(10.5, root.GetProperty("netTotal").GetDouble());
        Assert.Equal(2392, root.GetProperty("registerNumber").GetInt32());
        Assert.Equal(1, root.GetProperty("registerStatus").GetInt32());
        Assert.Equal("Ana", root.GetProperty("operatorName").GetString());
        Assert.Equal("PDV001", root.GetProperty("pointOfSaleName").GetString());
        Assert.Equal(1, root.GetProperty("turnNumber").GetInt32());
        Assert.Equal(1, root.GetProperty("fiscalDocumentType").GetInt32());
        Assert.Equal(0, root.GetProperty("emissionStatus").GetInt32());
        Assert.Equal(1, root.GetProperty("origin").GetInt32());

        using var cancelled = await client.GetAsync("/api/v1/sales/9003");
        using var cancelledJson = JsonDocument.Parse(await cancelled.Content.ReadAsStringAsync());
        Assert.Equal(0, cancelledJson.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("tester", cancelledJson.RootElement.GetProperty("cancelledBy").GetString());
        Assert.Equal(
            "Cancelamento de teste legado",
            cancelledJson.RootElement.GetProperty("cancelReason").GetString());

        using var missing = await client.GetAsync("/api/v1/sales/99999");
        var missingBody = await missing.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("SALE_NOT_FOUND", missingBody, StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/sales/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var invalidBody = await invalid.Content.ReadAsStringAsync();
        Assert.Contains("saleId", invalidBody, StringComparison.Ordinal);

        using var anonymous = CreateAuthorizedClient("TAG:1011", includeActorClaims: false);
        using var forbidden = await anonymous.GetAsync("/api/v1/sales/9001");
        var forbiddenBody = await forbidden.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains("ACTOR_NOT_IDENTIFIED", forbiddenBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ItemsReturnProjectionWithSearchPaginationAndNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/sales/9001/items");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("90011", items[0].GetProperty("id").GetString());
        Assert.Equal(1, items[0].GetProperty("sequence").GetInt32());
        Assert.Equal("000001", items[0].GetProperty("productCode").GetString());
        Assert.Equal("Gasolina Comum", items[0].GetProperty("productName").GetString());
        Assert.Equal(5, items[0].GetProperty("unitPrice").GetDouble());
        Assert.Equal(1, items[0].GetProperty("quantity").GetDouble());
        Assert.Equal(5, items[0].GetProperty("itemAmount").GetDouble());
        Assert.Equal(5, items[0].GetProperty("total").GetDouble());
        Assert.Equal(4, items[0].GetProperty("averageCost").GetDouble());
        Assert.Equal(1, items[0].GetProperty("status").GetInt32());
        Assert.Equal(2, items[1].GetProperty("status").GetInt32());

        using var search = await client.GetAsync("/api/v1/sales/9001/items?search=etanol");
        using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());

        using var firstPage = await client.GetAsync("/api/v1/sales/9001/items?page=1&pageSize=1");
        using var firstPageJson = JsonDocument.Parse(await firstPage.Content.ReadAsStringAsync());
        Assert.Equal(2, firstPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, firstPageJson.RootElement.GetProperty("items").GetArrayLength());

        using var secondPage = await client.GetAsync("/api/v1/sales/9001/items?page=2&pageSize=1");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(
            "90012",
            secondPageJson.RootElement.GetProperty("items")[0].GetProperty("id").GetString());

        using var missing = await client.GetAsync("/api/v1/sales/99999/items");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidPage = await client.GetAsync("/api/v1/sales/9001/items?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);

        using var invalidSearch = await client.GetAsync(
            "/api/v1/sales/9001/items?search=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, invalidSearch.StatusCode);

        using var invalidId = await client.GetAsync("/api/v1/sales/abc/items");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task PaymentsReturnProjectionAndNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/sales/9001/payments");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetArrayLength());
        var payment = json.RootElement[0];
        Assert.Equal("90013", payment.GetProperty("id").GetString());
        Assert.Equal("1", payment.GetProperty("currencyId").GetString());
        Assert.Equal("DINHEIRO", payment.GetProperty("currencyName").GetString());
        Assert.Equal(10.5, payment.GetProperty("paid").GetDouble());
        Assert.Equal(0, payment.GetProperty("change").GetDouble());
        Assert.Equal(1, payment.GetProperty("installments").GetInt32());

        using var empty = await client.GetAsync("/api/v1/sales/9002/payments");
        using var emptyJson = JsonDocument.Parse(await empty.Content.ReadAsStringAsync());
        Assert.Equal(0, emptyJson.RootElement.GetArrayLength());

        using var missing = await client.GetAsync("/api/v1/sales/99999/payments");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task FiscalReturnsInfoOrEmptyAndNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var issued = await client.GetAsync("/api/v1/sales/9004/fiscal");
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        using var issuedJson = JsonDocument.Parse(await issued.Content.ReadAsStringAsync());
        Assert.Equal(1, issuedJson.RootElement.GetProperty("documentType").GetInt32());
        Assert.Equal(1, issuedJson.RootElement.GetProperty("fiscalStatus").GetInt32());
        Assert.Equal(4184, issuedJson.RootElement.GetProperty("fiscalNumber").GetInt32());
        Assert.Equal("1", issuedJson.RootElement.GetProperty("fiscalSeries").GetString());
        Assert.True(issuedJson.RootElement.GetProperty("hasXml").GetBoolean());

        using var none = await client.GetAsync("/api/v1/sales/9001/fiscal");
        Assert.Equal(HttpStatusCode.OK, none.StatusCode);
        using var noneJson = JsonDocument.Parse(await none.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, noneJson.RootElement.GetProperty("documentType").ValueKind);
        Assert.False(noneJson.RootElement.GetProperty("hasXml").GetBoolean());

        using var missing = await client.GetAsync("/api/v1/sales/99999/fiscal");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task ReceiptReturnsTextAndNotFoundCodes()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/sales/9001/receipt");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("CUPOM VENDA 1", json.RootElement.GetProperty("text").GetString());

        using var noReceipt = await client.GetAsync("/api/v1/sales/9002/receipt");
        var noReceiptBody = await noReceipt.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.NotFound, noReceipt.StatusCode);
        Assert.Contains("SALE_RECEIPT_NOT_FOUND", noReceiptBody, StringComparison.Ordinal);

        using var missing = await client.GetAsync("/api/v1/sales/99999/receipt");
        var missingBody = await missing.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("SALE_NOT_FOUND", missingBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancelValidatesReasonAndSaleState()
    {
        using var client = CreateAuthorizedClient(SaleEndpoint.CancelSaleTag);

        using var emptyReason = await client.PostAsJsonAsync("/api/v1/sales/9001/cancel", new { });
        Assert.Equal(HttpStatusCode.BadRequest, emptyReason.StatusCode);
        Assert.Contains("reason", await emptyReason.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var shortReason = await client.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = "curto" });
        Assert.Equal(HttpStatusCode.BadRequest, shortReason.StatusCode);

        using var longReason = await client.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = new string('a', SaleEndpoint.MaximumCancelReasonLength + 1) });
        Assert.Equal(HttpStatusCode.BadRequest, longReason.StatusCode);

        using var cancelledSale = await client.PostAsJsonAsync(
            "/api/v1/sales/9003/cancel",
            new { reason = "Cancelamento repetido de venda" });
        Assert.Equal(HttpStatusCode.Conflict, cancelledSale.StatusCode);
        Assert.Contains(
            "SALE_NOT_ACTIVE",
            await cancelledSale.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var closedRegister = await client.PostAsJsonAsync(
            "/api/v1/sales/9002/cancel",
            new { reason = "Cancelamento com caixa fechado" });
        Assert.Equal(HttpStatusCode.Conflict, closedRegister.StatusCode);
        Assert.Contains(
            "SALE_CASH_REGISTER_CLOSED",
            await closedRegister.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var fiscalSale = await client.PostAsJsonAsync(
            "/api/v1/sales/9004/cancel",
            new { reason = "Cancelamento de venda com NFC-e" });
        Assert.Equal(HttpStatusCode.Conflict, fiscalSale.StatusCode);
        Assert.Contains(
            "SALE_HAS_FISCAL_DOCUMENT",
            await fiscalSale.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PostAsJsonAsync(
            "/api/v1/sales/99999/cancel",
            new { reason = "Cancelamento de venda inexistente" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await client.PostAsJsonAsync(
            "/api/v1/sales/abc/cancel",
            new { reason = "Cancelamento de venda inválida" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);

        using var anonymous = CreateAuthorizedClient(
            SaleEndpoint.CancelSaleTag,
            includeActorClaims: false);
        using var forbidden = await anonymous.PostAsJsonAsync(
            "/api/v1/sales/9001/cancel",
            new { reason = "Cancelamento sem ator identificado" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public void SaleQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlSaleRepository.SelectPageSql,
            MySqlSaleRepository.CountSql,
            MySqlSaleRepository.SelectByIdSql,
            MySqlSaleRepository.SelectSaleExistsSql,
            MySqlSaleRepository.SelectItemsSql,
            MySqlSaleRepository.CountItemsSql,
            MySqlSaleRepository.SelectPaymentsSql,
            MySqlSaleRepository.SelectFiscalSql,
            MySqlSaleRepository.SelectReceiptSql,
            MySqlSaleRepository.SelectForUpdateSql,
            MySqlSaleRepository.SelectFiscalCountSql,
            MySqlSaleRepository.SelectUuidShortSql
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
        }

        string[] writeStatements =
        [
            MySqlSaleRepository.CancelSaleSql,
            MySqlSaleRepository.InsertCancelSql,
            MySqlSaleRepository.ReactivateVouchersSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM venda AS v", MySqlSaleRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains(
            "INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId",
            MySqlSaleRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY v.DTHRVENDA DESC, c.SQCAIXA DESC",
            MySqlSaleRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlSaleRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains("STITEM = 2", MySqlSaleRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains(
            "LEFT JOIN venda_cancel AS canc ON canc.IDVENDA = v.IDVENDA",
            MySqlSaleRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "WHERE v.IDVENDA = @saleId AND c.IDEMPRESA = @companyId LIMIT 1",
            MySqlSaleRepository.SelectByIdSql,
            StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", MySqlSaleRepository.SelectForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("FROM venda_fiscal WHERE IDVENDA = @saleId", MySqlSaleRepository.SelectFiscalCountSql, StringComparison.Ordinal);
        Assert.Contains("INTO venda_cancel", MySqlSaleRepository.InsertCancelSql, StringComparison.Ordinal);
        Assert.Contains("STVALE = @activeVoucherStatus", MySqlSaleRepository.ReactivateVouchersSql, StringComparison.Ordinal);
        Assert.Contains(
            "UPDATE vale SET STVALE",
            MySqlSaleRepository.ReactivateVouchersSql,
            StringComparison.Ordinal);
        Assert.Contains("STVENDA = @cancelledStatus", MySqlSaleRepository.CancelSaleSql, StringComparison.Ordinal);
        Assert.Contains("FROM venda_moeda AS vm", MySqlSaleRepository.SelectPaymentsSql, StringComparison.Ordinal);
        Assert.Contains("FROM venda_espelho AS ve", MySqlSaleRepository.SelectReceiptSql, StringComparison.Ordinal);
        Assert.Equal(
            "%a\\%\\_\\\\b%",
            MySqlSaleRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlSaleRepository.BuildSearchPattern("  "));
        Assert.Equal("TAG:2160", SaleEndpoint.CancelSaleTag);
        Assert.Equal(15, SaleEndpoint.MinimumCancelReasonLength);
        Assert.Equal(500, SaleEndpoint.MaximumCancelReasonLength);
        Assert.Equal(20, SaleEndpoint.DefaultPageSize);
        Assert.Equal(100, SaleEndpoint.MaximumPageSize);
        Assert.Equal(50, SaleEndpoint.DefaultItemPageSize);
        Assert.Equal(100, SaleEndpoint.MaximumItemPageSize);
    }

    private HttpClient CreateAuthorizedClient(string permission, bool includeActorClaims = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission, includeActorClaims));
        return client;
    }

    private static string CreateToken(string permission, bool includeActorClaims)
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
