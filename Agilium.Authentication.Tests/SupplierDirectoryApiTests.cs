using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Suppliers;
using Agilium.Manager.Application.Suppliers;
using Agilium.Manager.Infrastructure.Suppliers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class SupplierDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestSupplierRepository _repository;

    public SupplierDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestSupplierRepository)_factory.Services
            .GetRequiredService<ISupplierRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEverySupplierEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/suppliers");
        using var detail = await client.GetAsync("/api/v1/suppliers/401");
        using var create = await client.PostAsJsonAsync("/api/v1/suppliers", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/suppliers/401", new { });
        using var delete = await client.DeleteAsync("/api/v1/suppliers/401");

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
            "/api/v1/suppliers",
            ValidCreatePayload("Novo"));
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/suppliers/401",
            new { corporateName = "Alterado" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/suppliers/403");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(SupplierEndpoint.CreateSupplierTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/suppliers",
            ValidCreatePayload("Criado"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var updater = CreateAuthorizedClient(SupplierEndpoint.UpdateSupplierTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/suppliers/401",
            new { corporateName = "Alterado" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(SupplierEndpoint.DeleteSupplierTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/suppliers/403");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(SupplierEndpoint.CreateSupplierTag + "0");
        using var wrongTagCreate = await wrongTag.PostAsJsonAsync(
            "/api/v1/suppliers",
            ValidCreatePayload("Negado"));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagCreate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithFiltersAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/suppliers");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        var first = items[0];
        Assert.Equal("401", first.GetProperty("supplierId").GetString());
        Assert.Equal("000001", first.GetProperty("code").GetString());
        Assert.Equal("Alpha Distribuidora LTDA", first.GetProperty("corporateName").GetString());
        Assert.Equal("Alpha Dist", first.GetProperty("tradeName").GetString());
        Assert.Equal("J", first.GetProperty("type").GetString());
        Assert.Equal("11.222.333/0001-44", first.GetProperty("document").GetString());
        Assert.Equal("Contagem", first.GetProperty("city").GetString());
        Assert.Equal("MG", first.GetProperty("state").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal(1, first.GetProperty("taxType").GetInt32());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);

        using var searchByAddress = await client.GetAsync("/api/v1/suppliers?search=Rodovia%20A");
        using var searchByAddressJson = JsonDocument.Parse(await searchByAddress.Content.ReadAsStringAsync());
        Assert.Equal(1, searchByAddressJson.RootElement.GetProperty("totalCount").GetInt64());

        using var searchByTrade = await client.GetAsync("/api/v1/suppliers?search=Alpha%20Dist");
        using var searchByTradeJson = JsonDocument.Parse(await searchByTrade.Content.ReadAsStringAsync());
        Assert.Equal(1, searchByTradeJson.RootElement.GetProperty("totalCount").GetInt64());

        using var inactive = await client.GetAsync("/api/v1/suppliers?status=0");
        using var inactiveJson = JsonDocument.Parse(await inactive.Content.ReadAsStringAsync());
        Assert.Equal("402", inactiveJson.RootElement.GetProperty("items")[0]
            .GetProperty("supplierId").GetString());

        using var individual = await client.GetAsync("/api/v1/suppliers?type=f");
        using var individualJson = JsonDocument.Parse(await individual.Content.ReadAsStringAsync());
        Assert.Equal(1, individualJson.RootElement.GetProperty("totalCount").GetInt64());

        using var secondPage = await client.GetAsync("/api/v1/suppliers?page=2&pageSize=1");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal("402", secondPageJson.RootElement.GetProperty("items")[0]
            .GetProperty("supplierId").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=2",
                     "?type=X",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/suppliers" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailReturnsFullProjectionIncludingAddressAndContacts()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/suppliers/401");
        var body = await found.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("401", root.GetProperty("supplierId").GetString());
        Assert.Equal("000001", root.GetProperty("code").GetString());
        Assert.Equal("IS555", root.GetProperty("stateRegistration").GetString());
        Assert.Equal(1, root.GetProperty("taxType").GetInt32());
        var address = root.GetProperty("address");
        Assert.Equal("7501", address.GetProperty("addressId").GetString());
        Assert.Equal("Rodovia A", address.GetProperty("street").GetString());
        Assert.Equal("Distrito Industrial", address.GetProperty("district").GetString());
        Assert.Equal("Contagem", address.GetProperty("city").GetString());
        Assert.Equal("MG", address.GetProperty("state").GetString());
        var contacts = root.GetProperty("contacts");
        Assert.Equal(1, contacts.GetArrayLength());
        Assert.Equal(2, contacts[0].GetProperty("type").GetInt32());
        Assert.Equal("(31) 3333-4444", contacts[0].GetProperty("description1").GetString());

        using var noAddress = await client.GetAsync("/api/v1/suppliers/403");
        using var noAddressJson = JsonDocument.Parse(await noAddress.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, noAddressJson.RootElement.GetProperty("address").ValueKind);

        using var missing = await client.GetAsync("/api/v1/suppliers/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "SUPPLIER_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/suppliers/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndAppliesLegacyDefaults()
    {
        using var creator = CreateAuthorizedClient(SupplierEndpoint.CreateSupplierTag);
        foreach (var payload in new object[]
                 {
                     new { corporateName = (string?)null },
                     new { corporateName = new string('n', 71) },
                     new { corporateName = "X", tradeName = new string('t', 71) },
                     new { corporateName = "X", type = "X" },
                     new { corporateName = "X", document = new string('1', 21) },
                     new { corporateName = "X", taxType = 0 },
                     new { corporateName = "X", taxType = 4 },
                     new { corporateName = "X", status = 2 },
                     new { corporateName = "X" },
                     new { corporateName = "X", address = new { street = "" } },
                     new { corporateName = "X", address = new { street = "Rua", number = new string('1', 21) } },
                     new { corporateName = "X", address = new { street = "Rua", ibge = -1 } },
                     new
                     {
                         corporateName = "X",
                         address = new { street = "Rua" },
                         contacts = new[] { new { type = 0, description1 = "x" } }
                     },
                     new
                     {
                         corporateName = "X",
                         address = new { street = "Rua" },
                         contacts = new[] { new { type = 1, description1 = "" } }
                     },
                     new
                     {
                         corporateName = "X",
                         address = new { street = "Rua" },
                         contacts = new[] { new { type = 6, description1 = "invalido" } }
                     }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/suppliers", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/suppliers",
            new
            {
                corporateName = "  Nova Distribuidora  ",
                tradeName = "  Nova  ",
                document = "12.345.678/0001-99",
                stateRegistration = "IS777",
                address = new
                {
                    street = "  Av Central  ",
                    number = "500",
                    district = "Centro",
                    zipCode = "30000000",
                    city = "Belo Horizonte",
                    state = "MG",
                    country = "Brasil"
                },
                contacts = new object[]
                {
                    new { type = 6, description1 = "fornecedor@example.com" },
                    new { type = 2, description1 = "(31) 3222-3333", description2 = "comercial" }
                }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("501", createdJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/suppliers/501");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000004", root.GetProperty("code").GetString());
        Assert.Equal("Nova Distribuidora", root.GetProperty("corporateName").GetString());
        Assert.Equal("Nova", root.GetProperty("tradeName").GetString());
        Assert.Equal("J", root.GetProperty("type").GetString());
        Assert.Equal("12.345.678/0001-99", root.GetProperty("document").GetString());
        Assert.Equal("IS777", root.GetProperty("stateRegistration").GetString());
        Assert.Equal(1, root.GetProperty("taxType").GetInt32());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal("Av Central", root.GetProperty("address").GetProperty("street").GetString());
        Assert.Equal(2, root.GetProperty("contacts").GetArrayLength());
    }

    [Fact]
    public async Task UpdatePersistsChangesAndReplacesContacts()
    {
        using var updater = CreateAuthorizedClient(SupplierEndpoint.UpdateSupplierTag);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/suppliers/401",
            new
            {
                corporateName = "Alpha Distribuidora SA",
                tradeName = "Alpha SA",
                type = "F",
                document = "123.456.789-01",
                taxType = 2,
                status = 0,
                address = new { street = "Rodovia A Editada", city = "Contagem", state = "MG" },
                contacts = new[] { new { type = 2, description1 = "(31) 3555-6666" } }
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/suppliers/401");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("Alpha Distribuidora SA", root.GetProperty("corporateName").GetString());
        Assert.Equal("Alpha SA", root.GetProperty("tradeName").GetString());
        Assert.Equal("F", root.GetProperty("type").GetString());
        Assert.Equal("123.456.789-01", root.GetProperty("document").GetString());
        Assert.Equal(2, root.GetProperty("taxType").GetInt32());
        Assert.Equal(0, root.GetProperty("status").GetInt32());
        Assert.Equal("7501", root.GetProperty("address").GetProperty("addressId").GetString());
        Assert.Equal("Rodovia A Editada", root.GetProperty("address").GetProperty("street").GetString());
        var contacts = root.GetProperty("contacts");
        Assert.Equal(1, contacts.GetArrayLength());
        Assert.Equal("(31) 3555-6666", contacts[0].GetProperty("description1").GetString());

        using var keepAddressAndStatus = await updater.PutAsJsonAsync(
            "/api/v1/suppliers/401",
            new { corporateName = "Alpha Distribuidora SA" });
        Assert.Equal(HttpStatusCode.OK, keepAddressAndStatus.StatusCode);
        using var keptDetail = await viewer.GetAsync("/api/v1/suppliers/401");
        using var keptJson = JsonDocument.Parse(await keptDetail.Content.ReadAsStringAsync());
        Assert.Equal("Rodovia A Editada", keptJson.RootElement
            .GetProperty("address").GetProperty("street").GetString());
        Assert.Equal(0, keptJson.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(2, keptJson.RootElement.GetProperty("taxType").GetInt32());
        Assert.Equal("F", keptJson.RootElement.GetProperty("type").GetString());
        Assert.Equal(1, keptJson.RootElement.GetProperty("contacts").GetArrayLength());

        using var missing = await updater.PutAsJsonAsync(
            "/api/v1/suppliers/999",
            new { corporateName = "Fantasma" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/suppliers/abc",
            new { corporateName = "Alpha" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesSupplierAndMapsInUseAndNotFound()
    {
        using var deleter = CreateAuthorizedClient(SupplierEndpoint.DeleteSupplierTag);

        using var first = await deleter.DeleteAsync("/api/v1/suppliers/403");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/suppliers/403");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        _repository.InUseSupplierId = 401;
        using var inUse = await deleter.DeleteAsync("/api/v1/suppliers/401");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "SUPPLIER_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await deleter.DeleteAsync("/api/v1/suppliers/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var viewer = _factory.CreateClient();
        viewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));
        using var list = await viewer.GetAsync("/api/v1/suppliers");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(SupplierEndpoint.CreateSupplierTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync(
            "/api/v1/suppliers",
            ValidCreatePayload("Sem ator"));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public void SupplierQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlSupplierRepository.SelectPageSql,
            MySqlSupplierRepository.CountSql,
            MySqlSupplierRepository.SelectByIdSql,
            MySqlSupplierRepository.SelectAddressSql,
            MySqlSupplierRepository.SelectContactsSql,
            MySqlSupplierRepository.SelectNextCodeSql,
            MySqlSupplierRepository.SelectUuidShortSql,
            MySqlSupplierRepository.SelectSupplierForUpdateSql,
            MySqlSupplierRepository.SelectContactIdsSql,
            MySqlSupplierRepository.SupplierInUseSql
        ];

        foreach (var statement in readStatements)
        {
            var withoutLock = statement.Replace("FOR UPDATE", string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", withoutLock, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlSupplierRepository.InsertSupplierSql,
            MySqlSupplierRepository.UpdateSupplierSql,
            MySqlSupplierRepository.InsertAddressSql,
            MySqlSupplierRepository.UpdateAddressSql,
            MySqlSupplierRepository.InsertContactSql,
            MySqlSupplierRepository.InsertSupplierContactSql,
            MySqlSupplierRepository.DeleteSupplierContactsSql,
            MySqlSupplierRepository.DeleteContactSql,
            MySqlSupplierRepository.DeleteSupplierSql,
            MySqlSupplierRepository.DeleteAddressSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("ORDER BY f.CDFORN, f.IDFORN", MySqlSupplierRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlSupplierRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("MAX(CAST(CDFORN AS UNSIGNED))", MySqlSupplierRepository.SelectNextCodeSql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", MySqlSupplierRepository.SelectSupplierForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("forn_contato", MySqlSupplierRepository.SelectContactsSql, StringComparison.Ordinal);
        Assert.Contains("IDFORN = @supplierId", MySqlSupplierRepository.DeleteSupplierSql, StringComparison.Ordinal);

        foreach (var reference in new[]
                 {
                     "FROM compra WHERE IDFORN = @supplierId",
                     "FROM contas_pagar WHERE IDFORNEC = @supplierId",
                     "FROM forn_prod WHERE IDFORN = @supplierId",
                     "FROM pedido_item WHERE IDFORN = @supplierId"
                 })
        {
            Assert.Contains(reference, MySqlSupplierRepository.SupplierInUseSql, StringComparison.Ordinal);
        }

        Assert.Equal("%a\\%\\_\\\\b%", MySqlSupplierRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlSupplierRepository.BuildSearchPattern("  "));
        Assert.Equal(1, MySqlSupplierRepository.DefaultStatus);
        Assert.Equal(1, MySqlSupplierRepository.DefaultTaxType);
        Assert.Equal("J", MySqlSupplierRepository.DefaultType);
        Assert.Equal("12.345.678/0001-99", MySqlSupplierRepository.FormatDocument("12345678000199", "J"));
        Assert.Equal("123.456.789-01", MySqlSupplierRepository.FormatDocument("123.456.789-01", "F"));
        Assert.Equal("ABC", MySqlSupplierRepository.FormatDocument(" ABC ", "J"));
        Assert.Equal(string.Empty, MySqlSupplierRepository.FormatDocument(null, "J"));
    }

    private static object ValidCreatePayload(string corporateName) =>
        new
        {
            corporateName,
            address = new { street = "Rua Teste", number = "1" }
        };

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
