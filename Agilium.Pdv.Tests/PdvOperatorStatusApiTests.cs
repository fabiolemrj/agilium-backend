using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.PDV.API.Operator;
using Agilium.PDV.Application.Operator;
using Agilium.PDV.Application.Sale;
using Agilium.PDV.Application.Settings;
using Agilium.PDV.Application.Shift;
using Agilium.PDV.Infrastructure.Operator;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Pdv.Tests;

public sealed class PdvOperatorStatusApiTests : IClassFixture<PdvApiFactory>
{
    private readonly PdvApiFactory _factory;

    public PdvOperatorStatusApiTests(PdvApiFactory factory)
    {
        _factory = factory;
        ((TestOperatorStatusRepository)_factory.Services
            .GetRequiredService<IOperatorStatusRepository>()).Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorized()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/pdv/operator/status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RequiresPdvApplicationAndTurnOrCashPermission()
    {
        using var managerToken = CreateAuthorizedClient("MANAGER", "TAG:2135");
        using var managerResponse = await managerToken.GetAsync("/api/v1/pdv/operator/status");
        Assert.Equal(HttpStatusCode.Forbidden, managerResponse.StatusCode);

        using var unrelatedTag = CreateAuthorizedClient("PDV", "TAG:2143");
        using var unrelatedResponse = await unrelatedTag.GetAsync("/api/v1/pdv/operator/status");
        Assert.Equal(HttpStatusCode.Forbidden, unrelatedResponse.StatusCode);

        using var wrongTag = CreateAuthorizedClient("PDV", "TAG:21350");
        using var wrongTagResponse = await wrongTag.GetAsync("/api/v1/pdv/operator/status");
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagResponse.StatusCode);
    }

