using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.PDV.API.Settings;
using Agilium.PDV.Application.Settings;
using Agilium.PDV.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Pdv.Tests;

public sealed class PdvSettingsApiTests : IClassFixture<PdvApiFactory>
{
    private readonly PdvApiFactory _factory;
    private readonly TestPdvSettingsRepository _repository;

    public PdvSettingsApiTests(PdvApiFactory factory)
    {
        _factory = factory;
        _repository = (TestPdvSettingsRepository)_factory.Services
            .GetRequiredService<IPdvSettingsRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorized()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/pdv/configuracoes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task EndpointRequiresPdvApplicationAndSettingsTag()
    {
        using var manager = CreateAuthorizedClient("MANAGER", SettingsEndpoint.SettingsTag);
        using var wrongApplication = await manager.GetAsync("/api/v1/pdv/configuracoes");
        Assert.Equal(HttpStatusCode.Forbidden, wrongApplication.StatusCode);

        using var otherTag = CreateAuthorizedClient("PDV", "TAG:2143");
        using var denied = await otherTag.GetAsync("/api/v1/pdv/configuracoes");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var allowed = CreateAuthorizedClient("PDV", SettingsEndpoint.SettingsTag);
        using var ok = await allowed.GetAsync("/api/v1/pdv/configuracoes");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task ActorClaimsAreRequired()
    {
        using var client = CreateAuthorizedClient(
            "PDV",
            SettingsEndpoint.SettingsTag,
            includeActorClaims: false);

        using var response = await client.GetAsync("/api/v1/pdv/configuracoes");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReturnsTheReadOnlyGroupsAndForwardsTheMachineName()
    {
        using var client = CreateAuthorizedClient("PDV", SettingsEndpoint.SettingsTag);

        using var response = await client.GetAsync("/api/v1/pdv/configuracoes?machine=DESKTOP-75MMA79");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("1", root.GetProperty("companyId").GetString());

        var groups = root.GetProperty("groups");
        Assert.Equal(2, groups.GetArrayLength());
        var pdvGroup = groups[0];
        Assert.Equal("pdv", pdvGroup.GetProperty("id").GetString());
        Assert.Equal("PDV", pdvGroup.GetProperty("title").GetString());

        var items = pdvGroup.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("PDV_TAMANHO_FONTE", items[0].GetProperty("key").GetString());
        Assert.Equal("12", items[0].GetProperty("value").GetString());
        Assert.Equal("12", items[0].GetProperty("displayValue").GetString());
        Assert.True(items[0].GetProperty("isSet").GetBoolean());
        Assert.False(items[0].GetProperty("isSecret").GetBoolean());

        Assert.Equal("Sim", items[1].GetProperty("displayValue").GetString());
        Assert.Equal("—", items[2].GetProperty("displayValue").GetString());
        Assert.False(items[2].GetProperty("isSet").GetBoolean());

        var status = groups[1].GetProperty("items")[0];
        Assert.Equal("CERTIFICADO_STATUS", status.GetProperty("key").GetString());
        Assert.Equal(JsonValueKind.Null, status.GetProperty("value").ValueKind);
        Assert.Equal("Configurado", status.GetProperty("displayValue").GetString());
        Assert.False(status.GetProperty("isSecret").GetBoolean());
        Assert.Equal("status", status.GetProperty("kind").GetString());

        Assert.Equal(1, _repository.LastCompanyId);
        Assert.Equal("DESKTOP-75MMA79", _repository.LastMachineName);
    }

    [Fact]
    public async Task OmitsTheMachineWhenNotInformedAndValidatesItsLength()
    {
        using var client = CreateAuthorizedClient("PDV", SettingsEndpoint.SettingsTag);

        using var withoutMachine = await client.GetAsync("/api/v1/pdv/configuracoes");
        Assert.Equal(HttpStatusCode.OK, withoutMachine.StatusCode);
        Assert.Null(_repository.LastMachineName);

        using var blankMachine = await client.GetAsync("/api/v1/pdv/configuracoes?machine=%20%20");
        Assert.Equal(HttpStatusCode.OK, blankMachine.StatusCode);
        Assert.Null(_repository.LastMachineName);

        var tooLong = new string('a', PdvSettingsRules.MaximumMachineNameLength + 1);
        using var invalid = await client.GetAsync($"/api/v1/pdv/configuracoes?machine={tooLong}");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains(
            "machine",
            await invalid.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void CatalogHasUniqueKeysAndNeverExposesSecrets()
    {
        var keys = PdvSettingsCatalog.Groups
            .SelectMany(group => group.Items)
            .Select(item => item.Key)
            .ToArray();
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains("PDV_TAMANHO_FONTE", keys);
        Assert.Contains("ESTOQUE_PERMITENEGATIVO", keys);
        Assert.Contains("NFCE_AMBIENTE", keys);
        Assert.Contains("PREVENDA_ATIVO", keys);
        Assert.DoesNotContain(keys, PdvSettingsRules.IsSecretKey);
        Assert.DoesNotContain(keys, key => key.StartsWith("MAIL_", StringComparison.Ordinal) && key != "MAIL_STATUS");
        Assert.DoesNotContain(keys, key => key.Contains("CERTIFICADO_", StringComparison.Ordinal) && key != "CERTIFICADO_STATUS");
        Assert.DoesNotContain(keys, key => key.StartsWith("MONITOR_", StringComparison.Ordinal));

        var values = new Dictionary<string, string?>
        {
            ["MAIL_SMTP"] = "smtp.empresa.com",
            ["MAIL_SENHA"] = "outro-segredo",
            ["CERTIFICADO_CAMINHO"] = @"C:\certificado\empresa.pfx",
            ["CERTIFICADO_SENHA"] = "segredo",
            ["PDV_TAMANHO_FONTE"] = " 12 ",
            ["PREVENDA_ATIVO"] = "1",
            ["CAIXA_TPABERTURA"] = "1",
            ["NFCE_AMBIENTE"] = "1",
            ["TXENTREGA_FORMA"] = "2",
            ["ESTOQUE_PERMITENEGATIVO"] = "S",
            ["PDV_PREVENDA"] = "N"
        };

        var groups = PdvSettingsCatalog.Groups
            .Select(group => PdvSettingsCatalog.BuildGroup(group, values))
            .ToArray();
        var items = groups.SelectMany(group => group.Items).ToArray();
        Assert.DoesNotContain(items, item => item.IsSecret);

        foreach (var groupId in new[] { "email", "certificado" })
        {
            var group = groups.Single(candidate => candidate.Id == groupId);
            var status = Assert.Single(group.Items);
            Assert.Equal(PdvSettingsRules.ValueKindStatus, status.Kind);
            Assert.Null(status.Value);
            Assert.Equal(PdvSettingsRules.ConfiguredDisplayValue, status.DisplayValue);
            Assert.True(status.IsSet);
        }

        var withoutEmailAndCertificate = PdvSettingsCatalog.Groups
            .Select(group => PdvSettingsCatalog.BuildGroup(group, new Dictionary<string, string?>()))
            .SelectMany(group => group.Items)
            .ToArray();
        var notConfigured = withoutEmailAndCertificate
            .Where(item => item.Kind == PdvSettingsRules.ValueKindStatus)
            .ToArray();
        Assert.Equal(2, notConfigured.Length);
        Assert.All(notConfigured, item =>
        {
            Assert.Equal(PdvSettingsRules.NotConfiguredDisplayValue, item.DisplayValue);
            Assert.False(item.IsSet);
        });

        Assert.Equal("12", items.Single(item => item.Key == "PDV_TAMANHO_FONTE").Value);
        Assert.Equal("Sim", items.Single(item => item.Key == "PREVENDA_ATIVO").DisplayValue);
        Assert.Equal("Saldo anterior", items.Single(item => item.Key == "CAIXA_TPABERTURA").DisplayValue);
        Assert.Equal("Produção", items.Single(item => item.Key == "NFCE_AMBIENTE").DisplayValue);
        Assert.Equal("Por km de distância", items.Single(item => item.Key == "TXENTREGA_FORMA").DisplayValue);
        Assert.Equal("Sim", items.Single(item => item.Key == "ESTOQUE_PERMITENEGATIVO").DisplayValue);
        Assert.Equal("Não", items.Single(item => item.Key == "PDV_PREVENDA").DisplayValue);
        Assert.DoesNotContain(
            items,
            item => item.Value is not null
                && (item.Value.Contains("segredo", StringComparison.Ordinal)
                    || item.Value.Contains("smtp", StringComparison.Ordinal)));
        Assert.DoesNotContain(
            items,
            item => item.Value is not null
                && (item.Value.Contains("certificado", StringComparison.OrdinalIgnoreCase)
                    || item.Value.Contains("empresa.pfx", StringComparison.Ordinal)));

        Assert.Equal("—", PdvSettingsFormatter.Format(PdvSettingsRules.ValueKindFlag, null));
        Assert.Equal("—", PdvSettingsFormatter.Format(PdvSettingsRules.ValueKindText, "  "));
        Assert.Equal("••••••", PdvSettingsFormatter.Format(PdvSettingsRules.ValueKindSecret, "x"));
        Assert.Equal("?", PdvSettingsFormatter.Format(PdvSettingsRules.ValueKindFlag, "?"));
        Assert.Equal("9", PdvSettingsFormatter.Format(
            PdvSettingsRules.ValueKindOption,
            "9",
            new Dictionary<string, string> { ["1"] = "Um" }));
        Assert.Equal("Um", PdvSettingsFormatter.Format(
            PdvSettingsRules.ValueKindOption,
            "1",
            new Dictionary<string, string> { ["1"] = "Um" }));
    }

    [Fact]
    public void MachineGroupShowsThePdvRegistrationAndScale()
    {
        var record = new MySqlPdvSettingsRepository.MachineRecord(
            "000004",
            "PDV004",
            MySqlPdvSettingsRepository.ActivePdvStatus,
            "EPSON TM-T20 Receipt5",
            "COM1",
            0,
            @"C:\certificado\empresa.pfx",
            1,
            "COM2",
            9600,
            8,
            0,
            0,
            0);

        var group = MySqlPdvSettingsRepository.BuildMachineGroup("DESKTOP-75MMA79", record);
        Assert.Equal(PdvSettingsRules.MachineGroupId, group.Id);
        Assert.Equal(PdvSettingsRules.MachineGroupTitle, group.Title);

        PdvSettingItem Item(string key) => group.Items.Single(item => item.Key == key);
        Assert.Equal("DESKTOP-75MMA79", Item("NMMAQUINA").DisplayValue);
        Assert.Equal("Ativo", Item("STPDV").DisplayValue);
        Assert.Equal("000004", Item("CDPDV").DisplayValue);
        Assert.Equal("PDV004", Item("DSPDV").DisplayValue);
        Assert.Equal("EPSON TM-T20 Receipt5", Item("NMIMPRESSORA").DisplayValue);
        Assert.Equal("COM1", Item("DSPORTAIMPRESSORA").DisplayValue);
        Assert.Equal("Não", Item("STGAVETA").DisplayValue);
        var certificate = Item("DSCAMINHO_CERT");
        Assert.Equal(PdvSettingsRules.ValueKindStatus, certificate.Kind);
        Assert.Equal(PdvSettingsRules.ConfiguredDisplayValue, certificate.DisplayValue);
        Assert.Null(certificate.Value);
        Assert.True(certificate.IsSet);
        Assert.DoesNotContain(
            group.Items,
            item => item.Value is not null && item.Value.Contains("empresa.pfx", StringComparison.Ordinal));
        Assert.Equal("COM2", Item("DSPORTABAL").DisplayValue);
        Assert.Equal("9600", Item("NUBAUDRATEBAL").DisplayValue);

        var withoutCertificate = MySqlPdvSettingsRepository.BuildMachineGroup(
            "DESKTOP-75MMA79",
            record with { CertificatePath = null });
        var missingCertificate = withoutCertificate.Items.Single(item => item.Key == "DSCAMINHO_CERT");
        Assert.Equal(PdvSettingsRules.NotConfiguredDisplayValue, missingCertificate.DisplayValue);
        Assert.False(missingCertificate.IsSet);

        var noScale = MySqlPdvSettingsRepository.BuildMachineGroup(
            "DESKTOP-75MMA79",
            record with { ScaleModel = -1 });
        Assert.Contains(noScale.Items, item =>
            item.Key == "CDMODELOBAL" && item.DisplayValue == "Não configurada");
        Assert.DoesNotContain(noScale.Items, item => item.Key == "DSPORTABAL");

        var unassociated = MySqlPdvSettingsRepository.BuildMachineGroup("DESKTOP-X", null);
        Assert.Equal("DESKTOP-X", unassociated.Items.Single(item => item.Key == "NMMAQUINA").DisplayValue);
        Assert.Contains("Não há PDV associado", unassociated.Description, StringComparison.Ordinal);
        Assert.Equal("—", unassociated.Items.Single(item => item.Key == "STPDV").DisplayValue);
    }

    [Fact]
    public void RepositorySqlIsReadOnlyAndNeverSelectsPasswords()
    {
        var statements = new[]
        {
            MySqlPdvSettingsRepository.SelectConfigSql,
            MySqlPdvSettingsRepository.SelectMachineSql
        };
        foreach (var statement in statements)
        {
            var upper = statement.ToUpperInvariant();
            Assert.StartsWith("SELECT", upper, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", upper, StringComparison.Ordinal);
            Assert.DoesNotContain("UPDATE", upper, StringComparison.Ordinal);
            Assert.DoesNotContain("DELETE", upper, StringComparison.Ordinal);
            Assert.DoesNotContain("SENHA", upper, StringComparison.Ordinal);
        }

        Assert.Contains("FROM config WHERE IDEMPRESA = @companyId", MySqlPdvSettingsRepository.SelectConfigSql, StringComparison.Ordinal);
        Assert.Contains("FROM pdv WHERE IDEMPRESA = @companyId AND NMMAQUINA = @machineName", MySqlPdvSettingsRepository.SelectMachineSql, StringComparison.Ordinal);
    }

    private HttpClient CreateAuthorizedClient(
        string application,
        string permission,
        bool includeActorClaims = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(application, permission, includeActorClaims));
        return client;
    }

    private static string CreateToken(
        string application,
        string permission,
        bool includeActorClaims)
    {
        var claims = new List<Claim>
        {
            new("application", application),
            new("permission", permission)
        };
        if (includeActorClaims)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
            claims.Add(new Claim("company_id", "1"));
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

public sealed class PdvSettingsUnconfiguredApiTests : IClassFixture<PdvUnconfiguredApiFactory>
{
    private readonly PdvUnconfiguredApiFactory _factory;

    public PdvSettingsUnconfiguredApiTests(PdvUnconfiguredApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Returns503WhenLegacyConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var response = await client.GetAsync("/api/v1/pdv/configuracoes");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("LEGACY_DATABASE_UNAVAILABLE", body, StringComparison.Ordinal);
    }

    private static string CreateToken()
    {
        var claims = new List<Claim>
        {
            new("application", "PDV"),
            new("permission", SettingsEndpoint.SettingsTag),
            new(JwtRegisteredClaimNames.Sub, "9"),
            new("company_id", "1")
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
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
