using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.PDV.API.Operator;
using Agilium.PDV.API.Shift;
using Agilium.PDV.Application.Operator;
using Agilium.PDV.Application.Shift;
using Agilium.PDV.Infrastructure.Shift;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Pdv.Tests;

public sealed class PdvShiftWriteApiTests : IClassFixture<PdvApiFactory>
{
    private readonly PdvApiFactory _factory;
    private readonly TestShiftWriteRepository _repository;

    public PdvShiftWriteApiTests(PdvApiFactory factory)
    {
        _factory = factory;
        _repository = (TestShiftWriteRepository)_factory.Services
            .GetRequiredService<IShiftWriteRepository>();
        _repository.Reset();
    }

    [Theory]
    [InlineData("/api/v1/pdv/turno/abrir")]
    [InlineData("/api/v1/pdv/turno/fechar")]
    [InlineData("/api/v1/pdv/caixa/abrir")]
    [InlineData("/api/v1/pdv/caixa/fechar")]
    [InlineData("/api/v1/pdv/caixa/sangria")]
    [InlineData("/api/v1/pdv/caixa/suprimento")]
    public async Task MissingTokenIsUnauthorized(string path)
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(path, new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheExactTagAndThePdvApplication()
    {
        using var managerApp = CreateAuthorizedClient("MANAGER", ShiftEndpoint.OpenTurnTag);
        using var wrongApp = await managerApp.PostAsJsonAsync(
            "/api/v1/pdv/turno/abrir",
            new { });
        Assert.Equal(HttpStatusCode.Forbidden, wrongApp.StatusCode);

        using var viewer = CreateAuthorizedClient("PDV", OperatorStatusEndpoint.TurnPermissionParentTag);
        using var parentOnly = await viewer.PostAsJsonAsync("/api/v1/pdv/turno/abrir", new { });
        Assert.Equal(HttpStatusCode.Forbidden, parentOnly.StatusCode);

        using var unrelated = CreateAuthorizedClient("PDV", "TAG:2143");
        using var distinct = await unrelated.PostAsJsonAsync("/api/v1/pdv/turno/abrir", new { });
        Assert.Equal(HttpStatusCode.Forbidden, distinct.StatusCode);

        using var withdrawalOnly = CreateAuthorizedClient("PDV", ShiftEndpoint.WithdrawalTag);
        using var supplyDenied = await withdrawalOnly.PostAsJsonAsync(
            "/api/v1/pdv/caixa/suprimento",
            new { amount = 1m, description = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, supplyDenied.StatusCode);
    }

    [Fact]
    public async Task OpenTurnReturnsCreatedOrConflict()
    {
        using var client = CreateAuthorizedClient("PDV", ShiftEndpoint.OpenTurnTag);

        using var created = await client.PostAsync("/api/v1/pdv/turno/abrir", null);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var root = createdJson.RootElement;
        Assert.Equal("100", root.GetProperty("turnId").GetString());
        Assert.Equal(7, root.GetProperty("number").GetInt32());
        Assert.Equal("2026-12-27", root.GetProperty("turnDate").GetString());
        Assert.Equal("2026-12-27 08:00:00", root.GetProperty("openedAt").GetString());
        Assert.Equal("9", root.GetProperty("openedByUserId").GetString());
        Assert.Equal(1, _repository.LastCompanyId);
        Assert.Equal(9, _repository.LastUserId);

        _repository.TurnOpenOutcome = TurnOpenOutcome.AlreadyOpen;
        using var conflict = await client.PostAsync("/api/v1/pdv/turno/abrir", null);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains(
            "TURN_ALREADY_OPEN",
            await conflict.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task CloseTurnMapsOutcomesAndValidatesObservations()
    {
        using var client = CreateAuthorizedClient("PDV", ShiftEndpoint.CloseTurnTag);

        using var tooLong = await client.PostAsJsonAsync(
            "/api/v1/pdv/turno/fechar",
            new { observations = new string('a', ShiftEndpoint.MaximumObservationLength + 1) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        using var closed = await client.PostAsJsonAsync(
            "/api/v1/pdv/turno/fechar",
            new { observations = "  Fechamento normal  " });
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        using var closedJson = JsonDocument.Parse(await closed.Content.ReadAsStringAsync());
        Assert.Equal("100", closedJson.RootElement.GetProperty("turnId").GetString());
        Assert.Equal(7, closedJson.RootElement.GetProperty("number").GetInt32());
        Assert.Equal("Fechamento normal", _repository.LastObservations);

        _repository.TurnCloseOutcome = TurnCloseOutcome.NotFound;
        using var notOpen = await client.PostAsJsonAsync(
            "/api/v1/pdv/turno/fechar",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.Conflict, notOpen.StatusCode);
        Assert.Contains(
            "TURN_NOT_OPEN",
            await notOpen.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.TurnCloseOutcome = TurnCloseOutcome.HasOpenCash;
        using var hasOpenCash = await client.PostAsJsonAsync(
            "/api/v1/pdv/turno/fechar",
            new { observations = (string?)null });
        Assert.Equal(HttpStatusCode.Conflict, hasOpenCash.StatusCode);
        Assert.Contains(
            "TURN_HAS_OPEN_CASH",
            await hasOpenCash.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpenCashValidatesMachineAndMapsOutcomes()
    {
        using var client = CreateAuthorizedClient("PDV", ShiftEndpoint.OpenCashTag);

        foreach (var payload in new object[]
                 {
                     new { machineName = (string?)null },
                     new { machineName = "   " },
                     new { machineName = new string('m', ShiftEndpoint.MaximumMachineNameLength + 1) }
                 })
        {
            using var invalid = await client.PostAsJsonAsync("/api/v1/pdv/caixa/abrir", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await client.PostAsJsonAsync(
            "/api/v1/pdv/caixa/abrir",
            new { machineName = "  CAIXA-01  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var root = createdJson.RootElement;
        Assert.Equal("200", root.GetProperty("cashId").GetString());
        Assert.Equal("100", root.GetProperty("turnId").GetString());
        Assert.Equal("5", root.GetProperty("pdvId").GetString());
        Assert.Equal("3", root.GetProperty("funcId").GetString());
        Assert.Equal(12, root.GetProperty("number").GetInt32());
        Assert.Equal(100.00m, root.GetProperty("openingAmount").GetDecimal());
        Assert.Equal(10.00m, root.GetProperty("openingSupply").GetDecimal());
        Assert.Equal("CAIXA-01", _repository.LastMachineName);

        foreach (var (outcome, error) in new (CashOpenOutcome, string)[]
                 {
                     (CashOpenOutcome.OperatorWithoutEmployee, "OPERATOR_NOT_LINKED_TO_EMPLOYEE"),
                     (CashOpenOutcome.TurnNotOpen, "TURN_NOT_OPEN"),
                     (CashOpenOutcome.CashAlreadyOpen, "CASH_ALREADY_OPEN"),
                     (CashOpenOutcome.PdvNotFound, "PDV_NOT_ASSOCIATED")
                 })
        {
            _repository.CashOpenOutcome = outcome;
            using var conflict = await client.PostAsJsonAsync(
                "/api/v1/pdv/caixa/abrir",
                new { machineName = "CAIXA-01" });
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Contains(
                error,
                await conflict.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task CloseCashValidatesWithdrawalAmountAndMapsOutcomes()
    {
        using var client = CreateAuthorizedClient("PDV", ShiftEndpoint.CloseCashTag);

        foreach (var payload in new object[]
                 {
                     new { finalWithdrawalAmount = -1m },
                     new { finalWithdrawalAmount = 1_000_000_000_000m }
                 })
        {
            using var invalid = await client.PostAsJsonAsync("/api/v1/pdv/caixa/fechar", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var closed = await client.PostAsJsonAsync(
            "/api/v1/pdv/caixa/fechar",
            new
            {
                finalWithdrawalAmount = 12.34m,
                finalWithdrawalDescription = " Sangria final ",
                machineName = " CAIXA-01 "
            });
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        using var closedJson = JsonDocument.Parse(await closed.Content.ReadAsStringAsync());
        Assert.Equal("200", closedJson.RootElement.GetProperty("cashId").GetString());
        Assert.Equal(155.15m, closedJson.RootElement.GetProperty("closingAmount").GetDecimal());
        Assert.Equal(12.34m, _repository.LastFinalWithdrawalAmount);
        Assert.Equal("Sangria final", _repository.LastFinalWithdrawalDescription);
        Assert.Equal("CAIXA-01", _repository.LastMachineName);

        _repository.CashCloseOutcome = CashCloseOutcome.NotFound;
        using var notOpen = await client.PostAsJsonAsync(
            "/api/v1/pdv/caixa/fechar",
            new { finalWithdrawalAmount = 0m });
        Assert.Equal(HttpStatusCode.Conflict, notOpen.StatusCode);
        Assert.Contains(
            "CASH_NOT_OPEN",
            await notOpen.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.CashCloseOutcome = CashCloseOutcome.PendingOrders;
        _repository.PendingOrders = 3;
        using var pending = await client.PostAsJsonAsync(
            "/api/v1/pdv/caixa/fechar",
            new { finalWithdrawalAmount = 0m });
        Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
        using var pendingJson = JsonDocument.Parse(await pending.Content.ReadAsStringAsync());
        Assert.Equal("CASH_HAS_PENDING_ORDERS", pendingJson.RootElement.GetProperty("error").GetString());
        Assert.Equal(3, pendingJson.RootElement.GetProperty("pendingOrders").GetInt32());

        _repository.CashCloseOutcome = CashCloseOutcome.MachineMismatch;
        _repository.OpenMachineName = "CAIXA-02";
        using var mismatch = await client.PostAsJsonAsync(
            "/api/v1/pdv/caixa/fechar",
            new { machineName = "CAIXA-01" });
        Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        using var mismatchJson = JsonDocument.Parse(await mismatch.Content.ReadAsStringAsync());
        Assert.Equal(
            "CASH_OPENED_ON_ANOTHER_MACHINE",
            mismatchJson.RootElement.GetProperty("error").GetString());
        Assert.Equal("CAIXA-02", mismatchJson.RootElement.GetProperty("openMachineName").GetString());
    }

    [Fact]
    public async Task CashMovementValidatesPayloadAndMapsOutcomes()
    {
        using var withdrawalClient = CreateAuthorizedClient("PDV", ShiftEndpoint.WithdrawalTag);
        using var supplyClient = CreateAuthorizedClient("PDV", ShiftEndpoint.SupplyTag);

        foreach (var payload in new object[]
                 {
                     new { amount = (decimal?)null, description = "x" },
                     new { amount = 0m, description = "x" },
                     new { amount = -5m, description = "x" },
                     new { amount = 10m, description = "   " },
                     new { amount = 10m, description = new string('d', ShiftEndpoint.MaximumMovementDescriptionLength + 1) },
                     new { amount = 10m, description = "x", machineName = new string('m', ShiftEndpoint.MaximumMachineNameLength + 1) }
                 })
        {
            using var invalid = await withdrawalClient.PostAsJsonAsync(
                "/api/v1/pdv/caixa/sangria",
                payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var withdrawal = await withdrawalClient.PostAsJsonAsync(
            "/api/v1/pdv/caixa/sangria",
            new { amount = 25.50m, description = " Retirada para banco ", machineName = "CAIXA-01" });
        Assert.Equal(HttpStatusCode.Created, withdrawal.StatusCode);
        using var withdrawalJson = JsonDocument.Parse(await withdrawal.Content.ReadAsStringAsync());
        Assert.Equal("withdrawal", withdrawalJson.RootElement.GetProperty("type").GetString());
        Assert.Equal(25.50m, withdrawalJson.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal(CashMovementType.Withdrawal, _repository.LastMovementType);
        Assert.Equal(25.50m, _repository.LastMovementAmount);

        using var supply = await supplyClient.PostAsJsonAsync(
            "/api/v1/pdv/caixa/suprimento",
            new { amount = 100m, description = "Troco" });
        Assert.Equal(HttpStatusCode.Created, supply.StatusCode);
        using var supplyJson = JsonDocument.Parse(await supply.Content.ReadAsStringAsync());
        Assert.Equal("supply", supplyJson.RootElement.GetProperty("type").GetString());
        Assert.Equal(CashMovementType.Supply, _repository.LastMovementType);

        _repository.MovementOutcome = CashMovementOutcome.NotFound;
        using var notOpen = await withdrawalClient.PostAsJsonAsync(
            "/api/v1/pdv/caixa/sangria",
            new { amount = 1m, description = "x" });
        Assert.Equal(HttpStatusCode.Conflict, notOpen.StatusCode);
        Assert.Contains(
            "CASH_NOT_OPEN",
            await notOpen.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        _repository.MovementOutcome = CashMovementOutcome.MachineMismatch;
        _repository.OpenMachineName = "CAIXA-02";
        using var mismatch = await withdrawalClient.PostAsJsonAsync(
            "/api/v1/pdv/caixa/sangria",
            new { amount = 1m, description = "x", machineName = "CAIXA-01" });
        Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        Assert.Contains(
            "CASH_OPENED_ON_ANOTHER_MACHINE",
            await mismatch.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejectedOnEveryWriteEndpoint()
    {
        string[] endpoints =
        [
            "/api/v1/pdv/turno/abrir",
            "/api/v1/pdv/turno/fechar",
            "/api/v1/pdv/caixa/abrir",
            "/api/v1/pdv/caixa/fechar",
            "/api/v1/pdv/caixa/sangria",
            "/api/v1/pdv/caixa/suprimento"
        ];
        string[] permissions =
        [
            ShiftEndpoint.OpenTurnTag,
            ShiftEndpoint.CloseTurnTag,
            ShiftEndpoint.OpenCashTag,
            ShiftEndpoint.CloseCashTag,
            ShiftEndpoint.WithdrawalTag,
            ShiftEndpoint.SupplyTag
        ];

        for (var index = 0; index < endpoints.Length; index++)
        {
            using var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateToken("PDV", permissions[index], includeActorClaims: false));
            using var response = await client.PostAsJsonAsync(
                endpoints[index],
                new { machineName = "CAIXA-01", amount = 1m, description = "x" });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Contains(
                "ACTOR_NOT_IDENTIFIED",
                await response.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ShiftWriteStatementsAreParameterizedAndMatchLegacyRules()
    {
        string[] readStatements =
        [
            MySqlShiftWriteRepository.SelectFuncIdSql,
            MySqlShiftWriteRepository.SelectOpenTurnForUpdateSql,
            MySqlShiftWriteRepository.SelectNextTurnNumberSql,
            MySqlShiftWriteRepository.SelectTurnDatesSql,
            MySqlShiftWriteRepository.CountOpenCashForTurnSql,
            MySqlShiftWriteRepository.SelectOpenCashForFuncForUpdateSql,
            MySqlShiftWriteRepository.SelectPdvByMachineSql,
            MySqlShiftWriteRepository.SelectConfigSql,
            MySqlShiftWriteRepository.SelectLastClosingBalanceSql,
            MySqlShiftWriteRepository.SelectSeqForUpdateSql,
            MySqlShiftWriteRepository.SelectCashPdvMachineSql,
            MySqlShiftWriteRepository.CountPendingOrdersSql,
            MySqlShiftWriteRepository.SelectCashOpeningSql,
            MySqlShiftWriteRepository.SelectCashSalesSql,
            MySqlShiftWriteRepository.SelectCashMovementSumSql,
            MySqlShiftWriteRepository.SelectCashCurrenciesSql
        ];
        foreach (var statement in readStatements)
        {
            var withoutLock = statement.Replace("FOR UPDATE", string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", withoutLock, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlShiftWriteRepository.InsertTurnSql,
            MySqlShiftWriteRepository.CloseTurnSql,
            MySqlShiftWriteRepository.InsertSeqSql,
            MySqlShiftWriteRepository.UpdateSeqSql,
            MySqlShiftWriteRepository.InsertCashSql,
            MySqlShiftWriteRepository.InsertCashMovementSql,
            MySqlShiftWriteRepository.UpdateCloseCashSql,
            MySqlShiftWriteRepository.InsertCashCurrencySql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FOR UPDATE", MySqlShiftWriteRepository.SelectOpenTurnForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("DTHRFIM IS NULL", MySqlShiftWriteRepository.SelectOpenTurnForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("DTTURNO = CURDATE()", MySqlShiftWriteRepository.SelectNextTurnNumberSql, StringComparison.Ordinal);
        Assert.Contains("(STCAIXA = 1) OR (DTHRFECH IS NULL)", MySqlShiftWriteRepository.CountOpenCashForTurnSql, StringComparison.Ordinal);
        Assert.Contains("IDUSUARIOINI", MySqlShiftWriteRepository.InsertTurnSql, StringComparison.Ordinal);
        Assert.Contains("STCAIXA", MySqlShiftWriteRepository.InsertCashSql, StringComparison.Ordinal);
        Assert.Contains("VLABT", MySqlShiftWriteRepository.InsertCashSql, StringComparison.Ordinal);
        Assert.Contains("TPMOV", MySqlShiftWriteRepository.InsertCashMovementSql, StringComparison.Ordinal);
        Assert.Contains("STMOV", MySqlShiftWriteRepository.InsertCashMovementSql, StringComparison.Ordinal);
        Assert.Contains("VLFECH", MySqlShiftWriteRepository.UpdateCloseCashSql, StringComparison.Ordinal);
        Assert.Contains("VLPAGO - VM.VLTROCO", MySqlShiftWriteRepository.SelectCashCurrenciesSql, StringComparison.Ordinal);
        Assert.Contains("IDCAIXA_MOEDA", MySqlShiftWriteRepository.InsertCashCurrencySql, StringComparison.Ordinal);
        Assert.Contains("NOT IN (0, 2, 4)", MySqlShiftWriteRepository.CountPendingOrdersSql, StringComparison.Ordinal);
        Assert.Equal("CAIXA", MySqlShiftWriteRepository.CashSequenceKey);
        Assert.Equal(1, MySqlShiftWriteRepository.CaixaOpeningTypePreviousBalance);
        Assert.Equal(1, MySqlShiftWriteRepository.WithdrawalMovementType);
        Assert.Equal(2, MySqlShiftWriteRepository.SupplyMovementType);
        Assert.Equal(50, MySqlShiftWriteRepository.FinalWithdrawalDescriptionLimit);

        Assert.Equal(-1, MySqlShiftWriteRepository.ParseConfigInt(null));
        Assert.Equal(-1, MySqlShiftWriteRepository.ParseConfigInt(""));
        Assert.Equal(1, MySqlShiftWriteRepository.ParseConfigInt(" 1 "));
        Assert.Equal(0m, MySqlShiftWriteRepository.ParseConfigDecimal(null));
        Assert.Equal(25.5m, MySqlShiftWriteRepository.ParseConfigDecimal("25.50"));
        Assert.Equal(25.5m, MySqlShiftWriteRepository.ParseConfigDecimal("25,50"));
        Assert.Equal(155.16m, MySqlShiftWriteRepository.RoundMoney(155.155m));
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

public sealed class PdvShiftUnconfiguredApiTests : IClassFixture<PdvUnconfiguredApiFactory>
{
    private readonly PdvUnconfiguredApiFactory _factory;

    public PdvShiftUnconfiguredApiTests(PdvUnconfiguredApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ShiftWritesReturn503WhenLegacyConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("PDV", ShiftEndpoint.OpenTurnTag));

        (string Path, object Payload)[] calls =
        [
            ("/api/v1/pdv/turno/abrir", new { }),
            ("/api/v1/pdv/turno/fechar", new { observations = (string?)null }),
            ("/api/v1/pdv/caixa/abrir", new { machineName = "CAIXA-01" }),
            ("/api/v1/pdv/caixa/fechar", new { finalWithdrawalAmount = 0m }),
            ("/api/v1/pdv/caixa/sangria", new { amount = 1m, description = "x" }),
            ("/api/v1/pdv/caixa/suprimento", new { amount = 1m, description = "x" })
        ];

        foreach (var (path, payload) in calls)
        {
            using var response = await client.PostAsJsonAsync(path, payload);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains(
                "LEGACY_DATABASE_UNAVAILABLE",
                await response.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }
    }

    private static string CreateToken(string application, string permission)
    {
        var claims = new List<Claim>
        {
            new("application", application),
            new("permission", permission),
            new("permission", ShiftEndpoint.OpenTurnTag),
            new("permission", ShiftEndpoint.CloseTurnTag),
            new("permission", ShiftEndpoint.OpenCashTag),
            new("permission", ShiftEndpoint.CloseCashTag),
            new("permission", ShiftEndpoint.WithdrawalTag),
            new("permission", ShiftEndpoint.SupplyTag),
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

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

internal sealed class TestShiftWriteRepository : IShiftWriteRepository
{
    public TurnOpenOutcome TurnOpenOutcome { get; set; } = TurnOpenOutcome.Success;

    public TurnCloseOutcome TurnCloseOutcome { get; set; } = TurnCloseOutcome.Success;

    public CashOpenOutcome CashOpenOutcome { get; set; } = CashOpenOutcome.Success;

    public CashCloseOutcome CashCloseOutcome { get; set; } = CashCloseOutcome.Success;

    public CashMovementOutcome MovementOutcome { get; set; } = CashMovementOutcome.Success;

    public int PendingOrders { get; set; } = 1;

    public string? OpenMachineName { get; set; } = "CAIXA-02";

    public long LastCompanyId { get; private set; }

    public long LastUserId { get; private set; }

    public string? LastObservations { get; private set; }

    public string? LastMachineName { get; private set; }

    public decimal? LastFinalWithdrawalAmount { get; private set; }

    public string? LastFinalWithdrawalDescription { get; private set; }

    public CashMovementType? LastMovementType { get; private set; }

    public decimal? LastMovementAmount { get; private set; }

    public void Reset()
    {
        TurnOpenOutcome = TurnOpenOutcome.Success;
        TurnCloseOutcome = TurnCloseOutcome.Success;
        CashOpenOutcome = CashOpenOutcome.Success;
        CashCloseOutcome = CashCloseOutcome.Success;
        MovementOutcome = CashMovementOutcome.Success;
        PendingOrders = 1;
        OpenMachineName = "CAIXA-02";
        LastObservations = null;
        LastMachineName = null;
        LastFinalWithdrawalAmount = null;
        LastFinalWithdrawalDescription = null;
        LastMovementType = null;
        LastMovementAmount = null;
    }

    public Task<TurnOpenResult> OpenTurnAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        return Task.FromResult(TurnOpenOutcome == TurnOpenOutcome.Success
            ? new TurnOpenResult(
                TurnOpenOutcome.Success,
                new OpenTurnStatus(
                    "100",
                    7,
                    "2026-12-27",
                    "2026-12-27 08:00:00",
                    userId.ToString()))
            : new TurnOpenResult(TurnOpenOutcome));
    }

    public Task<TurnCloseResult> CloseTurnAsync(
        long companyId,
        long userId,
        string? observations,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastObservations = observations;
        return Task.FromResult(TurnCloseOutcome == TurnCloseOutcome.Success
            ? new TurnCloseResult(TurnCloseOutcome.Success, "100", 7)
            : new TurnCloseResult(TurnCloseOutcome));
    }

    public Task<CashOpenResult> OpenCashAsync(
        long companyId,
        long userId,
        string machineName,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastMachineName = machineName;
        return Task.FromResult(CashOpenOutcome == CashOpenOutcome.Success
            ? new CashOpenResult(
                CashOpenOutcome.Success,
                "200",
                "100",
                "5",
                "3",
                12,
                100.00m,
                10.00m)
            : new CashOpenResult(CashOpenOutcome));
    }

    public Task<CashCloseResult> CloseCashAsync(
        long companyId,
        long userId,
        decimal? finalWithdrawalAmount,
        string? finalWithdrawalDescription,
        string? machineName,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastFinalWithdrawalAmount = finalWithdrawalAmount;
        LastFinalWithdrawalDescription = finalWithdrawalDescription?.Trim();
        LastMachineName = machineName;
        return Task.FromResult(CashCloseOutcome switch
        {
            CashCloseOutcome.Success => new CashCloseResult(
                CashCloseOutcome.Success,
                "200",
                155.15m),
            CashCloseOutcome.PendingOrders => new CashCloseResult(
                CashCloseOutcome.PendingOrders,
                PendingOrders: PendingOrders),
            CashCloseOutcome.MachineMismatch => new CashCloseResult(
                CashCloseOutcome.MachineMismatch,
                OpenMachineName: OpenMachineName),
            _ => new CashCloseResult(CashCloseOutcome.NotFound)
        });
    }

    public Task<CashMovementResult> AddCashMovementAsync(
        long companyId,
        long userId,
        CashMovementType type,
        decimal amount,
        string description,
        string? machineName,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastMovementType = type;
        LastMovementAmount = amount;
        LastMachineName = machineName;
        return Task.FromResult(MovementOutcome switch
        {
            CashMovementOutcome.Success => new CashMovementResult(
                CashMovementOutcome.Success,
                "300",
                "200",
                (int)type,
                amount),
            CashMovementOutcome.MachineMismatch => new CashMovementResult(
                CashMovementOutcome.MachineMismatch,
                OpenMachineName: OpenMachineName),
            _ => new CashMovementResult(CashMovementOutcome.NotFound)
        });
    }
}