    [Theory]
    [InlineData("TAG:2134")]
    [InlineData("TAG:2135")]
    [InlineData("TAG:2136")]
    [InlineData("TAG:2137")]
    [InlineData("TAG:2138")]
    [InlineData("TAG:2139")]
    public async Task TurnAndCashPermissionsReturnOperatorStatus(string permission)
    {
        using var client = CreateAuthorizedClient("PDV", permission);

        using var response = await client.GetAsync("/api/v1/pdv/operator/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StatusReturnsTheLegacyProjectionForTheJwtActor()
    {
        using var client = CreateAuthorizedClient("PDV", "TAG:2138");

        using var response = await client.GetAsync("/api/v1/pdv/operator/status");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("1", root.GetProperty("companyId").GetString());
        Assert.Equal("9", root.GetProperty("userId").GetString());
        Assert.Equal("3", root.GetProperty("funcId").GetString());
        var turn = root.GetProperty("turn");
        Assert.Equal("100", turn.GetProperty("turnId").GetString());
        Assert.Equal(7, turn.GetProperty("number").GetInt32());
        Assert.Equal("2026-12-27", turn.GetProperty("turnDate").GetString());
        Assert.Equal("2026-12-27 08:00:00", turn.GetProperty("openedAt").GetString());
        Assert.Equal("9", turn.GetProperty("openedByUserId").GetString());
        var cash = root.GetProperty("cash");
        Assert.Equal("200", cash.GetProperty("cashId").GetString());
        Assert.Equal("100", cash.GetProperty("turnId").GetString());
        Assert.Equal("5", cash.GetProperty("pdvId").GetString());
        Assert.Equal("3", cash.GetProperty("funcId").GetString());
        Assert.Equal(12, cash.GetProperty("number").GetInt32());
        Assert.Equal(1, cash.GetProperty("status").GetInt32());
        Assert.Equal(100.00m, cash.GetProperty("openingAmount").GetDecimal());
        Assert.Equal(50.25m, cash.GetProperty("salesTotal").GetDecimal());
        Assert.Equal(10.00m, cash.GetProperty("suppliesTotal").GetDecimal());
        Assert.Equal(5.10m, cash.GetProperty("withdrawalsTotal").GetDecimal());
        Assert.Equal(155.15m, cash.GetProperty("balance").GetDecimal());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StatusReturnsNullTurnAndCashWhenNothingIsOpen()
    {
        var repository = (TestOperatorStatusRepository)_factory.Services
            .GetRequiredService<IOperatorStatusRepository>();
        repository.SetEmpty();

        using var client = CreateAuthorizedClient("PDV", "TAG:2134");
        using var response = await client.GetAsync("/api/v1/pdv/operator/status");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("turn").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("cash").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("funcId").ValueKind);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("PDV", "TAG:2135", includeActorClaims: false));

        using var response = await client.GetAsync("/api/v1/pdv/operator/status");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void StatusQueriesAreReadOnlyAndParameterized()
    {
        string[] statements =
        [
            MySqlOperatorStatusRepository.SelectFuncIdSql,
            MySqlOperatorStatusRepository.SelectOpenTurnSql,
            MySqlOperatorStatusRepository.SelectOpenCashSql,
            MySqlOperatorStatusRepository.SelectCashSalesSql,
            MySqlOperatorStatusRepository.SelectCashMovementSql
        ];

        foreach (var statement in statements)
        {
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("@userId", MySqlOperatorStatusRepository.SelectFuncIdSql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlOperatorStatusRepository.SelectOpenTurnSql, StringComparison.Ordinal);
        Assert.Contains("DTHRFIM IS NULL", MySqlOperatorStatusRepository.SelectOpenTurnSql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlOperatorStatusRepository.SelectOpenCashSql, StringComparison.Ordinal);
        Assert.Contains("@funcId", MySqlOperatorStatusRepository.SelectOpenCashSql, StringComparison.Ordinal);
        Assert.Contains("STCAIXA = 1", MySqlOperatorStatusRepository.SelectOpenCashSql, StringComparison.Ordinal);
        Assert.Contains("STVENDA = 1", MySqlOperatorStatusRepository.SelectCashSalesSql, StringComparison.Ordinal);
        Assert.Contains("@cashId", MySqlOperatorStatusRepository.SelectCashSalesSql, StringComparison.Ordinal);
        Assert.Contains("TPMOV = @movementType", MySqlOperatorStatusRepository.SelectCashMovementSql, StringComparison.Ordinal);

        Assert.Equal(1, MySqlOperatorStatusRepository.OpenCashStatus);
        Assert.Equal(1, MySqlOperatorStatusRepository.ActiveSaleStatus);
        Assert.Equal(1, MySqlOperatorStatusRepository.WithdrawalMovementType);
        Assert.Equal(2, MySqlOperatorStatusRepository.SupplyMovementType);
        Assert.Equal(155.15m, MySqlOperatorStatusRepository.RoundMoney(155.154m));
        Assert.Equal(155.16m, MySqlOperatorStatusRepository.RoundMoney(155.155m));
    }

    private HttpClient CreateAuthorizedClient(string application, string permission)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(application, permission));
        return client;
    }

    private static string CreateToken(
        string application,
        string permission,
        bool includeActorClaims = true)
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

public sealed class PdvUnconfiguredApiTests : IClassFixture<PdvUnconfiguredApiFactory>
{
    private readonly PdvUnconfiguredApiFactory _factory;

    public PdvUnconfiguredApiTests(PdvUnconfiguredApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task StatusReturns503WhenLegacyConnectionIsMissing()
    {
        var claims = new[]
        {
            new Claim("application", "PDV"),
            new Claim("permission", "TAG:2135"),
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

        using var response = await client.GetAsync("/api/v1/pdv/operator/status");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("LEGACY_DATABASE_UNAVAILABLE", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CompaniesReturns503WhenLegacyConnectionIsMissing()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/auth/companies");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("AUTHENTICATION_NOT_CONFIGURED", body, StringComparison.Ordinal);
    }
}

public sealed class PdvApiFactory : WebApplicationFactory<Program>
{
    public const string TestSigningKey = "unit-test-only-key-with-at-least-32-bytes";
    public const string TestIssuer = "https://test.invalid";
    public const string TestAudience = "agilium-pdv-tests";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = TestSigningKey,
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOperatorStatusRepository>();
            services.AddSingleton<IOperatorStatusRepository, TestOperatorStatusRepository>();
            services.RemoveAll<IShiftWriteRepository>();
            services.AddSingleton<IShiftWriteRepository, TestShiftWriteRepository>();
            services.RemoveAll<ISaleRepository>();
            services.AddSingleton<ISaleRepository, TestSaleRepository>();
            services.RemoveAll<IPdvSettingsRepository>();
            services.AddSingleton<IPdvSettingsRepository, TestPdvSettingsRepository>();
        });
    }
}

public sealed class PdvUnconfiguredApiFactory : WebApplicationFactory<Program>
{
    private readonly string? _previousConnectionString;

    public PdvUnconfiguredApiFactory()
    {
        _previousConnectionString = Environment.GetEnvironmentVariable(
            "AGILIUM_LEGACY_MYSQL_CONNECTION_STRING");
        Environment.SetEnvironmentVariable("AGILIUM_LEGACY_MYSQL_CONNECTION_STRING", null);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = PdvApiFactory.TestSigningKey,
                ["Jwt:Issuer"] = PdvApiFactory.TestIssuer,
                ["Jwt:Audience"] = PdvApiFactory.TestAudience,
                ["ConnectionStrings:LegacyMySql"] = null
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Environment.SetEnvironmentVariable(
            "AGILIUM_LEGACY_MYSQL_CONNECTION_STRING",
            _previousConnectionString);
    }
}

internal sealed class TestOperatorStatusRepository : IOperatorStatusRepository
{
    private bool _empty;

    public Task<OperatorStatus> GetAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        if (_empty || companyId != 1 || userId != 9)
        {
            return Task.FromResult(new OperatorStatus(
                companyId.ToString(),
                userId.ToString(),
                null,
                null,
                null));
        }

        OperatorStatus status = new(
            "1",
            "9",
            "3",
            new OpenTurnStatus(
                "100",
                7,
                "2026-12-27",
                "2026-12-27 08:00:00",
                "9"),
            new OpenCashStatus(
                "200",
                "100",
                "5",
                "3",
                12,
                1,
                "2026-12-27 08:05:00",
                100.00m,
                50.25m,
                10.00m,
                5.10m,
                155.15m));
        return Task.FromResult(status);
    }

    public void Reset()
    {
        _empty = false;
    }

    public void SetEmpty()
    {
        _empty = true;
    }
}
