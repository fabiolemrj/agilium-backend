using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Currencies;
using Agilium.Manager.Application.Currencies;
using Agilium.Manager.Infrastructure.Currencies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class CurrencyDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestCurrencyRepository _repository;

    public CurrencyDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestCurrencyRepository)_factory.Services
            .GetRequiredService<ICurrencyRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryCurrencyEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/currencies");
        using var detail = await client.GetAsync("/api/v1/currencies/5001");
        using var create = await client.PostAsJsonAsync("/api/v1/currencies", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/currencies/5001", new { });
        using var delete = await client.DeleteAsync("/api/v1/currencies/5003");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/currencies",
            new { name = "VALE" });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new { name = "DINHEIRO 2" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/currencies/5003");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(CurrencyEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/currencies",
            new { name = "VALE" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("5100", createdBody.GetProperty("id").GetString());

        using var updater = CreateAuthorizedClient(CurrencyEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new { name = "DINHEIRO 2" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(CurrencyEndpoint.DeleteTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/currencies/5003");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(CurrencyEndpoint.UpdateTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new { name = "DINHEIRO 3" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListsOnlyCompanyCurrenciesOrderedByNameWithColorsAndShortcuts()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/currencies");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray().ToArray();

        Assert.Equal(
            ["DEBITO", "DINHEIRO", "PIX"],
            items.Select(item => item.GetProperty("name").GetString() ?? string.Empty).ToArray());
        Assert.Equal(3, body.GetProperty("totalCount").GetInt64());

        var first = items[0];
        Assert.Equal("5002", first.GetProperty("currencyId").GetString());
        Assert.Equal("000002", first.GetProperty("code").GetString());
        Assert.Equal(0, first.GetProperty("status").GetInt32());
        Assert.Equal(1, first.GetProperty("documentType").GetInt32());
        Assert.Equal(4, first.GetProperty("type").GetInt32());
        Assert.Equal(2.5, first.GetProperty("rate").GetDouble());
        Assert.Equal(0, first.GetProperty("changeStatus").GetInt32());
        Assert.Equal("F4", first.GetProperty("shortcutKey").GetString());
        Assert.Equal("#000080", first.GetProperty("buttonColor").GetString());
        Assert.Equal("#ffffff", first.GetProperty("fontColor").GetString());

        var pix = items[2];
        Assert.Equal(JsonValueKind.Null, pix.GetProperty("shortcutKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, pix.GetProperty("rate").ValueKind);
        Assert.Equal("#ffff00", pix.GetProperty("buttonColor").GetString());
        Assert.Equal("#ff0000", pix.GetProperty("fontColor").GetString());
    }

    [Fact]
    public async Task FiltersBySearchStatusAndRejectsInvalidQueryParameters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var byCode = await client.GetAsync("/api/v1/currencies?search=000003");
        var codeBody = await byCode.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, codeBody.GetProperty("totalCount").GetInt64());
        Assert.Equal("PIX", codeBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var byName = await client.GetAsync("/api/v1/currencies?search=dinhe");
        var nameBody = await byName.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DINHEIRO", nameBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var active = await client.GetAsync("/api/v1/currencies?status=1");
        var activeBody = await active.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["DINHEIRO", "PIX"],
            activeBody.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
                .ToArray());

        using var secondPage = await client.GetAsync("/api/v1/currencies?page=2&pageSize=2");
        var pageBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, pageBody.GetProperty("totalCount").GetInt64());
        Assert.Equal("PIX", pageBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var invalidStatus = await client.GetAsync("/api/v1/currencies?status=2");
        using var invalidPage = await client.GetAsync("/api/v1/currencies?page=0");
        using var invalidPageSize = await client.GetAsync("/api/v1/currencies?pageSize=500");
        using var longSearch = await client.GetAsync(
            $"/api/v1/currencies?search={new string('a', 101)}");
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longSearch.StatusCode);
    }

    [Fact]
    public async Task ReturnsDetailAndNotFoundForOtherCompaniesOrUnknownIds()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/currencies/5001");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var body = await found.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DINHEIRO", body.GetProperty("name").GetString());
        Assert.Equal(1, body.GetProperty("type").GetInt32());
        Assert.Equal("F3", body.GetProperty("shortcutKey").GetString());
        Assert.Equal("#008000", body.GetProperty("buttonColor").GetString());
        Assert.Equal("#ffffff", body.GetProperty("fontColor").GetString());

        using var otherCompany = await client.GetAsync("/api/v1/currencies/5004");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Contains(
            "CURRENCY_NOT_FOUND",
            await otherCompany.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.GetAsync("/api/v1/currencies/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task ValidatesFieldsOnCreate()
    {
        using var client = CreateAuthorizedClient(CurrencyEndpoint.CreateTag);

        async Task AssertFieldError(object payload, string field)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/currencies", payload);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(
                field,
                await response.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }

        await AssertFieldError(new { name = "   " }, "name");
        await AssertFieldError(new { name = "VALE", code = "AB" }, "code");
        await AssertFieldError(new { name = "VALE", documentType = 4 }, "documentType");
        await AssertFieldError(new { name = "VALE", type = 7 }, "type");
        await AssertFieldError(new { name = "VALE", changeStatus = 2 }, "changeStatus");
        await AssertFieldError(new { name = "VALE", rate = 150 }, "rate");
        await AssertFieldError(new { name = "VALE", shortcutKey = "F5" }, "shortcutKey");
        await AssertFieldError(new { name = "VALE", buttonColor = "green" }, "buttonColor");
        await AssertFieldError(new { name = "VALE", fontColor = "#12345" }, "fontColor");
    }

    [Fact]
    public async Task CreatesCurrencyWithGeneratedCodeAndDefaults()
    {
        using var client = CreateAuthorizedClient(CurrencyEndpoint.CreateTag);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/currencies",
            new { name = "  VALE  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var stored = await _repository.GetByIdAsync(1, 5100, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal("000004", stored!.Code);
        Assert.Equal("VALE", stored.Name);
        Assert.Equal(1, stored.Status);
        Assert.Equal(1, stored.DocumentType);
        Assert.Equal(1, stored.Type);
        Assert.Null(stored.Rate);
        Assert.Equal(1, stored.ChangeStatus);
        Assert.Null(stored.ShortcutKey);
        Assert.Equal("#f0f0f0", stored.ButtonColor);
        Assert.Equal("#000000", stored.FontColor);
    }

    [Fact]
    public async Task CreatesCurrencyWithExplicitCodeAndRejectsDuplicatedCodeOrShortcut()
    {
        using var client = CreateAuthorizedClient(CurrencyEndpoint.CreateTag);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/currencies",
            new
            {
                name = "TROCO",
                code = "000009",
                status = 0,
                documentType = 2,
                type = 99,
                rate = 1.25,
                changeStatus = 0,
                shortcutKey = "ctrl+2",
                buttonColor = "#FF6600",
                fontColor = "#00FF00"
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var stored = await _repository.GetByIdAsync(1, 5100, CancellationToken.None);
        Assert.Equal("000009", stored!.Code);
        Assert.Equal(0, stored.Status);
        Assert.Equal(2, stored.DocumentType);
        Assert.Equal(99, stored.Type);
        Assert.Equal(1.25, stored.Rate);
        Assert.Equal(0, stored.ChangeStatus);
        Assert.Equal("Ctrl+2", stored.ShortcutKey);
        Assert.Equal("#ff6600", stored.ButtonColor);
        Assert.Equal("#00ff00", stored.FontColor);

        using var duplicatedCode = await client.PostAsJsonAsync(
            "/api/v1/currencies",
            new { name = "OUTRA", code = "000001" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedCode.StatusCode);
        Assert.Contains(
            "CURRENCY_CODE_IN_USE",
            await duplicatedCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var duplicatedShortcut = await client.PostAsJsonAsync(
            "/api/v1/currencies",
            new { name = "OUTRA", shortcutKey = "F3" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedShortcut.StatusCode);
        Assert.Contains(
            "CURRENCY_SHORTCUT_IN_USE",
            await duplicatedShortcut.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.Contains(
            "DINHEIRO",
            await duplicatedShortcut.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdatesCurrencyKeepingTheCodeAndRejectingConflicts()
    {
        using var client = CreateAuthorizedClient(CurrencyEndpoint.UpdateTag);

        using var updated = await client.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new
            {
                name = "DINHEIRO 2",
                type = 1,
                shortcutKey = "F9",
                buttonColor = "#112233",
                fontColor = "#445566"
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var stored = await _repository.GetByIdAsync(1, 5001, CancellationToken.None);
        Assert.Equal("DINHEIRO 2", stored!.Name);
        Assert.Equal("000001", stored.Code);
        Assert.Equal("F9", stored.ShortcutKey);
        Assert.Equal("#112233", stored.ButtonColor);
        Assert.Equal("#445566", stored.FontColor);

        using var duplicatedCode = await client.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new { name = "DINHEIRO 2", code = "000002" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedCode.StatusCode);
        Assert.Contains(
            "CURRENCY_CODE_IN_USE",
            await duplicatedCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var duplicatedShortcut = await client.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new { name = "DINHEIRO 2", shortcutKey = "F4" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedShortcut.StatusCode);
        Assert.Contains(
            "DEBITO",
            await duplicatedShortcut.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var ownShortcut = await client.PutAsJsonAsync(
            "/api/v1/currencies/5001",
            new { name = "DINHEIRO 2", shortcutKey = "F9", code = "000001" });
        Assert.Equal(HttpStatusCode.OK, ownShortcut.StatusCode);

        using var missing = await client.PutAsJsonAsync(
            "/api/v1/currencies/9999",
            new { name = "SEM REGISTRO" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task BlocksDeletionWhenCurrencyIsInUseAndDeletesWhenFree()
    {
        using var client = CreateAuthorizedClient(CurrencyEndpoint.DeleteTag);

        using var inUse = await client.DeleteAsync("/api/v1/currencies/5001");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "CURRENCY_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var deleted = await client.DeleteAsync("/api/v1/currencies/5003");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await _repository.GetByIdAsync(1, 5003, CancellationToken.None));

        using var missing = await client.DeleteAsync("/api/v1/currencies/5003");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task RejectsTokensWithoutActorClaims()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var response = await client.GetAsync("/api/v1/currencies");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void CurrencySqlStaysParameterizedAndColorsConvertBothWays()
    {
        string[] readStatements =
        [
            MySqlCurrencyRepository.SelectPageSql,
            MySqlCurrencyRepository.CountPageSql,
            MySqlCurrencyRepository.SelectByIdSql,
            MySqlCurrencyRepository.SelectExistingCodeSql,
            MySqlCurrencyRepository.CodeInUseSql,
            MySqlCurrencyRepository.ShortcutInUseSql,
            MySqlCurrencyRepository.NextCodeSql,
            MySqlCurrencyRepository.InUseSql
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
            MySqlCurrencyRepository.InsertSql,
            MySqlCurrencyRepository.UpdateSql,
            MySqlCurrencyRepository.DeleteSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(
            "WHERE M.IDEMPRESA = @companyId",
            MySqlCurrencyRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY M.DSMOEDA",
            MySqlCurrencyRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlCurrencyRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "AND IDMOEDA <> @excludeId",
            MySqlCurrencyRepository.CodeInUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "AND TECLA_ATALHO = @shortcut AND IDMOEDA <> @excludeId",
            MySqlCurrencyRepository.ShortcutInUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM caixa_moeda WHERE IDMOEDA = @currencyId",
            MySqlCurrencyRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM venda_moeda WHERE IDMOEDA = @currencyId",
            MySqlCurrencyRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM pedido_pagamento WHERE IDMOEDA = @currencyId",
            MySqlCurrencyRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO moeda",
            MySqlCurrencyRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "UPDATE moeda SET",
            MySqlCurrencyRepository.UpdateSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "DELETE FROM moeda",
            MySqlCurrencyRepository.DeleteSql,
            StringComparison.Ordinal);

        Assert.Equal("$00008000", MySqlCurrencyRepository.HexToLegacyColor("#008000"));
        Assert.Equal("$000066FF", MySqlCurrencyRepository.HexToLegacyColor("#FF6600"));
        Assert.Equal("$00FFCC00", MySqlCurrencyRepository.HexToLegacyColor("#00CCFF"));
        Assert.Equal("#008000", MySqlCurrencyRepository.LegacyColorToHex("clGreen"));
        Assert.Equal("#f0f0f0", MySqlCurrencyRepository.LegacyColorToHex("clBtnFace"));
        Assert.Equal("#ff6600", MySqlCurrencyRepository.LegacyColorToHex("$000066FF"));
        Assert.Equal("#00ccff", MySqlCurrencyRepository.LegacyColorToHex("$00FFCC00"));
        Assert.Null(MySqlCurrencyRepository.LegacyColorToHex(null));
        Assert.Null(MySqlCurrencyRepository.LegacyColorToHex("  "));
        Assert.Null(MySqlCurrencyRepository.LegacyColorToHex("xyz"));
        Assert.Null(MySqlCurrencyRepository.LegacyColorToHex("$12"));
        Assert.Null(MySqlCurrencyRepository.LegacyColorToHex("$00ZZZZZZ"));
        Assert.Equal(
            "#ff6600",
            MySqlCurrencyRepository.LegacyColorToHex(
                MySqlCurrencyRepository.HexToLegacyColor("#FF6600")));

        Assert.Equal("%a\\%\\_\\\\b%", MySqlCurrencyRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlCurrencyRepository.BuildSearchPattern("  "));
        Assert.Equal("000009", MySqlCurrencyRepository.FormatCode(9));
        Assert.Equal("#f0f0f0", MySqlCurrencyRepository.DefaultButtonColor);
        Assert.Equal("#000000", MySqlCurrencyRepository.DefaultFontColor);
        Assert.Equal(MySqlCurrencyRepository.DefaultButtonColor, CurrencyEndpoint.DefaultButtonColor);
        Assert.Equal(MySqlCurrencyRepository.DefaultFontColor, CurrencyEndpoint.DefaultFontColor);
        Assert.Equal(16, CurrencyEndpoint.SupportedTypes.Length);
        Assert.Contains(99, CurrencyEndpoint.SupportedTypes);
        Assert.DoesNotContain(6, CurrencyEndpoint.SupportedTypes);
        Assert.Equal(18, CurrencyEndpoint.SupportedShortcuts.Length);
        Assert.Equal(50, CurrencyEndpoint.MaximumNameLength);
        Assert.Equal(6, CurrencyEndpoint.MaximumCodeLength);
        Assert.Equal("TAG:2128", CurrencyEndpoint.CreateTag);
        Assert.Equal("TAG:2129", CurrencyEndpoint.DeleteTag);
        Assert.Equal("TAG:2131", CurrencyEndpoint.UpdateTag);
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
