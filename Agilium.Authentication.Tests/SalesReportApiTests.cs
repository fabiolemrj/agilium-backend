using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Reports;
using Agilium.Manager.Application.Reports;
using Agilium.Manager.Infrastructure.Reports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class SalesReportApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestSalesReportRepository _repository;

    private const string Period = "dateFrom=2026-12-01&dateTo=2026-12-31";

    public SalesReportApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestSalesReportRepository)_factory.Services
            .GetRequiredService<ISalesReportRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEverySalesReportEndpoint()
    {
        using var client = _factory.CreateClient();

        using var simplified = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period);
        using var detailed = await client.GetAsync("/api/v1/reports/sales/detailed?" + Period);
        using var lookups = await client.GetAsync("/api/v1/reports/sales/lookups");

        Assert.Equal(HttpStatusCode.Unauthorized, simplified.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detailed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
    }

    [Fact]
    public async Task EachReportRequiresItsOwnExactTagAndLookupsRequireViewTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenSimplified = await viewer.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period);
        using var forbiddenDetailed = await viewer.GetAsync(
            "/api/v1/reports/sales/detailed?" + Period);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenSimplified.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDetailed.StatusCode);

        using var lookups = await viewer.GetAsync("/api/v1/reports/sales/lookups");
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);

        using var simplifiedClient = CreateAuthorizedClient(SalesReportEndpoint.SimplifiedTag);
        using var simplified = await simplifiedClient.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period);
        using var crossReport = await simplifiedClient.GetAsync(
            "/api/v1/reports/sales/detailed?" + Period);
        Assert.Equal(HttpStatusCode.OK, simplified.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crossReport.StatusCode);

        using var detailedClient = CreateAuthorizedClient(SalesReportEndpoint.DetailedTag);
        using var detailed = await detailedClient.GetAsync(
            "/api/v1/reports/sales/detailed?" + Period);
        using var crossReport2 = await detailedClient.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period);
        Assert.Equal(HttpStatusCode.OK, detailed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crossReport2.StatusCode);

        using var wrongTag = CreateAuthorizedClient(SalesReportEndpoint.DetailedTag + "0");
        using var wrongDetailed = await wrongTag.GetAsync(
            "/api/v1/reports/sales/detailed?" + Period);
        Assert.Equal(HttpStatusCode.Forbidden, wrongDetailed.StatusCode);
    }

    [Fact]
    public async Task SimplifiedReturnsReportProjectionWithoutDetails()
    {
        using var client = CreateAuthorizedClient(SalesReportEndpoint.SimplifiedTag);

        using var response = await client.GetAsync("/api/v1/reports/sales/simplified?" + Period);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("2026-12-01", root.GetProperty("dateFrom").GetString());
        Assert.Equal("2026-12-31", root.GetProperty("dateTo").GetString());
        Assert.Equal("Empresa Teste", root.GetProperty("companyName").GetString());
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(50, root.GetProperty("pageSize").GetInt32());

        var summary = root.GetProperty("summary");
        Assert.Equal(3, summary.GetProperty("count").GetInt64());
        Assert.Equal(180m, summary.GetProperty("amount").GetDecimal());
        Assert.Equal(5m, summary.GetProperty("increase").GetDecimal());
        Assert.Equal(3m, summary.GetProperty("discount").GetDecimal());
        Assert.Equal(182m, summary.GetProperty("total").GetDecimal());
        Assert.Equal(10m, summary.GetProperty("returned").GetDecimal());
        Assert.Equal(172m, summary.GetProperty("netTotal").GetDecimal());

        var currencies = root.GetProperty("currencies");
        Assert.Equal(2, currencies.GetArrayLength());
        Assert.Equal("DINHEIRO", currencies[0].GetProperty("currencyName").GetString());
        Assert.Equal(110m, currencies[0].GetProperty("total").GetDecimal());
        Assert.Equal("PIX", currencies[1].GetProperty("currencyName").GetString());
        Assert.Equal(72m, currencies[1].GetProperty("total").GetDecimal());

        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        var first = items[0];
        Assert.Equal("803", first.GetProperty("saleId").GetString());
        Assert.Equal(14, first.GetProperty("number").GetInt32());
        Assert.Equal("2026-12-22T09:00:00", first.GetProperty("soldAt").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal(30m, first.GetProperty("amount").GetDecimal());
        Assert.Equal(0m, first.GetProperty("increase").GetDecimal());
        Assert.Equal(1m, first.GetProperty("discount").GetDecimal());
        Assert.Equal(29m, first.GetProperty("total").GetDecimal());
        Assert.Equal(0m, first.GetProperty("returned").GetDecimal());
        Assert.Equal(29m, first.GetProperty("netTotal").GetDecimal());
        Assert.Equal(2388, first.GetProperty("registerNumber").GetInt32());
        Assert.Equal("Maria", first.GetProperty("operatorName").GetString());
        Assert.Equal("PDV001", first.GetProperty("pointOfSaleName").GetString());
        Assert.Equal("Cliente B", first.GetProperty("customerName").GetString());
        Assert.Equal(1, first.GetProperty("turnNumber").GetInt32());
        Assert.Empty(first.GetProperty("items").EnumerateArray());
        Assert.Empty(first.GetProperty("payments").EnumerateArray());

        var second = items[1];
        Assert.Equal("802", second.GetProperty("saleId").GetString());
        Assert.Equal(0, second.GetProperty("status").GetInt32());
        Assert.Equal("Administrador", second.GetProperty("cancelledBy").GetString());
        Assert.Equal("2026-12-21T12:00:00", second.GetProperty("cancelledAt").GetString());

        var third = items[2];
        Assert.Equal("801", third.GetProperty("saleId").GetString());
        Assert.Equal(10m, third.GetProperty("returned").GetDecimal());
        Assert.Equal(93m, third.GetProperty("netTotal").GetDecimal());
        Assert.Equal("Cliente A", third.GetProperty("customerName").GetString());
        Assert.Equal("12345678900", third.GetProperty("customerDocument").GetString());
        Assert.Empty(third.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task DetailedIncludesItemsAndPaymentsPerSale()
    {
        using var client = CreateAuthorizedClient(SalesReportEndpoint.DetailedTag);

        using var response = await client.GetAsync("/api/v1/reports/sales/detailed?" + Period);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());

        var items = root.GetProperty("items");
        var last = items[2];
        Assert.Equal("801", last.GetProperty("saleId").GetString());

        var saleItems = last.GetProperty("items");
        Assert.Equal(2, saleItems.GetArrayLength());
        Assert.Equal(1, saleItems[0].GetProperty("sequence").GetInt32());
        Assert.Equal("Café", saleItems[0].GetProperty("productName").GetString());
        Assert.Equal(10m, saleItems[0].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(2m, saleItems[0].GetProperty("quantity").GetDecimal());
        Assert.Equal(20m, saleItems[0].GetProperty("total").GetDecimal());
        Assert.Equal(1, saleItems[0].GetProperty("status").GetInt32());
        Assert.Equal(2, saleItems[1].GetProperty("sequence").GetInt32());
        Assert.Equal("Açúcar", saleItems[1].GetProperty("productName").GetString());

        var payments = last.GetProperty("payments");
        Assert.Equal(2, payments.GetArrayLength());
        Assert.Equal("DINHEIRO", payments[0].GetProperty("currencyName").GetString());
        Assert.Equal(60m, payments[0].GetProperty("amount").GetDecimal());
        Assert.Equal("PIX", payments[1].GetProperty("currencyName").GetString());
        Assert.Equal(43m, payments[1].GetProperty("amount").GetDecimal());

        var first = items[0];
        Assert.Single(first.GetProperty("items").EnumerateArray());
        Assert.Single(first.GetProperty("payments").EnumerateArray());
    }

    [Fact]
    public async Task FiltersEmployeeTurnStatusAndPaginationAreApplied()
    {
        using var client = CreateAuthorizedClient(SalesReportEndpoint.SimplifiedTag);

        using var byEmployee = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&employeeId=11");
        using var byEmployeeJson = JsonDocument.Parse(await byEmployee.Content.ReadAsStringAsync());
        Assert.Equal(2, byEmployeeJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, byEmployeeJson.RootElement.GetProperty("summary")
            .GetProperty("count").GetInt64());
        Assert.Equal(130m, byEmployeeJson.RootElement.GetProperty("summary")
            .GetProperty("amount").GetDecimal());

        using var byTurn = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&turnNumber=2");
        using var byTurnJson = JsonDocument.Parse(await byTurn.Content.ReadAsStringAsync());
        Assert.Equal(1, byTurnJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("802", byTurnJson.RootElement.GetProperty("items")[0]
            .GetProperty("saleId").GetString());

        using var turnZero = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&turnNumber=0");
        using var turnZeroJson = JsonDocument.Parse(await turnZero.Content.ReadAsStringAsync());
        Assert.Equal(3, turnZeroJson.RootElement.GetProperty("totalCount").GetInt64());

        using var activeOnly = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&status=1");
        using var activeJson = JsonDocument.Parse(await activeOnly.Content.ReadAsStringAsync());
        Assert.Equal(2, activeJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, activeJson.RootElement.GetProperty("summary")
            .GetProperty("count").GetInt64());

        using var cancelledOnly = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&status=0");
        using var cancelledJson = JsonDocument.Parse(await cancelledOnly.Content.ReadAsStringAsync());
        Assert.Equal(1, cancelledJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("802", cancelledJson.RootElement.GetProperty("items")[0]
            .GetProperty("saleId").GetString());

        using var bothStatuses = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&status=0,1");
        using var bothJson = JsonDocument.Parse(await bothStatuses.Content.ReadAsStringAsync());
        Assert.Equal(3, bothJson.RootElement.GetProperty("totalCount").GetInt64());

        using var secondPage = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&page=2&pageSize=2");
        using var secondJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        var secondRoot = secondJson.RootElement;
        Assert.Equal(3, secondRoot.GetProperty("totalCount").GetInt64());
        Assert.Equal(3, secondRoot.GetProperty("summary").GetProperty("count").GetInt64());
        Assert.Equal(1, secondRoot.GetProperty("items").GetArrayLength());
        Assert.Equal("801", secondRoot.GetProperty("items")[0]
            .GetProperty("saleId").GetString());
        Assert.Equal(2, secondRoot.GetProperty("page").GetInt32());
        Assert.Equal(2, secondRoot.GetProperty("pageSize").GetInt32());

        using var beyond = await client.GetAsync(
            "/api/v1/reports/sales/simplified?" + Period + "&page=5&pageSize=2");
        using var beyondJson = JsonDocument.Parse(await beyond.Content.ReadAsStringAsync());
        Assert.Equal(0, beyondJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(3, beyondJson.RootElement.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task EmptyPeriodReturnsZeroedSummaryAndNoRows()
    {
        using var client = CreateAuthorizedClient(SalesReportEndpoint.SimplifiedTag);

        using var response = await client.GetAsync(
            "/api/v1/reports/sales/simplified?dateFrom=2025-01-01&dateTo=2025-01-31");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, root.GetProperty("totalCount").GetInt64());
        Assert.Equal(0, root.GetProperty("summary").GetProperty("count").GetInt64());
        Assert.Equal(0m, root.GetProperty("summary").GetProperty("netTotal").GetDecimal());
        Assert.Empty(root.GetProperty("currencies").EnumerateArray());
        Assert.Empty(root.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task QueryIsValidated()
    {
        using var client = CreateAuthorizedClient(SalesReportEndpoint.DetailedTag);

        foreach (var query in new[]
                 {
                     string.Empty,
                     "?dateFrom=2026-12-01",
                     "?dateTo=2026-12-31",
                     "?dateFrom=2026-13-01&dateTo=2026-12-31",
                     "?dateFrom=2026-12-31&dateTo=2026-12-01",
                     "?" + Period + "&employeeId=abc",
                     "?" + Period + "&employeeId=0",
                     "?" + Period + "&turnNumber=-1",
                     "?" + Period + "&turnNumber=abc",
                     "?" + Period + "&status=2",
                     "?" + Period + "&status=1,x",
                     "?" + Period + "&page=0",
                     "?" + Period + "&pageSize=101"
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/reports/sales/detailed" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task LookupsReturnActiveEmployees()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/reports/sales/lookups");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var employees = json.RootElement.GetProperty("employees");
        Assert.Equal(2, employees.GetArrayLength());
        Assert.Equal("11", employees[0].GetProperty("employeeId").GetString());
        Assert.Equal("Maria", employees[0].GetProperty("name").GetString());
        Assert.Equal("12", employees[1].GetProperty("employeeId").GetString());
    }

    [Fact]
    public void RepositorySqlStatementsAndRulesMatchLegacy()
    {
        string[] readStatements =
        [
            MySqlSalesReportRepository.ReportFromClause,
            MySqlSalesReportRepository.CurrencyFromClause,
            MySqlSalesReportRepository.ReportWhereClause,
            MySqlSalesReportRepository.SelectPagePrefix,
            MySqlSalesReportRepository.SelectSummaryPrefix,
            MySqlSalesReportRepository.SelectCurrenciesPrefix,
            MySqlSalesReportRepository.SelectItemsPrefix,
            MySqlSalesReportRepository.SelectPaymentsPrefix,
            MySqlSalesReportRepository.SelectEmployeesSql,
            MySqlSalesReportRepository.SelectCompanyNameSql
        ];

        foreach (var statement in readStatements)
        {
            if (!string.Equals(
                    statement,
                    MySqlSalesReportRepository.SelectPaymentsPrefix,
                    StringComparison.Ordinal))
            {
                Assert.Contains("@", statement, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            if (!string.Equals(
                    statement,
                    MySqlSalesReportRepository.SelectPagePrefix,
                    StringComparison.Ordinal))
            {
                Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
            }
        }

        Assert.Contains("INNER JOIN caixa AS c ON c.IDCAIXA = v.IDCAIXA AND c.IDEMPRESA = @companyId", MySqlSalesReportRepository.ReportFromClause, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN cliente AS l ON l.IDCLIENTE = v.IDCLIENTE", MySqlSalesReportRepository.ReportFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC", MySqlSalesReportRepository.ReportFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN turno AS t ON t.IDTURNO = c.IDTURNO", MySqlSalesReportRepository.ReportFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN pdv AS p ON p.IDPDV = c.IDPDV", MySqlSalesReportRepository.ReportFromClause, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN venda_cancel AS vc ON v.IDVENDA = vc.IDVENDA", MySqlSalesReportRepository.ReportFromClause, StringComparison.Ordinal);
        Assert.Contains("AND v.DTHRVENDA >= @dateFrom", MySqlSalesReportRepository.ReportWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND v.DTHRVENDA < @dateTo", MySqlSalesReportRepository.ReportWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND (@employeeId IS NULL OR c.IDFUNC = @employeeId)", MySqlSalesReportRepository.ReportWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND (@turnNumber IS NULL OR t.NUTURNO = @turnNumber)", MySqlSalesReportRepository.ReportWhereClause, StringComparison.Ordinal);
        Assert.Contains("VI.STITEM = 2", MySqlSalesReportRepository.SelectPagePrefix, StringComparison.Ordinal);
        Assert.Contains("ORDER BY v.DTHRVENDA DESC, c.SQCAIXA DESC, v.SQVENDA DESC", MySqlSalesReportRepository.PageOrderAndLimitClause, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlSalesReportRepository.PageOrderAndLimitClause, StringComparison.Ordinal);
        Assert.Contains("COALESCE(SUM(v.VLVENDA), 0)", MySqlSalesReportRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("COALESCE(SUM(v.VLACRES), 0)", MySqlSalesReportRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("COALESCE(SUM(v.VLDESC), 0)", MySqlSalesReportRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("COALESCE(SUM(v.VLTOTAL), 0)", MySqlSalesReportRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("SUM(vm.VLPAGO - vm.VLTROCO)", MySqlSalesReportRepository.SelectCurrenciesPrefix, StringComparison.Ordinal);
        Assert.Contains("GROUP BY m.DSMOEDA ORDER BY m.DSMOEDA", MySqlSalesReportRepository.CurrenciesGroupAndOrderClause, StringComparison.Ordinal);
        Assert.Contains("WHERE i.STITEM = @activeItemStatus", MySqlSalesReportRepository.SelectItemsPrefix, StringComparison.Ordinal);
        Assert.Contains("AND i.IDVENDA IN", MySqlSalesReportRepository.ItemsSaleFilterClause, StringComparison.Ordinal);
        Assert.Contains("WHERE vm.IDVENDA IN", MySqlSalesReportRepository.SelectPaymentsPrefix, StringComparison.Ordinal);
        Assert.Contains("WHERE STFUNC = 1 AND IDEMPRESA = @companyId ORDER BY NMFUNC", MySqlSalesReportRepository.SelectEmployeesSql, StringComparison.Ordinal);
        Assert.Contains("FROM empresa WHERE IDEMPRESA = @companyId", MySqlSalesReportRepository.SelectCompanyNameSql, StringComparison.Ordinal);

        Assert.Equal(string.Empty, MySqlSalesReportRepository.BuildStatusClause([]));
        Assert.Equal(
            "AND v.STVENDA IN (@status0) ",
            MySqlSalesReportRepository.BuildStatusClause([1]));
        Assert.Equal(
            "AND v.STVENDA IN (@status0, @status1) ",
            MySqlSalesReportRepository.BuildStatusClause([0, 1]));
        Assert.Equal("status0", MySqlSalesReportRepository.StatusParameterName(0));
        Assert.Equal("status1", MySqlSalesReportRepository.StatusParameterName(1));
        Assert.Equal("(@saleId0, @saleId1)", MySqlSalesReportRepository.BuildSaleIdInClause([801, 802]));
        Assert.Equal("saleId2", MySqlSalesReportRepository.SaleIdParameterName(2));

        Assert.Equal("Ativa", SalesReportRules.StatusLabel(1));
        Assert.Equal("Cancelada", SalesReportRules.StatusLabel(0));
        Assert.Equal("Indefinido", SalesReportRules.StatusLabel(9));
        Assert.Equal("Ativo", SalesReportRules.ItemStatusLabel(1));
        Assert.Equal("Cancelado", SalesReportRules.ItemStatusLabel(0));
        Assert.Equal("Devolvido", SalesReportRules.ItemStatusLabel(2));
        Assert.Equal("Indefinido", SalesReportRules.ItemStatusLabel(9));

        Assert.Equal("TAG:2188", SalesReportEndpoint.DetailedTag);
        Assert.Equal("TAG:2189", SalesReportEndpoint.SimplifiedTag);
    }

    private HttpClient CreateAuthorizedClient(string permission)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission));
        return client;
    }

    private static string CreateToken(string permission)
    {
        var claims = new List<Claim>
        {
            new("permission", permission),
            new(JwtRegisteredClaimNames.Sub, "9"),
            new(JwtRegisteredClaimNames.UniqueName, "tester"),
            new("company_id", "1")
        };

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
