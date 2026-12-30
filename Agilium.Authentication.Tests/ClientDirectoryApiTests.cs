using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Clients;
using Agilium.Manager.Application.Clients;
using Agilium.Manager.Infrastructure.Clients;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class ClientDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestClientRepository _repository;

    public ClientDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestClientRepository)_factory.Services
            .GetRequiredService<IClientRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryClientEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/clients");
        using var detail = await client.GetAsync("/api/v1/clients/101");
        using var create = await client.PostAsJsonAsync("/api/v1/clients", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/clients/101", new { });
        using var delete = await client.DeleteAsync("/api/v1/clients/101");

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
            "/api/v1/clients",
            new { name = "Novo" });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/clients/102",
            new { name = "Beta" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/clients/103");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(ClientEndpoint.CreateClientTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/clients",
            new { name = "Criado" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var updater = CreateAuthorizedClient(ClientEndpoint.UpdateClientTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/clients/102",
            new { name = "Alterado" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(ClientEndpoint.DeleteClientTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/clients/103");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(ClientEndpoint.CreateClientTag + "0");
        using var wrongTagCreate = await wrongTag.PostAsJsonAsync(
            "/api/v1/clients",
            new { name = "Negado" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagCreate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithFiltersAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/clients");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        var first = items[0];
        Assert.Equal("101", first.GetProperty("clientId").GetString());
        Assert.Equal("000001", first.GetProperty("code").GetString());
        Assert.Equal("Alpha Cliente", first.GetProperty("name").GetString());
        Assert.Equal("F", first.GetProperty("type").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal("12345678901", first.GetProperty("document").GetString());
        Assert.Equal("Belo Horizonte", first.GetProperty("city").GetString());
        Assert.Equal("MG", first.GetProperty("state").GetString());
        Assert.Equal(0, first.GetProperty("publicEmail").GetInt32());
        Assert.Equal(0, first.GetProperty("publicSms").GetInt32());
        Assert.StartsWith("2026-01-10", first.GetProperty("createdAt").GetString(), StringComparison.Ordinal);
        Assert.Equal("J", items[1].GetProperty("type").GetString());
        Assert.Equal("Beta Comercio", items[1].GetProperty("name").GetString());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);

        using var searchByAddress = await client.GetAsync("/api/v1/clients?search=Rua%20A");
        using var searchByAddressJson = JsonDocument.Parse(await searchByAddress.Content.ReadAsStringAsync());
        Assert.Equal(1, searchByAddressJson.RootElement.GetProperty("totalCount").GetInt64());

        using var searchByCode = await client.GetAsync("/api/v1/clients?search=000002");
        using var searchByCodeJson = JsonDocument.Parse(await searchByCode.Content.ReadAsStringAsync());
        Assert.Equal("Beta Comercio", searchByCodeJson.RootElement
            .GetProperty("items")[0].GetProperty("name").GetString());

        using var inactive = await client.GetAsync("/api/v1/clients?status=0");
        using var inactiveJson = JsonDocument.Parse(await inactive.Content.ReadAsStringAsync());
        Assert.Equal(1, inactiveJson.RootElement.GetProperty("totalCount").GetInt64());

        using var company = await client.GetAsync("/api/v1/clients?type=j");
        using var companyJson = JsonDocument.Parse(await company.Content.ReadAsStringAsync());
        Assert.Equal("102", companyJson.RootElement.GetProperty("items")[0]
            .GetProperty("clientId").GetString());

        using var secondPage = await client.GetAsync("/api/v1/clients?page=2&pageSize=1");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(3, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("Beta Comercio", secondPageJson.RootElement.GetProperty("items")[0]
            .GetProperty("name").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=2",
                     "?type=X",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/clients" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailReturnsFullProjectionIncludingAddressesAndContacts()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/clients/101");
        var body = await found.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("101", root.GetProperty("clientId").GetString());
        Assert.Equal("000001", root.GetProperty("code").GetString());
        Assert.Equal("F", root.GetProperty("type").GetString());
        Assert.Equal("12345678901", root.GetProperty("cpf").GetString());
        Assert.Equal("MG123", root.GetProperty("rg").GetString());
        Assert.Equal("1990-05-10", root.GetProperty("birthDate").GetString());
        var address = root.GetProperty("address");
        Assert.Equal("7001", address.GetProperty("addressId").GetString());
        Assert.Equal("Rua A", address.GetProperty("street").GetString());
        Assert.Equal("Centro", address.GetProperty("district").GetString());
        Assert.Equal("Belo Horizonte", address.GetProperty("city").GetString());
        Assert.Equal("MG", address.GetProperty("state").GetString());
        Assert.Equal(3106200, address.GetProperty("ibge").GetInt32());
        Assert.Equal("Av B", root.GetProperty("billingAddress").GetProperty("street").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("invoiceAddress").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("deliveryAddress").ValueKind);
        var contacts = root.GetProperty("contacts");
        Assert.Equal(2, contacts.GetArrayLength());
        Assert.Equal(6, contacts[0].GetProperty("type").GetInt32());
        Assert.Equal("alpha@example.com", contacts[0].GetProperty("description1").GetString());
        Assert.Equal(9, contacts[1].GetProperty("type").GetInt32());

        using var other = await client.GetAsync("/api/v1/clients/102");
        using var otherJson = JsonDocument.Parse(await other.Content.ReadAsStringAsync());
        Assert.Equal("J", otherJson.RootElement.GetProperty("type").GetString());
        Assert.Equal("Beta LTDA", otherJson.RootElement.GetProperty("corporateName").GetString());
        Assert.Equal("12345678000199", otherJson.RootElement.GetProperty("cnpj").GetString());
        Assert.Equal(JsonValueKind.Null, otherJson.RootElement.GetProperty("cpf").ValueKind);

        using var missing = await client.GetAsync("/api/v1/clients/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "CLIENT_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/clients/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndAppliesLegacyDefaults()
    {
        using var creator = CreateAuthorizedClient(ClientEndpoint.CreateClientTag);
        foreach (var payload in new object[]
                 {
                     new { name = (string?)null },
                     new { name = new string('n', 71) },
                     new { name = "X", type = "X" },
                     new { name = "X", status = 2 },
                     new { name = "X", publicEmail = 2 },
                     new { name = "X", publicSms = -1 },
                     new { name = "X", cpf = new string('1', 16) },
                     new { name = "X", cnpj = "12345678000199" },
                     new { name = "X", type = "J", cpf = "12345678901" },
                     new { name = "X", address = new { street = "" } },
                     new { name = "X", address = new { street = "Rua", number = new string('1', 21) } },
                     new { name = "X", address = new { street = "Rua", ibge = -1 } },
                     new { name = "X", contacts = new[] { new { type = 0, description1 = "x" } } },
                     new { name = "X", contacts = new[] { new { type = 1, description1 = "" } } },
                     new { name = "X", contacts = new[] { new { type = 6, description1 = "invalido" } } },
                     new { name = "X", contacts = new[] { new { type = 1, description1 = new string('d', 101) } } }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/clients", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/clients",
            new
            {
                name = "  Novo Cliente  ",
                cpf = " 12345678909 ",
                rg = "MG999",
                birthDate = "1995-03-20",
                address = new
                {
                    street = "  Rua Nova  ",
                    number = "45",
                    district = "Savassi",
                    zipCode = "30140000",
                    city = "Belo Horizonte",
                    state = "MG",
                    country = "Brasil",
                    ibge = 3106200
                },
                billingAddress = new { street = "Rua Cobranca" },
                contacts = new object[]
                {
                    new { type = 6, description1 = "novo@example.com" },
                    new { type = 9, description1 = "(31) 98888-7777", description2 = "celular" }
                }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("301", createdJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/clients/301");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000004", root.GetProperty("code").GetString());
        Assert.Equal("Novo Cliente", root.GetProperty("name").GetString());
        Assert.Equal("F", root.GetProperty("type").GetString());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal(0, root.GetProperty("publicEmail").GetInt32());
        Assert.Equal(0, root.GetProperty("publicSms").GetInt32());
        Assert.Equal("12345678909", root.GetProperty("cpf").GetString());
        Assert.Equal("MG999", root.GetProperty("rg").GetString());
        Assert.Equal("1995-03-20", root.GetProperty("birthDate").GetString());
        Assert.Equal("Rua Nova", root.GetProperty("address").GetProperty("street").GetString());
        Assert.Equal("Rua Cobranca", root.GetProperty("billingAddress").GetProperty("street").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("invoiceAddress").ValueKind);
        Assert.Equal(2, root.GetProperty("contacts").GetArrayLength());

        using var company = await creator.PostAsJsonAsync(
            "/api/v1/clients",
            new
            {
                name = "Empresa Nova",
                type = "j",
                corporateName = "Empresa Nova LTDA",
                cnpj = "12345678000199",
                stateRegistration = "IS999"
            });
        Assert.Equal(HttpStatusCode.Created, company.StatusCode);
        using var companyDetail = await viewer.GetAsync("/api/v1/clients/302");
        using var companyJson = JsonDocument.Parse(await companyDetail.Content.ReadAsStringAsync());
        var companyRoot = companyJson.RootElement;
        Assert.Equal("J", companyRoot.GetProperty("type").GetString());
        Assert.Equal("Empresa Nova LTDA", companyRoot.GetProperty("corporateName").GetString());
        Assert.Equal("IS999", companyRoot.GetProperty("stateRegistration").GetString());
        Assert.Equal(JsonValueKind.Null, companyRoot.GetProperty("cpf").ValueKind);
        Assert.Equal(JsonValueKind.Null, companyRoot.GetProperty("address").ValueKind);
        Assert.Equal(0, companyRoot.GetProperty("contacts").GetArrayLength());
    }

    [Fact]
    public async Task UpdatePersistsChangesKeepsTypeAndReplacesContacts()
    {
        using var updater = CreateAuthorizedClient(ClientEndpoint.UpdateClientTag);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/clients/101",
            new
            {
                name = "Alpha Atualizado",
                status = 0,
                publicEmail = 1,
                address = new { street = "Rua A Editada", city = "Belo Horizonte", state = "MG" },
                contacts = new[] { new { type = 9, description1 = "31988887777" } }
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("101", updatedJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/clients/101");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("Alpha Atualizado", root.GetProperty("name").GetString());
        Assert.Equal(0, root.GetProperty("status").GetInt32());
        Assert.Equal(1, root.GetProperty("publicEmail").GetInt32());
        Assert.Equal(0, root.GetProperty("publicSms").GetInt32());
        Assert.Equal("7001", root.GetProperty("address").GetProperty("addressId").GetString());
        Assert.Equal("Rua A Editada", root.GetProperty("address").GetProperty("street").GetString());
        Assert.Equal("Av B", root.GetProperty("billingAddress").GetProperty("street").GetString());
        var contacts = root.GetProperty("contacts");
        Assert.Equal(1, contacts.GetArrayLength());
        Assert.Equal(9, contacts[0].GetProperty("type").GetInt32());
        Assert.Equal("31988887777", contacts[0].GetProperty("description1").GetString());

        using var typeChange = await updater.PutAsJsonAsync(
            "/api/v1/clients/101",
            new { name = "Alpha", type = "J" });
        Assert.Equal(HttpStatusCode.BadRequest, typeChange.StatusCode);
        Assert.Contains(
            "type",
            await typeChange.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var companyUpdated = await updater.PutAsJsonAsync(
            "/api/v1/clients/102",
            new { name = "Beta Comercio SA", corporateName = "Beta SA", cnpj = "98765432000199" });
        Assert.Equal(HttpStatusCode.OK, companyUpdated.StatusCode);
        using var companyDetail = await viewer.GetAsync("/api/v1/clients/102");
        using var companyJson = JsonDocument.Parse(await companyDetail.Content.ReadAsStringAsync());
        Assert.Equal("J", companyJson.RootElement.GetProperty("type").GetString());
        Assert.Equal("Beta SA", companyJson.RootElement.GetProperty("corporateName").GetString());
        Assert.Equal(0, companyJson.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(1, companyJson.RootElement.GetProperty("publicEmail").GetInt32());

        using var missing = await updater.PutAsJsonAsync(
            "/api/v1/clients/999",
            new { name = "Fantasma" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/clients/abc",
            new { name = "Alpha" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesClientAndMapsInUseAndNotFound()
    {
        using var deleter = CreateAuthorizedClient(ClientEndpoint.DeleteClientTag);

        using var first = await deleter.DeleteAsync("/api/v1/clients/103");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/clients/103");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        _repository.InUseClientId = 101;
        using var inUse = await deleter.DeleteAsync("/api/v1/clients/101");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "CLIENT_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await deleter.DeleteAsync("/api/v1/clients/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task MissingActorClaimsAreRejected()
    {
        using var viewer = _factory.CreateClient();
        viewer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));
        using var list = await viewer.GetAsync("/api/v1/clients");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var creator = _factory.CreateClient();
        creator.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(ClientEndpoint.CreateClientTag, includeActorClaims: false));
        using var create = await creator.PostAsJsonAsync("/api/v1/clients", new { name = "Sem ator" });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Theory]
    [InlineData("alpha@example.com")]
    [InlineData("user.name@example.com")]
    [InlineData("")]
    public void LegacyEmailValidationAcceptsLegacyValidAddresses(string value)
    {
        Assert.True(ClientEndpoint.IsValidLegacyEmail(value));
    }

    [Theory]
    [InlineData("invalido")]
    [InlineData("a@b")]
    [InlineData("@b.com")]
    [InlineData("a@.com")]
    [InlineData("a b@c.com")]
    [InlineData("a@@b.com")]
    [InlineData("a..b@c.com")]
    [InlineData("a@-b.com")]
    [InlineData("a@_b.com")]
    [InlineData("a@com.com")]
    [InlineData("-a@b.com")]
    [InlineData("a@b.com.")]
    [InlineData("a@b,c.com")]
    public void LegacyEmailValidationRejectsLegacyInvalidAddresses(string value)
    {
        Assert.False(ClientEndpoint.IsValidLegacyEmail(value));
    }

    [Fact]
    public void ClientQueriesAreParameterizedAndOnlyTouchApprovedColumns()
    {
        string[] readStatements =
        [
            MySqlClientRepository.SelectPageSql,
            MySqlClientRepository.CountSql,
            MySqlClientRepository.SelectByIdSql,
            MySqlClientRepository.SelectAddressSql,
            MySqlClientRepository.SelectContactsSql,
            MySqlClientRepository.SelectNextCodeSql,
            MySqlClientRepository.SelectUuidShortSql,
            MySqlClientRepository.SelectClientForUpdateSql,
            MySqlClientRepository.SelectContactIdsSql,
            MySqlClientRepository.ClientInUseSql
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
            MySqlClientRepository.InsertClientSql,
            MySqlClientRepository.UpdateClientSql,
            MySqlClientRepository.UpsertIndividualSql,
            MySqlClientRepository.UpsertCompanySql,
            MySqlClientRepository.InsertAddressSql,
            MySqlClientRepository.UpdateAddressSql,
            MySqlClientRepository.InsertContactSql,
            MySqlClientRepository.InsertClientContactSql,
            MySqlClientRepository.DeleteClientContactsSql,
            MySqlClientRepository.DeleteContactSql,
            MySqlClientRepository.DeleteIndividualSql,
            MySqlClientRepository.DeleteCompanySql,
            MySqlClientRepository.DeleteClientSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("ORDER BY c.NMCLIENTE, c.IDCLIENTE", MySqlClientRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlClientRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("e.ENDER LIKE @pattern", MySqlClientRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("MAX(CAST(CDCLIENTE AS UNSIGNED))", MySqlClientRepository.SelectNextCodeSql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", MySqlClientRepository.SelectClientForUpdateSql, StringComparison.Ordinal);
        Assert.Contains("ON DUPLICATE KEY UPDATE", MySqlClientRepository.UpsertIndividualSql, StringComparison.Ordinal);
        Assert.Contains("cli_contato", MySqlClientRepository.SelectContactsSql, StringComparison.Ordinal);
        Assert.Contains("clientepf", MySqlClientRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("clientepj", MySqlClientRepository.SelectByIdSql, StringComparison.Ordinal);

        foreach (var table in new[]
                 {
                     "venda", "tmp_venda", "pedido", "devolucao", "contas_receber", "vale", "cli_preco"
                 })
        {
            Assert.Contains(
                $"FROM {table} WHERE IDCLIENTE = @clientId",
                MySqlClientRepository.ClientInUseSql,
                StringComparison.Ordinal);
        }

        Assert.Equal("%a\\%\\_\\\\b%", MySqlClientRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlClientRepository.BuildSearchPattern("  "));
        Assert.Equal(1, MySqlClientRepository.DefaultStatus);
        Assert.Equal(0, MySqlClientRepository.DefaultPublicity);
        Assert.Equal("F", MySqlClientRepository.DefaultType);
        Assert.Equal(6, ClientEndpoint.EmailContactType);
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
