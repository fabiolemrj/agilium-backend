using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Settings;
using Agilium.Manager.Application.Settings;
using Agilium.Manager.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class SettingsApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestManagerSettingsRepository _repository;

    public SettingsApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestManagerSettingsRepository)_factory.Services
            .GetRequiredService<IManagerSettingsRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorized()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/settings");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EndpointRequiresTheExactSettingsTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.GetAsync("/api/v1/settings");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var wrongTag = CreateAuthorizedClient("TAG:10150");
        using var denied = await wrongTag.GetAsync("/api/v1/settings");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var allowed = CreateAuthorizedClient(SettingsEndpoint.SettingsTag);
        using var ok = await allowed.GetAsync("/api/v1/settings");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task ActorClaimsAreRequired()
    {
        using var client = CreateAuthorizedClient(
            SettingsEndpoint.SettingsTag,
            includeActorClaims: false);

        using var response = await client.GetAsync("/api/v1/settings");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReturnsTheReadOnlyGroupsOfTheAuthenticatedCompany()
    {
        using var client = CreateAuthorizedClient(SettingsEndpoint.SettingsTag);

        using var response = await client.GetAsync("/api/v1/settings");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("1", root.GetProperty("companyId").GetString());

        var groups = root.GetProperty("groups");
        Assert.Equal(2, groups.GetArrayLength());
        var estoque = groups[0];
        Assert.Equal("estoque", estoque.GetProperty("id").GetString());
        Assert.Equal("Estoque", estoque.GetProperty("title").GetString());
        var item = Assert.Single(estoque.GetProperty("items").EnumerateArray());
        Assert.Equal("ESTOQUE_PERMITENEGATIVO", item.GetProperty("key").GetString());
        Assert.Equal("S", item.GetProperty("value").GetString());
        Assert.Equal("Sim", item.GetProperty("displayValue").GetString());
        Assert.True(item.GetProperty("isSet").GetBoolean());
        Assert.False(item.GetProperty("isSecret").GetBoolean());

        var certificate = groups[1].GetProperty("items")[0];
        Assert.Equal("CERTIFICADO_STATUS", certificate.GetProperty("key").GetString());
        Assert.Equal("status", certificate.GetProperty("kind").GetString());
        Assert.Equal(JsonValueKind.Null, certificate.GetProperty("value").ValueKind);
        Assert.Equal("Configurado", certificate.GetProperty("displayValue").GetString());
        Assert.True(certificate.GetProperty("isSet").GetBoolean());

        Assert.Equal(1, _repository.LastCompanyId);
    }

    [Fact]
    public void CatalogHasUniqueKeysAndNeverExposesSensitiveData()
    {
        var keys = ManagerSettingsCatalog.Groups
            .SelectMany(group => group.Items)
            .Select(item => item.Key)
            .ToArray();
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains("ESTOQUE_PERMITENEGATIVO", keys);
        Assert.Contains("NFCE_AMBIENTE", keys);
        Assert.Contains("CAIXA_TPABERTURA", keys);
        Assert.Contains("PREVENDA_ATIVO", keys);
        Assert.Contains("TXENTREGA_FORMA", keys);
        Assert.Contains("CONTA_REALIZARCONTROLE", keys);
        Assert.Contains("MAIL_STATUS", keys);
        Assert.Contains("CERTIFICADO_STATUS", keys);
        Assert.DoesNotContain(keys, ManagerSettingsRules.IsSecretKey);
        Assert.Equal(9, ManagerSettingsCatalog.Groups.Count);

        var values = new Dictionary<string, string?>
        {
            ["MAIL_SMTP"] = "smtp.empresa.com",
            ["MAIL_SENHA"] = "segredo",
            ["CERTIFICADO_CAMINHO"] = @"C:\certificado\empresa.pfx",
            ["CERTIFICADO_SENHA"] = "segredo",
            ["ESTOQUE_PERMITENEGATIVO"] = "S",
            ["PREVENDA_ATIVO"] = "1",
            ["CAIXA_TPABERTURA"] = "2",
            ["NFCE_AMBIENTE"] = "2",
            ["TXENTREGA_FORMA"] = "2",
            ["CONTA_REALIZARCONTROLE"] = "N",
            ["CONTA_NMCONTAESTOQUE"] = "ESTOQUE",
            ["VENDAS_DOC_FISCAL_PADRAO_STR"] = "NFC-e"
        };

        var groups = ManagerSettingsCatalog.Groups
            .Select(group => ManagerSettingsCatalog.BuildGroup(group, values))
            .ToArray();
        var items = groups.SelectMany(group => group.Items).ToArray();
        Assert.DoesNotContain(items, item => item.IsSecret);
        Assert.DoesNotContain(
            items,
            item => item.Value is not null
                && (item.Value.Contains("segredo", StringComparison.Ordinal)
                    || item.Value.Contains("smtp", StringComparison.Ordinal)
                    || item.Value.Contains("empresa.pfx", StringComparison.Ordinal)));

        ManagerSettingItem Item(string key) => items.Single(item => item.Key == key);
        Assert.Equal("Sim", Item("ESTOQUE_PERMITENEGATIVO").DisplayValue);
        Assert.Equal("Sim", Item("PREVENDA_ATIVO").DisplayValue);
        Assert.Equal("Saldo zerado", Item("CAIXA_TPABERTURA").DisplayValue);
        Assert.Equal("Homologação", Item("NFCE_AMBIENTE").DisplayValue);
        Assert.Equal("Por km de distância", Item("TXENTREGA_FORMA").DisplayValue);
        Assert.Equal("Não", Item("CONTA_REALIZARCONTROLE").DisplayValue);
        Assert.Equal("ESTOQUE", Item("CONTA_NMCONTAESTOQUE").DisplayValue);
        Assert.Equal("NFC-e", Item("VENDAS_DOC_FISCAL_PADRAO_STR").DisplayValue);
        Assert.Equal("—", Item("NFCE_NATOP").DisplayValue);
        Assert.False(Item("NFCE_NATOP").IsSet);

        foreach (var key in new[] { "MAIL_STATUS", "CERTIFICADO_STATUS" })
        {
            var status = Item(key);
            Assert.Equal(ManagerSettingsRules.ValueKindStatus, status.Kind);
            Assert.Null(status.Value);
            Assert.Equal(ManagerSettingsRules.ConfiguredDisplayValue, status.DisplayValue);
            Assert.True(status.IsSet);
        }

        var empty = ManagerSettingsCatalog.Groups
            .Select(group => ManagerSettingsCatalog.BuildGroup(group, new Dictionary<string, string?>()))
            .SelectMany(group => group.Items)
            .Where(item => item.Kind == ManagerSettingsRules.ValueKindStatus)
            .ToArray();
        Assert.Equal(2, empty.Length);
        Assert.All(empty, status =>
        {
            Assert.Equal(ManagerSettingsRules.NotConfiguredDisplayValue, status.DisplayValue);
            Assert.False(status.IsSet);
        });

        Assert.Equal("—", ManagerSettingsFormatter.Format(ManagerSettingsRules.ValueKindFlag, null));
        Assert.Equal("—", ManagerSettingsFormatter.Format(ManagerSettingsRules.ValueKindText, "  "));
        Assert.Equal("?", ManagerSettingsFormatter.Format(ManagerSettingsRules.ValueKindFlag, "?"));
        Assert.Equal("Sim", ManagerSettingsFormatter.Format(ManagerSettingsRules.ValueKindFlag, "1"));
        Assert.Equal("Não", ManagerSettingsFormatter.Format(ManagerSettingsRules.ValueKindFlag, "0"));
        Assert.Equal("Um", ManagerSettingsFormatter.Format(
            ManagerSettingsRules.ValueKindOption,
            "1",
            new Dictionary<string, string> { ["1"] = "Um" }));
    }

    [Fact]
    public void RepositorySqlIsReadOnlyAndNeverSelectsPasswords()
    {
        var statement = MySqlManagerSettingsRepository.SelectConfigSql.ToUpperInvariant();
        Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
        Assert.DoesNotContain("INSERT", statement, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDATE", statement, StringComparison.Ordinal);
        Assert.DoesNotContain("DELETE", statement, StringComparison.Ordinal);
        Assert.DoesNotContain("SENHA", statement, StringComparison.Ordinal);
        Assert.Contains(
            "FROM config WHERE IDEMPRESA = @companyId",
            MySqlManagerSettingsRepository.SelectConfigSql,
            StringComparison.Ordinal);
        Assert.Equal("TAG:1015", SettingsEndpoint.SettingsTag);
    }

    private HttpClient CreateAuthorizedClient(
        string permission,
        bool includeActorClaims = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission, includeActorClaims));
        return client;
    }

    private static string CreateToken(string permission, bool includeActorClaims)
    {
        var claims = new List<Claim> { new("permission", permission) };
        if (includeActorClaims)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
            claims.Add(new Claim(JwtRegisteredClaimNames.UniqueName, "tester"));
            claims.Add(new Claim("company_id", "1"));
        }

        return SignToken(claims);
    }

    internal static string SignToken(IEnumerable<Claim> claims)
    {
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

public sealed class ManagerSettingsUnconfiguredApiTests
    : IClassFixture<UnconfiguredDirectoryApiFactory>
{
    private readonly UnconfiguredDirectoryApiFactory _factory;

    public ManagerSettingsUnconfiguredApiTests(UnconfiguredDirectoryApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Returns503WhenLegacyConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            SettingsApiTests.SignToken(new[]
            {
                new Claim("permission", SettingsEndpoint.SettingsTag),
                new Claim(JwtRegisteredClaimNames.Sub, "9"),
                new Claim("company_id", "1")
            }));

        using var response = await client.GetAsync("/api/v1/settings");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }
}
