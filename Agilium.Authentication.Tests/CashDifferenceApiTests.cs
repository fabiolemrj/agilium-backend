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

public sealed class CashDifferenceApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestCashDifferenceRepository _repository;

    private const string BasePath = "/api/v1/reports/cash-difference";
    private const string Period = "dateFrom=2026-12-01&dateTo=2026-12-31";

    public CashDifferenceApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestCashDifferenceRepository)_factory.Services
            .GetRequiredService<ICashDifferenceRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryCashDifferenceEndpoint()
    {
        using var client = _factory.CreateClient();

        using var report = await client.GetAsync(BasePath + "?" + Period);
        using var lookups = await client.GetAsync(BasePath + "/lookups");

        Assert.Equal(HttpStatusCode.Unauthorized, report.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
    }

    [Fact]
    public async Task ReportRequiresTheExactCashDifferenceTagAndLookupsRequireViewTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.GetAsync(BasePath + "?" + Period);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var lookups = await viewer.GetAsync(BasePath + "/lookups");
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);

        using var reporter = CreateAuthorizedClient(CashDifferenceEndpoint.ViewTag);
        using var allowed = await reporter.GetAsync(BasePath + "?" + Period);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        using var wrongTag = CreateAuthorizedClient(CashDifferenceEndpoint.ViewTag + "0");
        using var denied = await wrongTag.GetAsync(BasePath + "?" + Period);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task ReportReturnsClassificationSummaryAndOrderedItems()
    {
        using var client = CreateAuthorizedClient(CashDifferenceEndpoint.ViewTag);

        using var response = await client.GetAsync(BasePath + "?" + Period);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("2026-12-01", root.GetProperty("dateFrom").GetString());
        Assert.Equal("2026-12-31", root.GetProperty("dateTo").GetString());
        Assert.Equal("Empresa Teste", root.GetProperty("companyName").GetString());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(50, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());

        var summary = root.GetProperty("summary");
        Assert.Equal(3, summary.GetProperty("registerCount").GetInt64());
        Assert.Equal(1, summary.GetProperty("missingCount").GetInt64());
        Assert.Equal(2, summary.GetProperty("surplusCount").GetInt64());
        Assert.Equal(105, summary.GetProperty("totalMissing").GetDouble());
        Assert.Equal(605.69, summary.GetProperty("totalSurplus").GetDouble());

        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());

        var first = items[0];
        Assert.Equal("2384", first.GetProperty("cashRegisterId").GetString());
        Assert.Equal(2384, first.GetProperty("registerNumber").GetInt32());
        Assert.Equal("11", first.GetProperty("operatorId").GetString());
        Assert.Equal("Gilberto", first.GetProperty("operatorName").GetString());
        Assert.Equal(67.39, first.GetProperty("openingAmount").GetDouble());
        Assert.Equal(-78.08, first.GetProperty("closingAmount").GetDouble());
        Assert.Equal(78.08, first.GetProperty("amount").GetDouble());
        Assert.Equal(2, first.GetProperty("type").GetInt32());
        Assert.Equal("Sobrando", first.GetProperty("classification").GetString());
        Assert.Equal("2026-12-22T09:01:23", first.GetProperty("openedAt").GetString());
        Assert.Equal("2026-12-22T19:09:11", first.GetProperty("closedAt").GetString());

        var second = items[1];
        Assert.Equal("2388", second.GetProperty("cashRegisterId").GetString());
        Assert.Equal("Gilberto", second.GetProperty("operatorName").GetString());
        Assert.Equal(67.17, second.GetProperty("openingAmount").GetDouble());
        Assert.Equal(105, second.GetProperty("closingAmount").GetDouble());
        Assert.Equal(105, second.GetProperty("amount").GetDouble());
        Assert.Equal(1, second.GetProperty("type").GetInt32());
        Assert.Equal("Faltando", second.GetProperty("classification").GetString());

        var third = items[2];
        Assert.Equal("2389", third.GetProperty("cashRegisterId").GetString());
        Assert.Equal("Aline", third.GetProperty("operatorName").GetString());
        Assert.Equal(533.12, third.GetProperty("openingAmount").GetDouble());
        Assert.Equal(-527.61, third.GetProperty("closingAmount").GetDouble());
        Assert.Equal(527.61, third.GetProperty("amount").GetDouble());
        Assert.Equal(2, third.GetProperty("type").GetInt32());
        Assert.Equal("Sobrando", third.GetProperty("classification").GetString());
    }

    [Fact]
    public async Task FiltersByEmployeeAndPaginates()
    {
        using var client = CreateAuthorizedClient(CashDifferenceEndpoint.ViewTag);

        using var byEmployee = await client.GetAsync(BasePath + "?" + Period + "&employeeId=11");
        using var byEmployeeJson = JsonDocument.Parse(await byEmployee.Content.ReadAsStringAsync());
        var employeeRoot = byEmployeeJson.RootElement;
        Assert.Equal(2, employeeRoot.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, employeeRoot.GetProperty("summary").GetProperty("registerCount").GetInt64());
        Assert.Equal(1, employeeRoot.GetProperty("summary").GetProperty("missingCount").GetInt64());
        Assert.Equal(1, employeeRoot.GetProperty("summary").GetProperty("surplusCount").GetInt64());
        Assert.Equal("2384", employeeRoot.GetProperty("items")[0]
            .GetProperty("cashRegisterId").GetString());
        Assert.Equal("2388", employeeRoot.GetProperty("items")[1]
            .GetProperty("cashRegisterId").GetString());

        using var aline = await client.GetAsync(BasePath + "?" + Period + "&employeeId=12");
        using var alineJson = JsonDocument.Parse(await aline.Content.ReadAsStringAsync());
        Assert.Equal(1, alineJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("2389", alineJson.RootElement.GetProperty("items")[0]
            .GetProperty("cashRegisterId").GetString());

        using var second = await client.GetAsync(BasePath + "?" + Period + "&page=2&pageSize=2");
        using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        var secondRoot = secondJson.RootElement;
        Assert.Equal(3, secondRoot.GetProperty("totalCount").GetInt64());
        Assert.Equal(3, secondRoot.GetProperty("summary").GetProperty("registerCount").GetInt64());
        Assert.Equal(1, secondRoot.GetProperty("items").GetArrayLength());
        Assert.Equal("2389", secondRoot.GetProperty("items")[0]
            .GetProperty("cashRegisterId").GetString());
        Assert.Equal(2, secondRoot.GetProperty("page").GetInt32());
        Assert.Equal(2, secondRoot.GetProperty("pageSize").GetInt32());

        using var beyond = await client.GetAsync(BasePath + "?" + Period + "&page=5&pageSize=2");
        using var beyondJson = JsonDocument.Parse(await beyond.Content.ReadAsStringAsync());
        Assert.Empty(beyondJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(3, beyondJson.RootElement.GetProperty("totalCount").GetInt64());

        using var otherCompany = await client.GetAsync(BasePath + "?" + Period + "&employeeId=99");
        using var otherJson = JsonDocument.Parse(await otherCompany.Content.ReadAsStringAsync());
        Assert.Equal(0, otherJson.RootElement.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task ClosingZeroIsExcludedAndEmptyPeriodReturnsZeroedSummary()
    {
        using var client = CreateAuthorizedClient(CashDifferenceEndpoint.ViewTag);

        using var day21 = await client.GetAsync(
            BasePath + "?dateFrom=2026-12-21&dateTo=2026-12-21");
        using var day21Json = JsonDocument.Parse(await day21.Content.ReadAsStringAsync());
        Assert.Equal(0, day21Json.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(0, day21Json.RootElement.GetProperty("summary").GetProperty("registerCount").GetInt64());
        Assert.Empty(day21Json.RootElement.GetProperty("items").EnumerateArray());

        using var singleDay = await client.GetAsync(
            BasePath + "?dateFrom=2026-12-20&dateTo=2026-12-20");
        using var singleDayJson = JsonDocument.Parse(await singleDay.Content.ReadAsStringAsync());
        Assert.Equal(2, singleDayJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("2388", singleDayJson.RootElement.GetProperty("items")[0]
            .GetProperty("cashRegisterId").GetString());
        Assert.Equal("2389", singleDayJson.RootElement.GetProperty("items")[1]
            .GetProperty("cashRegisterId").GetString());
    }

    [Fact]
    public async Task QueryIsValidated()
    {
        using var client = CreateAuthorizedClient(CashDifferenceEndpoint.ViewTag);

        foreach (var query in new[]
                 {
                     string.Empty,
                     "?dateFrom=2026-12-01",
                     "?dateTo=2026-12-31",
                     "?dateFrom=2026-13-01&dateTo=2026-12-31",
                     "?dateFrom=2026-12-31&dateTo=2026-12-01",
                     "?" + Period + "&employeeId=abc",
                     "?" + Period + "&employeeId=0",
                     "?" + Period + "&page=0",
                     "?" + Period + "&pageSize=101"
                 })
        {
            using var invalid = await client.GetAsync(BasePath + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task LookupsReturnActiveEmployees()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(BasePath + "/lookups");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var employees = json.RootElement.GetProperty("employees");
        Assert.Equal(2, employees.GetArrayLength());
        Assert.Equal("12", employees[0].GetProperty("employeeId").GetString());
        Assert.Equal("Aline", employees[0].GetProperty("name").GetString());
        Assert.Equal("11", employees[1].GetProperty("employeeId").GetString());
        Assert.Equal("Gilberto", employees[1].GetProperty("name").GetString());
    }

    [Fact]
    public void RepositorySqlStatementsAndRulesMatchLegacy()
    {
        string[] readStatements =
        [
            MySqlCashDifferenceRepository.DifferenceFromClause,
            MySqlCashDifferenceRepository.DifferenceWhereClause,
            MySqlCashDifferenceRepository.SelectPagePrefix,
            MySqlCashDifferenceRepository.SelectSummaryPrefix,
            MySqlCashDifferenceRepository.SelectEmployeesSql,
            MySqlCashDifferenceRepository.SelectCompanyNameSql
        ];

        foreach (var statement in readStatements)
        {
            if (!string.Equals(
                    statement,
                    MySqlCashDifferenceRepository.DifferenceFromClause,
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

        Assert.Contains("FROM caixa AS c", MySqlCashDifferenceRepository.DifferenceFromClause, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN funcionario AS f ON f.IDFUNC = c.IDFUNC", MySqlCashDifferenceRepository.DifferenceFromClause, StringComparison.Ordinal);
        Assert.Contains("WHERE c.IDEMPRESA = @companyId", MySqlCashDifferenceRepository.DifferenceWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND c.VLFECH <> 0", MySqlCashDifferenceRepository.DifferenceWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND c.DTHRFECH IS NOT NULL", MySqlCashDifferenceRepository.DifferenceWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND c.DTHRFECH >= @dateFrom", MySqlCashDifferenceRepository.DifferenceWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND c.DTHRFECH < @dateTo", MySqlCashDifferenceRepository.DifferenceWhereClause, StringComparison.Ordinal);
        Assert.Contains("AND (@employeeId IS NULL OR c.IDFUNC = @employeeId)", MySqlCashDifferenceRepository.DifferenceWhereClause, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.DTHRFECH DESC, c.IDCAIXA DESC", MySqlCashDifferenceRepository.PageOrderAndLimitClause, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlCashDifferenceRepository.PageOrderAndLimitClause, StringComparison.Ordinal);
        Assert.Contains("CASE WHEN c.VLFECH > 0 THEN c.VLFECH ELSE 0 END", MySqlCashDifferenceRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("CASE WHEN c.VLFECH < 0 THEN -c.VLFECH ELSE 0 END", MySqlCashDifferenceRepository.SelectSummaryPrefix, StringComparison.Ordinal);
        Assert.Contains("WHERE STFUNC = 1 AND IDEMPRESA = @companyId ORDER BY NMFUNC", MySqlCashDifferenceRepository.SelectEmployeesSql, StringComparison.Ordinal);

        Assert.Equal(1, CashDifferenceRules.DifferenceType(0.01));
        Assert.Equal(2, CashDifferenceRules.DifferenceType(-0.01));
        Assert.Equal("Faltando", CashDifferenceRules.TypeLabel(1));
        Assert.Equal("Sobrando", CashDifferenceRules.TypeLabel(2));
        Assert.Equal("Indefinido", CashDifferenceRules.TypeLabel(9));
        Assert.Equal(78.08, CashDifferenceRules.SignedDifference(-78.08));
        Assert.Equal(105, CashDifferenceRules.SignedDifference(105));
        Assert.Equal("TAG:2190", CashDifferenceEndpoint.ViewTag);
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
