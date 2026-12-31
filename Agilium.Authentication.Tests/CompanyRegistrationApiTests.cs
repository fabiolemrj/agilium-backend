using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Companies;
using Agilium.Manager.Application.Companies;
using Agilium.Manager.Infrastructure.Companies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class CompanyRegistrationApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestCompanyRepository _repository;

    public CompanyRegistrationApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestCompanyRepository)_factory.Services
            .GetRequiredService<ICompanyRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryCompanyRegistrationEndpoint()
    {
        using var client = _factory.CreateClient();

        using var detail = await client.GetAsync("/api/v1/companies/1");
        using var create = await client.PostAsJsonAsync("/api/v1/companies", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/companies/1", new { });
        using var delete = await client.DeleteAsync("/api/v1/companies/2");

        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var viewerDetail = await viewer.GetAsync("/api/v1/companies/1");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest());
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/companies/1",
            ValidRequest(corporateName: "MAIN COMPANY ATUALIZADA"));
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/companies/2");
        Assert.Equal(HttpStatusCode.OK, viewerDetail.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(CompanyEndpoint.CreateCompanyTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var createdId = createdBody.GetProperty("id").GetString();
        Assert.True(long.Parse(createdId!) >= 900000000000000001);
        Assert.Equal("000003", createdBody.GetProperty("code").GetString());

        using var updater = CreateAuthorizedClient(CompanyEndpoint.UpdateCompanyTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/companies/1",
            ValidRequest(corporateName: "MAIN COMPANY ATUALIZADA"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(CompanyEndpoint.DeleteCompanyTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/companies/2");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(CompanyEndpoint.UpdateCompanyTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/companies/2",
            ValidRequest());
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task CreateGeneratesCompanyIdInternallyAndIgnoresClientSuppliedId()
    {
        using var creator = CreateAuthorizedClient(CompanyEndpoint.CreateCompanyTag);

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(csc: "novo-csc"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        Assert.True(long.TryParse(id, out var parsedId));
        Assert.True(parsedId >= 900000000000000001);
        Assert.NotEqual(1, parsedId);
        Assert.NotEqual(2, parsedId);
        Assert.Equal("000003", body.GetProperty("code").GetString());

        using var second = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            new Dictionary<string, object?>(ValidRequestFields(), StringComparer.Ordinal)
            {
                ["companyId"] = "123",
                ["corporateName"] = "OUTRA NOVA EMPRESA LTDA",
                ["fantasyName"] = "Outra Nova",
                ["cnpj"] = "22.333.444/0001-55"
            });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        var secondId = secondBody.GetProperty("id").GetString();
        Assert.NotEqual("123", secondId);
        Assert.NotEqual(id, secondId);
        Assert.Equal("000004", secondBody.GetProperty("code").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync($"/api/v1/companies/{id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var detailBody = await detail.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(detailBody);
        var root = json.RootElement;
        Assert.Equal(id, root.GetProperty("companyId").GetString());
        Assert.Equal("NOVA EMPRESA LTDA", root.GetProperty("corporateName").GetString());
        Assert.True(root.GetProperty("hasCsc").GetBoolean());
        Assert.False(root.GetProperty("hasCscHomolog").GetBoolean());
        Assert.False(root.GetProperty("hasSiteMercadoClientSecret").GetBoolean());
        Assert.DoesNotContain("novo-csc", detailBody, StringComparison.Ordinal);
        Assert.False(root.TryGetProperty("csc", out _));
        Assert.False(root.TryGetProperty("cscHomolog", out _));
        Assert.False(root.TryGetProperty("siteMercadoClientSecret", out _));
    }

    [Fact]
    public async Task CreateValidatesRequiredFieldsAndContacts()
    {
        using var creator = CreateAuthorizedClient(CompanyEndpoint.CreateCompanyTag);

        using var empty = await creator.PostAsJsonAsync("/api/v1/companies", new { });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var emptyErrors = (await empty.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("errors");
        Assert.False(emptyErrors.TryGetProperty("companyId", out _));
        Assert.True(emptyErrors.TryGetProperty("corporateName", out _));
        Assert.True(emptyErrors.TryGetProperty("fantasyName", out _));
        Assert.True(emptyErrors.TryGetProperty("cnpj", out _));
        Assert.True(emptyErrors.TryGetProperty("companyType", out _));
        Assert.True(emptyErrors.TryGetProperty("crt", out _));
        Assert.True(emptyErrors.TryGetProperty("address", out _));

        using var badEmail = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(
                contacts: [new { type = 6, description1 = "email-invalido", description2 = (string?)null }]));
        using var badContactType = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(
                contacts: [new { type = 10, description1 = "Teste", description2 = (string?)null }]));
        using var badCode = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(code: "ABC"));
        using var badCapacity = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(storageCapacity: 1.23456m));
        using var badAddress = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(address: new { street = "   " }));

        Assert.Equal(HttpStatusCode.BadRequest, badEmail.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badContactType.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badCode.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badCapacity.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badAddress.StatusCode);

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest(
                contacts:
                [
                    new { type = 2, description1 = "11 3000-1111", description2 = "Comercial" },
                    new { type = 6, description1 = "nova@empresa.example", description2 = (string?)null }
                ]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var createdId = createdBody.GetProperty("id").GetString();
        Assert.Equal("000003", createdBody.GetProperty("code").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync($"/api/v1/companies/{createdId}");
        var body = await detail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(createdId, body.GetProperty("companyId").GetString());
        Assert.Equal("Rua Nova", body.GetProperty("address").GetProperty("street").GetString());
        Assert.Equal("Campinas", body.GetProperty("address").GetProperty("city").GetString());
        var contacts = body.GetProperty("contacts").EnumerateArray().ToArray();
        Assert.Equal(2, contacts.Length);
        Assert.Equal(2, contacts[0].GetProperty("type").GetInt32());
        Assert.Equal("nova@empresa.example", contacts[1].GetProperty("description1").GetString());
        Assert.Equal(1, body.GetProperty("companyType").GetInt32());
        Assert.Equal(3, body.GetProperty("crt").GetInt32());
        Assert.Equal(1, body.GetProperty("isMicroCompany").GetInt32());
    }

    [Fact]
    public async Task DetailReturnsCompanyDataWithoutSecretsAndScopedByCompany()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/companies/1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement;
        Assert.Equal("1", root.GetProperty("companyId").GetString());
        Assert.Equal("000001", root.GetProperty("code").GetString());
        Assert.Equal("MAIN COMPANY LTDA", root.GetProperty("corporateName").GetString());
        Assert.Equal("Main Company", root.GetProperty("fantasyName").GetString());
        Assert.Equal("12.345.678/0001-90", root.GetProperty("cnpj").GetString());
        Assert.Equal(1000.5m, root.GetProperty("storageCapacity").GetDecimal());
        Assert.Equal(2, root.GetProperty("companyType").GetInt32());
        Assert.Equal(1, root.GetProperty("crt").GetInt32());
        Assert.True(root.GetProperty("hasCsc").GetBoolean());
        Assert.True(root.GetProperty("hasCscHomolog").GetBoolean());
        Assert.True(root.GetProperty("hasSiteMercadoClientSecret").GetBoolean());
        Assert.Equal("LOJA1", root.GetProperty("siteMercadoStoreId").GetString());
        Assert.Equal("client-1", root.GetProperty("siteMercadoClientId").GetString());
        Assert.Equal("Rua Principal", root.GetProperty("address").GetProperty("street").GetString());
        Assert.Equal("Sao Paulo", root.GetProperty("address").GetProperty("city").GetString());
        Assert.Equal(2, root.GetProperty("contacts").GetArrayLength());
        Assert.DoesNotContain("segredo", raw, StringComparison.OrdinalIgnoreCase);
        Assert.False(root.TryGetProperty("csc", out _));
        Assert.False(root.TryGetProperty("cscHomolog", out _));
        Assert.False(root.TryGetProperty("siteMercadoClientSecret", out _));

        using var unknown = await client.GetAsync("/api/v1/companies/999");
        using var invalid = await client.GetAsync("/api/v1/companies/0");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task UpdateKeepsClearsAndSetsSecretsAndRejectsDuplicateCode()
    {
        using var updater = CreateAuthorizedClient(CompanyEndpoint.UpdateCompanyTag);

        using var keepSecrets = await updater.PutAsJsonAsync(
            "/api/v1/companies/1",
            ValidRequest(code: "000001", corporateName: "MAIN COMPANY LTDA 2"));
        Assert.Equal(HttpStatusCode.OK, keepSecrets.StatusCode);
        Assert.Equal("segredo", _repository.StoredSecret(1));
        Assert.Equal("segredo-homol", _repository.StoredSecret(1, homolog: true));

        using var clearCsc = await updater.PutAsJsonAsync(
            "/api/v1/companies/1",
            ValidRequest(csc: ""));
        Assert.Equal(HttpStatusCode.OK, clearCsc.StatusCode);
        Assert.Null(_repository.StoredSecret(1));
        Assert.Equal("segredo-homol", _repository.StoredSecret(1, homolog: true));

        using var setCsc = await updater.PutAsJsonAsync(
            "/api/v1/companies/1",
            ValidRequest(csc: "csc-novo"));
        Assert.Equal(HttpStatusCode.OK, setCsc.StatusCode);
        Assert.Equal("csc-novo", _repository.StoredSecret(1));

        using var duplicateCode = await updater.PutAsJsonAsync(
            "/api/v1/companies/1",
            ValidRequest(code: "000002"));
        Assert.Equal(HttpStatusCode.Conflict, duplicateCode.StatusCode);
        Assert.Equal(
            "COMPANY_CODE_IN_USE",
            (await duplicateCode.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var notFound = await updater.PutAsJsonAsync(
            "/api/v1/companies/999",
            ValidRequest());
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task DeleteRejectsInUseAndRemovesUnusedCompany()
    {
        using var deleter = CreateAuthorizedClient(CompanyEndpoint.DeleteCompanyTag);

        using var inUse = await deleter.DeleteAsync("/api/v1/companies/1");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Equal(
            "COMPANY_IN_USE",
            (await inUse.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var deleted = await deleter.DeleteAsync("/api/v1/companies/2");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var missing = await deleter.DeleteAsync("/api/v1/companies/2");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var creator = CreateAuthorizedClient(CompanyEndpoint.CreateCompanyTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/companies",
            ValidRequest());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdId = (await created.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id").GetString();
        using var removed = await deleter.DeleteAsync($"/api/v1/companies/{createdId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
    }

    [Fact]
    public void CompanyQueriesAreParameterizedAndGenerateIdInternally()
    {
        Assert.Contains("@companyId", MySqlCompanyRepository.SelectDetailSql, StringComparison.Ordinal);
        Assert.Contains("@addressId", MySqlCompanyRepository.SelectAddressSql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlCompanyRepository.SelectContactsSql, StringComparison.Ordinal);
        Assert.Contains("FROM empresa AS e", MySqlCompanyRepository.SelectDetailSql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlCompanyRepository.InsertCompanySql, StringComparison.Ordinal);
        Assert.Contains("@updateCsc", MySqlCompanyRepository.UpdateCompanySql, StringComparison.Ordinal);
        Assert.Contains("@updateCscHomolog", MySqlCompanyRepository.UpdateCompanySql, StringComparison.Ordinal);
        Assert.Contains("@updateClientSecret", MySqlCompanyRepository.UpdateCompanySql, StringComparison.Ordinal);
        Assert.Contains("UUID_SHORT()", MySqlCompanyRepository.SelectUuidShortSql, StringComparison.Ordinal);
        Assert.DoesNotContain("CSC", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CLIENTSECRET", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NUCNPJ", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
    }

    private Dictionary<string, object?> ValidRequestFields() => new(StringComparer.Ordinal)
    {
        ["code"] = (string?)null,
        ["corporateName"] = "NOVA EMPRESA LTDA",
        ["fantasyName"] = "Nova Empresa",
        ["cnpj"] = "11.222.333/0001-44",
        ["stateRegistration"] = "123",
        ["stateRegistrationLinked"] = null,
        ["municipalRegistration"] = "456",
        ["distributorName"] = null,
        ["juntaRegistration"] = null,
        ["storageCapacity"] = 10.5m,
        ["isMicroCompany"] = 1,
        ["isPresumedProfit"] = 0,
        ["companyType"] = 1,
        ["crt"] = 3,
        ["cscId"] = "1",
        ["csc"] = null,
        ["cnae"] = "4731800",
        ["cscHomologId"] = null,
        ["cscHomolog"] = null,
        ["siteMercadoStoreId"] = null,
        ["siteMercadoClientId"] = null,
        ["siteMercadoClientSecret"] = null,
        ["address"] = new
        {
            street = "Rua Nova",
            number = "10",
            complement = (string?)null,
            district = "Centro",
            zipCode = "13000000",
            city = "Campinas",
            state = "SP",
            country = "Brasil",
            ibge = 3509502,
            reference = (string?)null
        },
        ["contacts"] = (object?)null
    };

    private object ValidRequest(
        string? code = null,
        string corporateName = "NOVA EMPRESA LTDA",
        string? csc = null,
        decimal? storageCapacity = 10.5m,
        object? address = null,
        object[]? contacts = null)
    {
        var body = ValidRequestFields();
        body["code"] = code;
        body["corporateName"] = corporateName;
        body["csc"] = csc;
        body["storageCapacity"] = storageCapacity;
        body["address"] = address ?? new
        {
            street = "Rua Nova",
            number = "10",
            complement = (string?)null,
            district = "Centro",
            zipCode = "13000000",
            city = "Campinas",
            state = "SP",
            country = "Brasil",
            ibge = 3509502,
            reference = (string?)null
        };
        body["contacts"] = contacts;
        return body;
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
