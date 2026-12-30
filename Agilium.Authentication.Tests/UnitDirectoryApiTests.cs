using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Units;
using Agilium.Manager.Application.Units;
using Agilium.Manager.Infrastructure.Units;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class UnitDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestUnitRepository _repository;

    public UnitDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestUnitRepository)_factory.Services
            .GetRequiredService<IUnitRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryUnitEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/units");
        using var detail = await client.GetAsync("/api/v1/units/301");
        using var create = await client.PostAsJsonAsync("/api/v1/units", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/units/301", new { });
        using var delete = await client.DeleteAsync("/api/v1/units/301");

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
            "/api/v1/units",
            ValidPayload("PC", "Peça"));
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/units/301",
            ValidPayload("CX", "Caixa"));
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/units/301");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(UnitEndpoint.CreateUnitTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/units",
            ValidPayload("PC", "Peça"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var updater = CreateAuthorizedClient(UnitEndpoint.UpdateUnitTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/units/301",
            ValidPayload("CX", "Caixa"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(UnitEndpoint.DeleteUnitTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/units/301");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(UnitEndpoint.UpdateUnitTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/units/302",
            ValidPayload("KG", "Quilograma"));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithSearchStatusAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/units");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("301", items[0].GetProperty("unitId").GetString());
        Assert.Equal("CX", items[0].GetProperty("sigla").GetString());
        Assert.Equal("Caixa", items[0].GetProperty("description").GetString());
        Assert.Equal(1, items[0].GetProperty("status").GetInt32());
        Assert.Equal("UN", items[2].GetProperty("sigla").GetString());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);

        using var search = await client.GetAsync("/api/v1/units?search=quilo");
        using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("KG", searchJson.RootElement.GetProperty("items")[0]
            .GetProperty("sigla").GetString());

        using var inactive = await client.GetAsync("/api/v1/units?status=0");
        using var inactiveJson = JsonDocument.Parse(await inactive.Content.ReadAsStringAsync());
        Assert.Equal(1, inactiveJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("KG", inactiveJson.RootElement.GetProperty("items")[0]
            .GetProperty("sigla").GetString());

        using var secondPage = await client.GetAsync("/api/v1/units?page=2&pageSize=2");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(3, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, secondPageJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("UN", secondPageJson.RootElement.GetProperty("items")[0]
            .GetProperty("sigla").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=2",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/units" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailReturnsUnitAndMapsNotFoundAndInvalidId()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/units/301");
        var body = await found.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("301", json.RootElement.GetProperty("unitId").GetString());
        Assert.Equal("CX", json.RootElement.GetProperty("sigla").GetString());
        Assert.Equal("Caixa", json.RootElement.GetProperty("description").GetString());
        Assert.Equal(1, json.RootElement.GetProperty("status").GetInt32());

        using var missing = await client.GetAsync("/api/v1/units/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "UNIT_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/units/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadNormalizesSiglaAndAppliesDefaults()
    {
        using var creator = CreateAuthorizedClient(UnitEndpoint.CreateUnitTag);

        foreach (var payload in new object[]
                 {
                     new { sigla = (string?)null, description = "Descrição" },
                     new { sigla = "   ", description = "Descrição" },
                     new { sigla = "123456", description = "Descrição" },
                     new { sigla = "PC", description = (string?)null },
                     new { sigla = "PC", description = "   " },
                     new { sigla = "PC", description = new string('d', 31) },
                     new { sigla = "PC", description = "Descrição", status = 2 }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/units", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/units",
            new { sigla = "  pc  ", description = "  Peça  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("305", createdJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/units/305");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("PC", root.GetProperty("sigla").GetString());
        Assert.Equal("Peça", root.GetProperty("description").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());

        using var duplicate = await creator.PostAsJsonAsync(
            "/api/v1/units",
            new { sigla = "cx", description = "Outra caixa" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains(
            "UNIT_SIGLA_IN_USE",
            await duplicate.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var inactive = await creator.PostAsJsonAsync(
            "/api/v1/units",
            new { sigla = "SC", description = "Saco", status = 0 });
        Assert.Equal(HttpStatusCode.Created, inactive.StatusCode);
        using var inactiveDetail = await viewer.GetAsync("/api/v1/units/306");
        using var inactiveJson = JsonDocument.Parse(await inactiveDetail.Content.ReadAsStringAsync());
        Assert.Equal(0, inactiveJson.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task UpdatePersistsChangesAndKeepsStatusWhenOmitted()
    {
        using var updater = CreateAuthorizedClient(UnitEndpoint.UpdateUnitTag);
        using var viewer = CreateAuthorizedClient("TAG:1011");

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/units/302",
            new { sigla = "kg", description = "Quilograma atualizado" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("302", updatedJson.RootElement.GetProperty("id").GetString());

        using var detail = await viewer.GetAsync("/api/v1/307");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        using var afterUpdate = await viewer.GetAsync("/api/v1/units/302");
        using var afterJson = JsonDocument.Parse(await afterUpdate.Content.ReadAsStringAsync());
        Assert.Equal("KG", afterJson.RootElement.GetProperty("sigla").GetString());
        Assert.Equal(
            "Quilograma atualizado",
            afterJson.RootElement.GetProperty("description").GetString());
        Assert.Equal(0, afterJson.RootElement.GetProperty("status").GetInt32());

        using var activated = await updater.PutAsJsonAsync(
            "/api/v1/302",
            new { sigla = "KG", description = "Quilograma", status = 1 });
        Assert.Equal(HttpStatusCode.NotFound, activated.StatusCode);

        using var withStatus = await updater.PutAsJsonAsync(
            "/api/v1/units/302",
            new { sigla = "KG", description = "Quilograma", status = 1 });
        Assert.Equal(HttpStatusCode.OK, withStatus.StatusCode);
        using var withStatusDetail = await viewer.GetAsync("/api/v1/units/302");
        using var withStatusJson = JsonDocument.Parse(await withStatusDetail.Content.ReadAsStringAsync());
        Assert.Equal(1, withStatusJson.RootElement.GetProperty("status").GetInt32());

        using var renameToExisting = await updater.PutAsJsonAsync(
            "/api/v1/units/302",
            new { sigla = "UN", description = "Quilograma" });
        Assert.Equal(HttpStatusCode.Conflict, renameToExisting.StatusCode);
        Assert.Contains(
            "UNIT_SIGLA_IN_USE",
            await renameToExisting.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknown = await updater.PutAsJsonAsync(
            "/api/v1/units/999",
            ValidPayload("ZZ", "Zeta"));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/units/abc",
            ValidPayload("CX", "Caixa"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesUnitAndMapsInUseAndNotFound()
    {
        using var deleter = CreateAuthorizedClient(UnitEndpoint.DeleteUnitTag);

        using var first = await deleter.DeleteAsync("/api/v1/units/301");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/301");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        _repository.InUseUnitId = 303;
        using var inUse = await deleter.DeleteAsync("/api/v1/units/303");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "UNIT_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await deleter.DeleteAsync("/api/v1/units/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var list = await client.GetAsync("/api/v1/units");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(UnitEndpoint.CreateUnitTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync(
            "/api/v1/units",
            ValidPayload("PC", "Peça"));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public void UnitQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlUnitRepository.SelectPageSql,
            MySqlUnitRepository.CountSql,
            MySqlUnitRepository.SelectByIdSql,
            MySqlUnitRepository.SelectStatusForUpdateSql,
            MySqlUnitRepository.SelectSiglaForUpdateSql,
            MySqlUnitRepository.SiglaInUseSql,
            MySqlUnitRepository.UnitInUseSql,
            MySqlUnitRepository.SelectUuidShortSql
        ];

        foreach (var statement in readStatements)
        {
            var withoutLock = statement.Replace(
                "FOR UPDATE",
                string.Empty,
                StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", withoutLock, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlUnitRepository.InsertSql,
            MySqlUnitRepository.UpdateSql,
            MySqlUnitRepository.DeleteSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM unidade AS u", MySqlUnitRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("u.NMSIGLA LIKE @pattern OR u.DSSIGLA LIKE @pattern", MySqlUnitRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY u.NMSIGLA", MySqlUnitRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlUnitRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("IDUNIDADE = @unitId", MySqlUnitRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("UPPER(NMSIGLA) = @sigla", MySqlUnitRepository.SiglaInUseSql, StringComparison.Ordinal);
        Assert.Contains("FROM produto WHERE UNCOMPRA = @sigla OR UNVENDA = @sigla", MySqlUnitRepository.UnitInUseSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO unidade", MySqlUnitRepository.InsertSql, StringComparison.Ordinal);
        Assert.Contains("UPDATE unidade SET", MySqlUnitRepository.UpdateSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM unidade WHERE IDUNIDADE = @unitId", MySqlUnitRepository.DeleteSql, StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlUnitRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlUnitRepository.BuildSearchPattern("  "));
        Assert.Equal("UN", MySqlUnitRepository.NormalizeSigla(" un "));
        Assert.Equal(1, MySqlUnitRepository.DefaultActiveStatus);
        Assert.Equal(5, UnitEndpoint.MaximumSiglaLength);
        Assert.Equal(30, UnitEndpoint.MaximumDescriptionLength);
        Assert.Equal("TAG:2007", UnitEndpoint.CreateUnitTag);
        Assert.Equal("TAG:2010", UnitEndpoint.UpdateUnitTag);
        Assert.Equal("TAG:2008", UnitEndpoint.DeleteUnitTag);
    }

    private static object ValidPayload(string sigla, string description) =>
        new { sigla, description };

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
