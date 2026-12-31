using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.Application.About;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class AboutApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestAboutRepository _repository;

    public AboutApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestAboutRepository)_factory.Services
            .GetRequiredService<IAboutRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorized()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/about");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RequiresTheReadTagAndTheCompanyClaim()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var ok = await viewer.GetAsync("/api/v1/about");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        using var noCompany = CreateAuthorizedClient("TAG:1011", includeCompanyClaim: false);
        using var forbidden = await noCompany.GetAsync("/api/v1/about");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await forbidden.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReturnsApplicationMetadataAndLicenseData()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/about");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("Agilium Manager", root.GetProperty("applicationName").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("apiVersion").GetString()));
        Assert.Contains(".NET", root.GetProperty("framework").GetString(), StringComparison.Ordinal);
        Assert.Equal("suporte@agilium.com.br", root.GetProperty("supportEmail").GetString());
        Assert.Equal(2, root.GetProperty("developers").GetArrayLength());

        var license = root.GetProperty("license");
        Assert.True(license.GetProperty("registered").GetBoolean());
        Assert.Equal(5, license.GetProperty("registeredPdvCount").GetInt32());
        Assert.Equal("EMPRESA TESTE", root.GetProperty("companyName").GetString());
        Assert.Equal(1, _repository.LastCompanyId);
    }

    [Fact]
    public async Task ReportsLicenseWithoutCompanyAsAbsent()
    {
        _repository.LicenseRegistered = false;
        _repository.CompanyName = null;
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/about");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(json.RootElement.GetProperty("license").GetProperty("registered").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("companyName").ValueKind);
    }

    private HttpClient CreateAuthorizedClient(string permission, bool includeCompanyClaim = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission, includeCompanyClaim));
        return client;
    }

    private static string CreateToken(string permission, bool includeCompanyClaim)
    {
        var claims = new List<Claim>
        {
            new("permission", permission),
            new(JwtRegisteredClaimNames.Sub, "9"),
            new(JwtRegisteredClaimNames.UniqueName, "tester")
        };
        if (includeCompanyClaim)
        {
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
