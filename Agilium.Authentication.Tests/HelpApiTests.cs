using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.Application.Help;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class HelpApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestHelpRepository _repository;

    public HelpApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestHelpRepository)_factory.Services
            .GetRequiredService<IHelpRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task EndpointsRequireAuthentication()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/help");
        using var detail = await client.GetAsync("/api/v1/help/1");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
    }

    [Fact]
    public async Task ListReturnsEveryArticleOrderedByTitle()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/help");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(4, json.RootElement.GetArrayLength());
        Assert.Equal("Listagem - Exportar para Excel", json.RootElement[0].GetProperty("title").GetString());
        Assert.Equal("Usuários - Alterar Senha", json.RootElement[3].GetProperty("title").GetString());
    }

    [Fact]
    public async Task SearchIgnoresStopWordsAndMatchesAnyKeyword()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/help?search=perfil%20de%20permissoes");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetArrayLength());
        Assert.Equal(4, json.RootElement[0].GetProperty("id").GetInt64());

        using var excel = await client.GetAsync("/api/v1/help?search=excel%20senha");
        using var excelJson = JsonDocument.Parse(await excel.Content.ReadAsStringAsync());
        Assert.Equal(2, excelJson.RootElement.GetArrayLength());

        using var onlyStopWords = await client.GetAsync("/api/v1/help?search=de%20do%20das");
        using var stopJson = JsonDocument.Parse(await onlyStopWords.Content.ReadAsStringAsync());
        Assert.Equal(0, stopJson.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task SearchLongerThanTheLimitIsRejected()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(
            $"/api/v1/help?search={new string('a', HelpSearchRules.MaximumSearchLength + 1)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DetailReturnsContentOrNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/help/3");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(await found.Content.ReadAsStringAsync());
        Assert.Equal("Usuários - Alterar Senha", json.RootElement.GetProperty("title").GetString());
        Assert.Contains("alterar a senha", json.RootElement.GetProperty("content").GetString());

        using var missing = await client.GetAsync("/api/v1/help/9999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var missingJson = JsonDocument.Parse(await missing.Content.ReadAsStringAsync());
        Assert.Equal("HELP_ARTICLE_NOT_FOUND", missingJson.RootElement.GetProperty("error").GetString());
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
