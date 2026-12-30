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

public sealed class StockPositionApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestStockPositionRepository _repository;

    private const string BasePath = "/api/v1/reports/stock-position";

    public StockPositionApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestStockPositionRepository)_factory.Services
            .GetRequiredService<IStockPositionRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryStockPositionEndpoint()
    {
        using var client = _factory.CreateClient();

        using var report = await client.GetAsync(BasePath + "?stockId=301");
        using var lookups = await client.GetAsync(BasePath + "/lookups");

        Assert.Equal(HttpStatusCode.Unauthorized, report.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
    }

    [Fact]
    public async Task ReportRequiresTheExactStockPositionTagAndLookupsRequireViewTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.GetAsync(BasePath + "?stockId=301");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var lookups = await viewer.GetAsync(BasePath + "/lookups");
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);

        using var reporter = CreateAuthorizedClient(StockPositionEndpoint.ViewTag);
        using var allowed = await reporter.GetAsync(BasePath + "?stockId=301");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        using var wrongTag = CreateAuthorizedClient(StockPositionEndpoint.ViewTag + "0");
        using var denied = await wrongTag.GetAsync(BasePath + "?stockId=301");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task ReportReturnsHeaderSummaryAndOrderedItems()
    {
        using var client = CreateAuthorizedClient(StockPositionEndpoint.ViewTag);

        using var response = await client.GetAsync(BasePath + "?stockId=301");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("301", root.GetProperty("stockId").GetString());
        Assert.Equal("Principal", root.GetProperty("stockDescription").GetString());
        Assert.Equal(2, root.GetProperty("stockType").GetInt32());
        Assert.Equal("Empresa Teste", root.GetProperty("companyName").GetString());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(50, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());

        var summary = root.GetProperty("summary");
        Assert.Equal(3, summary.GetProperty("productCount").GetInt64());
        Assert.Equal(6.5, summary.GetProperty("totalQuantity").GetDouble());
        Assert.Equal(56.3, summary.GetProperty("totalFinancialValue").GetDouble());

        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());

        var sugar = items[0];
        Assert.Equal("402", sugar.GetProperty("productId").GetString());
        Assert.Equal("000002", sugar.GetProperty("productCode").GetString());
        Assert.Equal("Açúcar", sugar.GetProperty("productName").GetString());
        Assert.Equal("Alimentos", sugar.GetProperty("groupName").GetString());
        Assert.Equal(1.5, sugar.GetProperty("quantity").GetDouble());
        Assert.Equal(4.2, sugar.GetProperty("averageCost").GetDouble());
        Assert.Equal(6.3, sugar.GetProperty("financialValue").GetDouble());
        Assert.Equal(5, sugar.GetProperty("minimumQuantity").GetDouble());
        Assert.True(sugar.GetProperty("belowMinimum").GetBoolean());
        Assert.Equal("Abaixo do mínimo", sugar.GetProperty("situation").GetString());

        var coffee = items[1];
        Assert.Equal("401", coffee.GetProperty("productId").GetString());
        Assert.Equal("Café Torrado", coffee.GetProperty("productName").GetString());
        Assert.Equal(5, coffee.GetProperty("quantity").GetDouble());
        Assert.Equal(10, coffee.GetProperty("averageCost").GetDouble());
        Assert.Equal(50, coffee.GetProperty("financialValue").GetDouble());
        Assert.Equal(2, coffee.GetProperty("minimumQuantity").GetDouble());
        Assert.False(coffee.GetProperty("belowMinimum").GetBoolean());
        Assert.Equal("Normal", coffee.GetProperty("situation").GetString());

        var detergent = items[2];
        Assert.Equal("403", detergent.GetProperty("productId").GetString());
        Assert.Equal("Limpeza", detergent.GetProperty("groupName").GetString());
        Assert.Equal(0, detergent.GetProperty("quantity").GetDouble());
        Assert.False(detergent.GetProperty("belowMinimum").GetBoolean());
        Assert.Equal("Normal", detergent.GetProperty("situation").GetString());
    }

    [Fact]
    public async Task FiltersByGroupAndBelowMinimumAndPaginates()
    {
        using var client = CreateAuthorizedClient(StockPositionEndpoint.ViewTag);

        using var byGroup = await client.GetAsync(BasePath + "?stockId=301&groupId=11");
        using var byGroupJson = JsonDocument.Parse(await byGroup.Content.ReadAsStringAsync());
        Assert.Equal(2, byGroupJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, byGroupJson.RootElement.GetProperty("summary")
            .GetProperty("productCount").GetInt64());
        Assert.Equal(6.5, byGroupJson.RootElement.GetProperty("summary")
            .GetProperty("totalQuantity").GetDouble());
        Assert.Equal("402", byGroupJson.RootElement.GetProperty("items")[0]
            .GetProperty("productId").GetString());
        Assert.Equal("401", byGroupJson.RootElement.GetProperty("items")[1]
            .GetProperty("productId").GetString());

        using var below = await client.GetAsync(BasePath + "?stockId=301&onlyBelowMinimum=true");
        using var belowJson = JsonDocument.Parse(await below.Content.ReadAsStringAsync());
        Assert.Equal(1, belowJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("402", belowJson.RootElement.GetProperty("items")[0]
            .GetProperty("productId").GetString());
        Assert.Equal(1.5, belowJson.RootElement.GetProperty("summary")
            .GetProperty("totalQuantity").GetDouble());

        using var belowFalse = await client.GetAsync(BasePath + "?stockId=301&onlyBelowMinimum=false");
        using var belowFalseJson = JsonDocument.Parse(await belowFalse.Content.ReadAsStringAsync());
        Assert.Equal(3, belowFalseJson.RootElement.GetProperty("totalCount").GetInt64());

        using var combined = await client.GetAsync(
            BasePath + "?stockId=301&groupId=11&onlyBelowMinimum=true");
        using var combinedJson = JsonDocument.Parse(await combined.Content.ReadAsStringAsync());
        Assert.Equal(1, combinedJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("402", combinedJson.RootElement.GetProperty("items")[0]
            .GetProperty("productId").GetString());

        using var second = await client.GetAsync(BasePath + "?stockId=301&page=2&pageSize=2");
        using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        var secondRoot = secondJson.RootElement;
        Assert.Equal(3, secondRoot.GetProperty("totalCount").GetInt64());
        Assert.Equal(3, secondRoot.GetProperty("summary").GetProperty("productCount").GetInt64());
        Assert.Equal(1, secondRoot.GetProperty("items").GetArrayLength());
        Assert.Equal("403", secondRoot.GetProperty("items")[0].GetProperty("productId").GetString());
        Assert.Equal(2, secondRoot.GetProperty("page").GetInt32());
        Assert.Equal(2, secondRoot.GetProperty("pageSize").GetInt32());

        using var beyond = await client.GetAsync(BasePath + "?stockId=301&page=5&pageSize=2");
        using var beyondJson = JsonDocument.Parse(await beyond.Content.ReadAsStringAsync());
        Assert.Empty(beyondJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(3, beyondJson.RootElement.GetProperty("totalCount").GetInt64());

        using var otherStock = await client.GetAsync(BasePath + "?stockId=302");
        using var otherJson = JsonDocument.Parse(await otherStock.Content.ReadAsStringAsync());
        Assert.Equal("Depósito", otherJson.RootElement.GetProperty("stockDescription").GetString());
        Assert.Equal(1, otherJson.RootElement.GetProperty("stockType").GetInt32());
        Assert.Equal(1, otherJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(8, otherJson.RootElement.GetProperty("items")[0]
            .GetProperty("quantity").GetDouble());

        using var withoutStock = await client.GetAsync(BasePath + "?stockId=301&groupId=999");
        using var withoutStockJson = JsonDocument.Parse(await withoutStock.Content.ReadAsStringAsync());
        Assert.Equal(0, withoutStockJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(0, withoutStockJson.RootElement.GetProperty("summary")
            .GetProperty("productCount").GetInt64());
        Assert.Empty(withoutStockJson.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task UnknownOrForeignStockReturnsNotFound()
    {
        using var client = CreateAuthorizedClient(StockPositionEndpoint.ViewTag);

        using var missing = await client.GetAsync(BasePath + "?stockId=999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "STOCK_POSITION_STOCK_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var foreign = await client.GetAsync(BasePath + "?stockId=303");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task QueryIsValidated()
    {
        using var client = CreateAuthorizedClient(StockPositionEndpoint.ViewTag);

        foreach (var query in new[]
                 {
                     string.Empty,
                     "?stockId=",
                     "?stockId=abc",
                     "?stockId=0",
                     "?stockId=-1",
                     "?stockId=301&groupId=abc",
                     "?stockId=301&groupId=0",
                     "?stockId=301&onlyBelowMinimum=yes",
                     "?stockId=301&page=0",
                     "?stockId=301&pageSize=101"
                 })
        {
            using var invalid = await client.GetAsync(BasePath + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task LookupsReturnActiveStocksAndGroups()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(BasePath + "/lookups");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;

        var stocks = root.GetProperty("stocks");
        Assert.Equal(2, stocks.GetArrayLength());
        Assert.Equal("302", stocks[0].GetProperty("stockId").GetString());
        Assert.Equal("Depósito", stocks[0].GetProperty("description").GetString());
        Assert.Equal(1, stocks[0].GetProperty("type").GetInt32());
        Assert.Equal("301", stocks[1].GetProperty("stockId").GetString());
        Assert.Equal("Principal", stocks[1].GetProperty("description").GetString());
        Assert.Equal(2, stocks[1].GetProperty("type").GetInt32());

        var groups = root.GetProperty("groups");
        Assert.Equal(2, groups.GetArrayLength());
        Assert.Equal("11", groups[0].GetProperty("groupId").GetString());
        Assert.Equal("Alimentos", groups[0].GetProperty("name").GetString());
        Assert.Equal("12", groups[1].GetProperty("groupId").GetString());
        Assert.Equal("Limpeza", groups[1].GetProperty("name").GetString());
    }

    [Fact]
    public void RepositorySqlStatementsAndRulesMatchLegacy()
    {
        string[] readStatements =
        [
            MySqlStockPositionRepository.PositionFromClause,
            MySqlStockPositionRepository.PositionWhereClause,
            MySqlStockPositionRepository.SelectPagePrefix,
            MySqlStockPositionRepository.SelectSummaryPrefix,
            MySqlStockPositionRepository.SelectStockSql,
            MySqlStockPositionRepository.SelectStocksSql,
            MySqlStockPositionRepository.SelectGroupsSql,
            MySqlStockPositionRepository.SelectCompanyNameSql
        ];

        foreach (var statement in readStatements)
        {
            if (!string.Equals(
                    statement,
                    MySqlStockPositionRepository.PositionFromClause,
                    StringComparison.Ordinal))
            {
                Assert.Contains("@", statement, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM estoque AS e", MySqlStockPositionRepository.PositionFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN estoque_prod AS ep ON e.IDESTOQUE = ep.IDESTOQUE", MySqlStockPositionRepository.PositionFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN produto AS p ON p.IDPRODUTO = ep.IDPRODUTO", MySqlStockPositionRepository.PositionFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN prod_grupo AS pg ON pg.IDGRUPO = p.IDGRUPO", MySqlStockPositionRepository.PositionFromClause, StringComparison.Ordinal);
        Assert.Contains("WHERE e.IDESTOQUE = @stockId AND e.IDEMPRESA = @companyId", MySqlStockPositionRepository.PositionWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND (@groupId IS NULL OR p.IDGRUPO = @groupId)", MySqlStockPositionRepository.PositionWhereClause, StringComparison.Ordinal);
        Assert.Contains("ep.NUQTD < COALESCE(p.NUQTDMIN, 0)", MySqlStockPositionRepository.PositionWhereClause, StringComparison.Ordinal);
        Assert.Contains("ORDER BY p.NMPRODUTO, p.IDPRODUTO", MySqlStockPositionRepository.PageOrderAndLimitClause, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlStockPositionRepository.PageOrderAndLimitClause, StringComparison.Ordinal);
        Assert.Contains("COALESCE(SUM(ep.NUQTD), 0)", MySqlStockPositionRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("COALESCE(ep.NUQTD * p.VLCUSTOMEDIO, 0)", MySqlStockPositionRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("WHERE STESTOQUE = 1 AND IDEMPRESA = @companyId ORDER BY DSESTOQUE", MySqlStockPositionRepository.SelectStocksSql, StringComparison.Ordinal);
        Assert.Contains("WHERE STATIVO = 1 AND IDEMPRESA = @companyId ORDER BY NMGRUPO", MySqlStockPositionRepository.SelectGroupsSql, StringComparison.Ordinal);
        Assert.Contains("FROM empresa WHERE IDEMPRESA = @companyId", MySqlStockPositionRepository.SelectCompanyNameSql, StringComparison.Ordinal);

        Assert.Equal("Abaixo do mínimo", StockPositionRules.Situation(1, 2));
        Assert.Equal("Normal", StockPositionRules.Situation(2, 2));
        Assert.Equal("Normal", StockPositionRules.Situation(0, 0));
        Assert.Equal("TAG:2195", StockPositionEndpoint.ViewTag);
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
