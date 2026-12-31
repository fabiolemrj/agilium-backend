using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Audit;
using Agilium.Manager.API.Finance;
using Agilium.Manager.Application.Audit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class AuditLogApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestAuditLogRepository _repository;
    private readonly TestAuditLogWriter _writer;

    public AuditLogApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestAuditLogRepository)_factory.Services
            .GetRequiredService<IAuditLogRepository>();
        _writer = (TestAuditLogWriter)_factory.Services
            .GetRequiredService<IAuditLogWriter>();
        _repository.Reset();
        _writer.Reset();
    }

    [Fact]
    public async Task EndpointsRequireAuthentication()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/audit-logs");
        using var detail = await client.GetAsync("/api/v1/audit-logs/1001");
        using var errors = await client.GetAsync("/api/v1/audit-logs/errors");
        using var errorDetail = await client.GetAsync("/api/v1/audit-logs/errors/2001");
        using var export = await client.GetAsync("/api/v1/audit-logs/export");
        using var clear = await client.PostAsync("/api/v1/audit-logs/clear", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, errors.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, errorDetail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, export.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, clear.StatusCode);
    }

    [Fact]
    public async Task ListIsAvailableWithTheInterimReadTagAndPagesNewestFirst()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/audit-logs?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(2, root.GetProperty("pageSize").GetInt32());
        Assert.Equal(4, root.GetProperty("totalCount").GetInt64());

        var items = root.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(1004, items[0].GetProperty("id").GetInt64());
        Assert.True(items[0].GetProperty("hasSql").GetBoolean());
        Assert.Equal(1003, items[1].GetProperty("id").GetInt64());
        Assert.Equal("Operador", items[1].GetProperty("userName").GetString());
    }

    [Fact]
    public async Task ListAppliesSearchUserAndPeriodFilters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var bySearch = await client.GetAsync("/api/v1/audit-logs?search=produtos");
        using var searchJson = JsonDocument.Parse(await bySearch.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1004, searchJson.RootElement.GetProperty("items")[0].GetProperty("id").GetInt64());

        using var byUser = await client.GetAsync("/api/v1/audit-logs?user=Gerente");
        using var userJson = JsonDocument.Parse(await byUser.Content.ReadAsStringAsync());
        Assert.Equal(1, userJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1002, userJson.RootElement.GetProperty("items")[0].GetProperty("id").GetInt64());

        using var byPeriod = await client.GetAsync(
            "/api/v1/audit-logs?from=2020-01-06&to=2020-01-07");
        using var periodJson = JsonDocument.Parse(await byPeriod.Content.ReadAsStringAsync());
        Assert.Equal(2, periodJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1003, periodJson.RootElement.GetProperty("items")[0].GetProperty("id").GetInt64());
    }

    [Theory]
    [InlineData("/api/v1/audit-logs?from=01/01/2020")]
    [InlineData("/api/v1/audit-logs?to=2020-13-40")]
    [InlineData("/api/v1/audit-logs?from=2020-02-01&to=2020-01-01")]
    [InlineData("/api/v1/audit-logs?pageSize=101")]
    [InlineData("/api/v1/audit-logs?page=0")]
    public async Task ListRejectsInvalidFilters(string url)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SearchLongerThanTheLimitIsRejected()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(
            $"/api/v1/audit-logs?search={new string('a', AuditLogRules.MaximumSearchLength + 1)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DetailReturnsSqlAndOperatingSystemOrNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/audit-logs/1004");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        Assert.Contains("INSERT INTO produto", json.RootElement.GetProperty("sql").GetString());
        Assert.Equal(
            "62|9200|Windows NT / XP ou Superior|",
            json.RootElement.GetProperty("operatingSystem").GetString());

        using var missing = await client.GetAsync("/api/v1/audit-logs/999999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var missingJson = JsonDocument.Parse(await missing.Content.ReadAsStringAsync());
        Assert.Equal("AUDIT_LOG_NOT_FOUND", missingJson.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task ErrorLogIsReadableAndFiltered()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var list = await client.GetAsync("/api/v1/audit-logs/errors?search=Duplicate");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetProperty("totalCount").GetInt64());
        var item = json.RootElement.GetProperty("items")[0];
        Assert.Equal(2002, item.GetProperty("id").GetInt64());
        Assert.Equal("EMySQLException", item.GetProperty("kind").GetString());

        using var detail = await client.GetAsync("/api/v1/audit-logs/errors/2002");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Contains("INSERT INTO produto", detailJson.RootElement.GetProperty("sql").GetString());

        using var missing = await client.GetAsync("/api/v1/audit-logs/errors/999999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task ClearRequiresItsOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var denied = await viewer.PostAsync("/api/v1/audit-logs/clear", null);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var wrongTag = CreateAuthorizedClient("TAG:10130");
        using var wrong = await wrongTag.PostAsync("/api/v1/audit-logs/clear", null);
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);

        using var allowed = CreateAuthorizedClient(AuditLogEndpoint.ClearTag);
        using var ok = await allowed.PostAsync("/api/v1/audit-logs/clear", null);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        using var json = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetProperty("exported").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("deleted").GetInt32());
        Assert.EndsWith(".txt", json.RootElement.GetProperty("fileName").GetString(), StringComparison.Ordinal);
        var content = json.RootElement.GetProperty("content").GetString()!;
        Assert.Contains("10|log_sist|", content, StringComparison.Ordinal);
        Assert.Contains("25|1001|", content, StringComparison.Ordinal);
        Assert.DoesNotContain("25|1002|", content, StringComparison.Ordinal);
        Assert.DoesNotContain("25|1003|", content, StringComparison.Ordinal);
        Assert.DoesNotContain("25|1004|", content, StringComparison.Ordinal);
        Assert.Equal(3, _repository.LogCount);
    }

    [Fact]
    public async Task ExportRequiresTheExcelTagAndReturnsCsv()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var denied = await viewer.GetAsync("/api/v1/audit-logs/export");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var exporter = CreateAuthorizedClient(AuditLogEndpoint.ExportTag);
        using var response = await exporter.GetAsync("/api/v1/audit-logs/export?search=produtos");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("ID;USUARIO;DESCRICAO;", content, StringComparison.Ordinal);
        Assert.Contains("Cadastro de Produtos", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Cadastro de Empresas", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuccessfulWritesAreRecordedByTheAuditMiddleware()
    {
        _writer.Reset();
        using var client = CreateAuthorizedClient(PlanAccountEndpoint.CreateTag);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "9", name = "DESPESAS", type = 1 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var entry = Assert.Single(_writer.Entries);
        Assert.Equal("tester", entry.UserName);
        Assert.Equal("plan-accounts", entry.Screen);
        Assert.Equal("POST /api/v1/plan-accounts", entry.Control);
        Assert.Contains("HTTP 201", entry.Description, StringComparison.Ordinal);
        Assert.Null(entry.Sql);
    }

    [Fact]
    public async Task FailedWritesAreNotRecordedByTheAuditMiddleware()
    {
        _writer.Reset();
        using var client = CreateAuthorizedClient(PlanAccountEndpoint.CreateTag);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "9", name = "", type = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Empty(_writer.Entries);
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
