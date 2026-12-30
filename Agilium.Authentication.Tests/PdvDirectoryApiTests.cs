using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Pdvs;
using Agilium.Manager.Application.Pdvs;
using Agilium.Manager.Infrastructure.Pdvs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class PdvDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestPdvRepository _repository;

    public PdvDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestPdvRepository)_factory.Services.GetRequiredService<IPdvRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryPdvEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/pdvs");
        using var lookups = await client.GetAsync("/api/v1/pdvs/lookups");
        using var detail = await client.GetAsync("/api/v1/pdvs/6001");
        using var create = await client.PostAsJsonAsync("/api/v1/pdvs", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/pdvs/6001", new { });
        using var delete = await client.DeleteAsync("/api/v1/pdvs/6002");
        using var detach = await client.PostAsync("/api/v1/pdvs/6001/detach-machine", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detach.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900", stockId = "501" });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV900", stockId = "501" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/pdvs/6002");
        using var forbiddenDetach = await viewer.PostAsync("/api/v1/pdvs/6001/detach-machine", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDetach.StatusCode);

        using var creator = CreateAuthorizedClient(PdvEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900", stockId = "501" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("6100", createdBody.GetProperty("id").GetString());

        using var updater = CreateAuthorizedClient(PdvEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV001 B", stockId = "501", printerPort = "USB001", usesDrawer = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(PdvEndpoint.DeleteTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/pdvs/6002");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var detacher = CreateAuthorizedClient(PdvEndpoint.DetachMachineTag);
        using var detached = await detacher.PostAsync("/api/v1/pdvs/6001/detach-machine", null);
        Assert.Equal(HttpStatusCode.OK, detached.StatusCode);

        using var wrongTag = CreateAuthorizedClient(PdvEndpoint.DetachMachineTag + "0");
        using var wrongTagDetach = await wrongTag.PostAsync("/api/v1/pdvs/6003/detach-machine", null);
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagDetach.StatusCode);
    }

    [Fact]
    public async Task ListsOnlyCompanyPdvsOrderedByNameWithStockAndMachine()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/pdvs");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray().ToArray();

        Assert.Equal(
            ["PDV001", "PDV002", "PDV003"],
            items.Select(item => item.GetProperty("name").GetString() ?? string.Empty).ToArray());
        Assert.Equal(3, body.GetProperty("totalCount").GetInt64());

        var first = items[0];
        Assert.Equal("6001", first.GetProperty("pdvId").GetString());
        Assert.Equal("000001", first.GetProperty("code").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal("MAQ-A", first.GetProperty("machineName").GetString());
        Assert.Equal("501", first.GetProperty("stockId").GetString());
        Assert.Equal("Principal", first.GetProperty("stockName").GetString());
        Assert.Null(items[1].GetProperty("machineName").GetString());
    }

    [Fact]
    public async Task FiltersBySearchStatusAndRejectsInvalidQueryParameters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var byStock = await client.GetAsync("/api/v1/pdvs?search=loja");
        var stockBody = await byStock.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, stockBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "PDV003",
            stockBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var inactive = await client.GetAsync("/api/v1/pdvs?status=0");
        var inactiveBody = await inactive.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["PDV003"],
            inactiveBody.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
                .ToArray());

        using var secondPage = await client.GetAsync("/api/v1/pdvs?page=2&pageSize=2");
        var pageBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, pageBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "PDV003",
            pageBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var invalidStatus = await client.GetAsync("/api/v1/pdvs?status=2");
        using var invalidPage = await client.GetAsync("/api/v1/pdvs?page=0");
        using var invalidPageSize = await client.GetAsync("/api/v1/pdvs?pageSize=500");
        using var longSearch = await client.GetAsync(
            $"/api/v1/pdvs?search={new string('a', 101)}");
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longSearch.StatusCode);
    }

    [Fact]
    public async Task ReturnsDetailWithPasswordIndicatorAndNeverThePassword()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/pdvs/6001");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("segredo", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("certificatePassword", raw, StringComparison.Ordinal);

        var body = JsonSerializer.Deserialize<JsonElement>(raw);
        Assert.Equal("000001", body.GetProperty("code").GetString());
        Assert.Equal("MAQ-A", body.GetProperty("machineName").GetString());
        Assert.Equal(@"C:\cert\pdv001.pfx", body.GetProperty("certificatePath").GetString());
        Assert.True(body.GetProperty("hasCertificatePassword").GetBoolean());
        Assert.Equal("EPSON TM-T20", body.GetProperty("printerName").GetString());
        Assert.Equal("USB001", body.GetProperty("printerPort").GetString());
        Assert.Equal(1, body.GetProperty("usesDrawer").GetInt32());
        Assert.Equal(-1, body.GetProperty("scaleModel").GetInt32());

        using var withoutPassword = await client.GetAsync("/api/v1/pdvs/6002");
        var withoutBody = await withoutPassword.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(withoutBody.GetProperty("hasCertificatePassword").GetBoolean());

        using var otherCompany = await client.GetAsync("/api/v1/pdvs/6004");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Contains(
            "PDV_NOT_FOUND",
            await otherCompany.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.GetAsync("/api/v1/pdvs/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task LookupsReturnOnlyTheCompanyStocksOrderedByName()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/pdvs/lookups");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var stocks = body.GetProperty("stocks").EnumerateArray().ToArray();

        Assert.Equal(2, stocks.Length);
        Assert.Equal("Loja 2", stocks[0].GetProperty("name").GetString());
        Assert.Equal("502", stocks[0].GetProperty("id").GetString());
        Assert.Equal("Principal", stocks[1].GetProperty("name").GetString());
    }

    [Fact]
    public async Task ValidatesRequiredFieldsAndDrawerRuleOnCreate()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.CreateTag);

        using var noName = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "  ", stockId = "501" });
        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Contains("name", await noName.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var invalidCode = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900", stockId = "501", code = "AB" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidCode.StatusCode);
        Assert.Contains("code", await invalidCode.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var noStock = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900" });
        Assert.Equal(HttpStatusCode.BadRequest, noStock.StatusCode);
        Assert.Contains("stockId", await noStock.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var drawerWithoutPort = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900", stockId = "501", usesDrawer = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, drawerWithoutPort.StatusCode);
        Assert.Contains(
            "printerPort",
            await drawerWithoutPort.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidScale = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900", stockId = "501", scaleModel = 100 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidScale.StatusCode);

        using var otherCompanyStock = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV900", stockId = "503" });
        Assert.Equal(HttpStatusCode.BadRequest, otherCompanyStock.StatusCode);
        Assert.Contains(
            "stockId",
            await otherCompanyStock.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreatesPdvWithGeneratedCodeAndDefaults()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.CreateTag);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "  PDV900  ", stockId = "501" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetString()!;
        Assert.Equal("6100", id);

        var stored = await _repository.GetByIdAsync(1, 6100, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal("000004", stored!.Code);
        Assert.Equal("PDV900", stored.Name);
        Assert.Equal(1, stored.Status);
        Assert.Null(stored.MachineName);
        Assert.Equal("501", stored.StockId);
        Assert.Null(stored.CertificatePath);
        Assert.False(stored.HasCertificatePassword);
        Assert.Null(stored.PrinterName);
        Assert.Null(stored.PrinterPort);
        Assert.Equal(0, stored.UsesDrawer);
        Assert.Equal(-1, stored.ScaleModel);
        Assert.Equal(-1, stored.ScaleHandshake);
        Assert.Equal(-1, stored.ScaleParity);
        Assert.Equal(-1, stored.ScaleStopBits);
        Assert.Equal(0, stored.ScaleDataBits);
        Assert.Equal(0, stored.ScaleBaudRate);
        Assert.Null(stored.ScalePort);
    }

    [Fact]
    public async Task CreatesPdvWithExplicitCodeAndRejectsDuplicatedCode()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.CreateTag);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new
            {
                name = "PDV900",
                stockId = "502",
                code = "000009",
                certificatePath = @"C:\cert\pdv900.pfx",
                certificatePassword = "senha900",
                scaleModel = 2,
                scalePort = "COM2"
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var stored = await _repository.GetByIdAsync(1, 6100, CancellationToken.None);
        Assert.Equal("000009", stored!.Code);
        Assert.True(stored.HasCertificatePassword);
        Assert.Equal(2, stored.ScaleModel);
        Assert.Equal("COM2", stored.ScalePort);

        using var duplicated = await client.PostAsJsonAsync(
            "/api/v1/pdvs",
            new { name = "PDV901", stockId = "501", code = "000001" });
        Assert.Equal(HttpStatusCode.Conflict, duplicated.StatusCode);
        Assert.Contains(
            "PDV_CODE_IN_USE",
            await duplicated.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateKeepsReplacesAndClearsTheCertificatePassword()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.UpdateTag);
        Assert.Equal("segredo", _repository.PasswordOf(6001));

        using var keeping = await client.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new
            {
                name = "PDV001 B",
                stockId = "502",
                status = 0,
                printerName = "Bematech",
                printerPort = "COM4",
                usesDrawer = 0
            });
        Assert.Equal(HttpStatusCode.OK, keeping.StatusCode);
        Assert.Equal("segredo", _repository.PasswordOf(6001));
        var kept = await _repository.GetByIdAsync(1, 6001, CancellationToken.None);
        Assert.Equal("PDV001 B", kept!.Name);
        Assert.Equal(0, kept.Status);
        Assert.Equal("502", kept.StockId);
        Assert.Equal("000001", kept.Code);
        Assert.Equal("Bematech", kept.PrinterName);
        Assert.Equal("COM4", kept.PrinterPort);
        Assert.Equal(0, kept.UsesDrawer);
        Assert.Equal("MAQ-A", kept.MachineName);

        using var replacing = await client.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV001 B", stockId = "502", certificatePassword = "nova-senha" });
        Assert.Equal(HttpStatusCode.OK, replacing.StatusCode);
        Assert.Equal("nova-senha", _repository.PasswordOf(6001));

        using var clearing = await client.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV001 B", stockId = "502", certificatePassword = "" });
        Assert.Equal(HttpStatusCode.OK, clearing.StatusCode);
        Assert.Null(_repository.PasswordOf(6001));
        var cleared = await _repository.GetByIdAsync(1, 6001, CancellationToken.None);
        Assert.False(cleared!.HasCertificatePassword);
    }

    [Fact]
    public async Task UpdateRejectsUnknownPdvOtherCompanyStockAndDuplicatedCode()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.UpdateTag);

        using var missing = await client.PutAsJsonAsync(
            "/api/v1/pdvs/9999",
            new { name = "PDV999", stockId = "501" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "PDV_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var otherCompanyStock = await client.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV001", stockId = "503" });
        Assert.Equal(HttpStatusCode.BadRequest, otherCompanyStock.StatusCode);

        using var duplicatedCode = await client.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV001", stockId = "501", code = "000002" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedCode.StatusCode);
        Assert.Contains(
            "PDV_CODE_IN_USE",
            await duplicatedCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var ownCode = await client.PutAsJsonAsync(
            "/api/v1/pdvs/6001",
            new { name = "PDV001", stockId = "501", code = "000001" });
        Assert.Equal(HttpStatusCode.OK, ownCode.StatusCode);
    }

    [Fact]
    public async Task BlocksDeletionWhenPdvHasCashiersAndDeletesWhenFree()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.DeleteTag);

        using var inUse = await client.DeleteAsync("/api/v1/pdvs/6001");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "PDV_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var deleted = await client.DeleteAsync("/api/v1/pdvs/6002");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await _repository.GetByIdAsync(1, 6002, CancellationToken.None));

        using var missing = await client.DeleteAsync("/api/v1/pdvs/6002");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task DetachesTheMachineOnlyWhenOneIsAssociated()
    {
        using var client = CreateAuthorizedClient(PdvEndpoint.DetachMachineTag);

        using var detached = await client.PostAsync("/api/v1/pdvs/6001/detach-machine", null);
        Assert.Equal(HttpStatusCode.OK, detached.StatusCode);
        var body = await detached.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("6001", body.GetProperty("id").GetString());
        var stored = await _repository.GetByIdAsync(1, 6001, CancellationToken.None);
        Assert.Null(stored!.MachineName);

        using var alreadyDetached = await client.PostAsync("/api/v1/pdvs/6002/detach-machine", null);
        Assert.Equal(HttpStatusCode.Conflict, alreadyDetached.StatusCode);
        Assert.Contains(
            "PDV_MACHINE_NOT_ASSOCIATED",
            await alreadyDetached.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PostAsync("/api/v1/pdvs/9999/detach-machine", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task RejectsTokensWithoutActorClaims()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var response = await client.GetAsync("/api/v1/pdvs");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void PdvSqlStaysParameterizedAndScopedToTheCompany()
    {
        string[] readStatements =
        [
            MySqlPdvRepository.SelectPageSql,
            MySqlPdvRepository.CountPageSql,
            MySqlPdvRepository.SelectByIdSql,
            MySqlPdvRepository.SelectExistingCodeSql,
            MySqlPdvRepository.SelectMachineSql,
            MySqlPdvRepository.SelectStocksSql,
            MySqlPdvRepository.StockExistsSql,
            MySqlPdvRepository.CodeInUseSql,
            MySqlPdvRepository.NextCodeSql,
            MySqlPdvRepository.InUseSql
        ];
        foreach (var statement in readStatements)
        {
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlPdvRepository.InsertSql,
            MySqlPdvRepository.UpdateSql,
            MySqlPdvRepository.DeleteSql,
            MySqlPdvRepository.DetachMachineSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(
            "WHERE P.IDEMPRESA = @companyId",
            MySqlPdvRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LEFT JOIN estoque AS E ON E.IDESTOQUE = P.IDESTOQUE",
            MySqlPdvRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY P.DSPDV",
            MySqlPdvRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlPdvRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "CASE WHEN P.DSSENHA_CERT IS NULL OR P.DSSENHA_CERT = '' THEN 0 ELSE 1 END",
            MySqlPdvRepository.SelectByIdSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "WHERE IDESTOQUE = @stockId AND IDEMPRESA = @companyId",
            MySqlPdvRepository.StockExistsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "AND IDPDV <> @excludeId",
            MySqlPdvRepository.CodeInUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM caixa WHERE IDPDV = @pdvId",
            MySqlPdvRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM pedido WHERE IDPDV = @pdvId",
            MySqlPdvRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO pdv",
            MySqlPdvRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "NMMAQUINA",
            MySqlPdvRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "CASE WHEN @updatePassword = 0 THEN DSSENHA_CERT ELSE @certificatePassword END",
            MySqlPdvRepository.UpdateSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "SET NMMAQUINA = NULL",
            MySqlPdvRepository.DetachMachineSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY DSESTOQUE",
            MySqlPdvRepository.SelectStocksSql,
            StringComparison.Ordinal);
        Assert.Equal("%a\\%\\_\\\\b%", MySqlPdvRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlPdvRepository.BuildSearchPattern("  "));
        Assert.Equal("000005", MySqlPdvRepository.FormatCode(5));
        Assert.Equal(1, MySqlPdvRepository.ActiveStatus);
        Assert.Equal(50, PdvEndpoint.MaximumNameLength);
        Assert.Equal(6, PdvEndpoint.MaximumCodeLength);
        Assert.Equal("TAG:2121", PdvEndpoint.CreateTag);
        Assert.Equal("TAG:2122", PdvEndpoint.DeleteTag);
        Assert.Equal("TAG:2124", PdvEndpoint.UpdateTag);
        Assert.Equal("TAG:2126", PdvEndpoint.DetachMachineTag);
    }

    private HttpClient CreateAuthorizedClient(string permission)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission));
        return client;
    }

    private static string CreateToken(string permission, bool includeActorClaims = true)
    {
        var claims = new List<Claim>
        {
            new("permission", permission)
        };
        if (includeActorClaims)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
            claims.Add(new Claim(JwtRegisteredClaimNames.UniqueName, "tester"));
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
