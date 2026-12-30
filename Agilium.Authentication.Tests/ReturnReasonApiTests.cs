using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Returns;
using Agilium.Manager.Application.Returns;
using Agilium.Manager.Infrastructure.Returns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class ReturnReasonApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestReturnReasonRepository _repository;

    public ReturnReasonApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestReturnReasonRepository)_factory.Services
            .GetRequiredService<IReturnReasonRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryReasonEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/returns/reasons");
        using var detail = await client.GetAsync("/api/v1/returns/reasons/4701");
        using var create = await client.PostAsJsonAsync("/api/v1/returns/reasons", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/returns/reasons/4701", new { });
        using var delete = await client.DeleteAsync("/api/v1/returns/reasons/4702");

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
            "/api/v1/returns/reasons",
            new { name = "NOVO" });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/returns/reasons/4701",
            new { name = "DESISTÊNCIA 2" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/returns/reasons/4702");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(ReturnReasonEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/returns/reasons",
            new { name = "TROCA" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("4900", createdBody.GetProperty("id").GetString());

        using var updater = CreateAuthorizedClient(ReturnReasonEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/returns/reasons/4701",
            new { name = "DESISTÊNCIA 2" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(ReturnReasonEndpoint.DeleteTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/returns/reasons/4702");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(ReturnReasonEndpoint.UpdateTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/returns/reasons/4701",
            new { name = "DESISTÊNCIA 3" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListsOnlyTheCompanyReasonsOrderedByNameWithReturnCounts()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/returns/reasons");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
            .ToArray();

        Assert.Equal(["DESISTÊNCIA", "INATIVO", "PRODUTO VENCIDO"], items);
        Assert.Equal(3, body.GetProperty("totalCount").GetInt64());
        var first = body.GetProperty("items")[0];
        Assert.Equal("4701", first.GetProperty("id").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal(3, first.GetProperty("returnCount").GetInt64());
    }

    [Fact]
    public async Task FiltersBySearchStatusAndPaginates()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var active = await client.GetAsync("/api/v1/returns/reasons?status=1");
        var activeBody = await active.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["DESISTÊNCIA", "PRODUTO VENCIDO"],
            activeBody.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
                .ToArray());

        using var search = await client.GetAsync("/api/v1/returns/reasons?search=venc");
        var searchBody = await search.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, searchBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "PRODUTO VENCIDO",
            searchBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var secondPage = await client.GetAsync("/api/v1/returns/reasons?page=2&pageSize=2");
        var secondBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, secondBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "PRODUTO VENCIDO",
            secondBody.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task RejectsInvalidQueryParameters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var invalidStatus = await client.GetAsync("/api/v1/returns/reasons?status=2");
        using var invalidPage = await client.GetAsync("/api/v1/returns/reasons?page=0");
        using var invalidPageSize = await client.GetAsync("/api/v1/returns/reasons?pageSize=500");
        using var longSearch = await client.GetAsync(
            $"/api/v1/returns/reasons?search={new string('a', 101)}");

        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longSearch.StatusCode);
    }

    [Fact]
    public async Task ReturnsDetailAndNotFoundForOtherCompaniesOrUnknownIds()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/returns/reasons/4701");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var body = await found.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DESISTÊNCIA", body.GetProperty("name").GetString());
        Assert.Equal(3, body.GetProperty("returnCount").GetInt64());

        using var otherCompany = await client.GetAsync("/api/v1/returns/reasons/4704");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Contains(
            "RETURN_REASON_NOT_FOUND",
            await otherCompany.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.GetAsync("/api/v1/returns/reasons/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task ValidatesNameAndStatusOnCreate()
    {
        using var client = CreateAuthorizedClient(ReturnReasonEndpoint.CreateTag);

        using var emptyName = await client.PostAsJsonAsync(
            "/api/v1/returns/reasons",
            new { name = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, emptyName.StatusCode);
        Assert.Contains(
            "name",
            await emptyName.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var longName = await client.PostAsJsonAsync(
            "/api/v1/returns/reasons",
            new { name = new string('a', 51) });
        Assert.Equal(HttpStatusCode.BadRequest, longName.StatusCode);

        using var invalidStatus = await client.PostAsJsonAsync(
            "/api/v1/returns/reasons",
            new { name = "TROCA", status = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        using var valid = await client.PostAsJsonAsync(
            "/api/v1/returns/reasons",
            new { name = "  TROCA  ", status = 0 });
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
        var body = await valid.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("id").GetString();
        var stored = await _repository.GetByIdAsync(1, long.Parse(id!), CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal("TROCA", stored!.Name);
        Assert.Equal(0, stored.Status);
    }

    [Fact]
    public async Task UpdatesAReasonAndRejectsUnknownIds()
    {
        using var client = CreateAuthorizedClient(ReturnReasonEndpoint.UpdateTag);

        using var updated = await client.PutAsJsonAsync(
            "/api/v1/returns/reasons/4703",
            new { name = "INATIVO 2", status = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var stored = await _repository.GetByIdAsync(1, 4703, CancellationToken.None);
        Assert.Equal("INATIVO 2", stored!.Name);
        Assert.Equal(1, stored.Status);

        using var missing = await client.PutAsJsonAsync(
            "/api/v1/returns/reasons/9999",
            new { name = "SEM REGISTRO" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "RETURN_REASON_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.PutAsJsonAsync(
            "/api/v1/returns/reasons/0",
            new { name = "SEM REGISTRO" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task BlocksDeletionWhenTheReasonIsUsedByReturns()
    {
        using var client = CreateAuthorizedClient(ReturnReasonEndpoint.DeleteTag);

        using var inUse = await client.DeleteAsync("/api/v1/returns/reasons/4701");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "RETURN_REASON_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var deleted = await client.DeleteAsync("/api/v1/returns/reasons/4702");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await _repository.GetByIdAsync(1, 4702, CancellationToken.None));

        using var missing = await client.DeleteAsync("/api/v1/returns/reasons/4702");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task RejectsTokensWithoutActorClaims()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var response = await client.GetAsync("/api/v1/returns/reasons");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ReasonSqlStaysParameterizedAndScopedToTheCompany()
    {
        string[] readStatements =
        [
            MySqlReturnReasonRepository.SelectPageSql,
            MySqlReturnReasonRepository.CountPageSql,
            MySqlReturnReasonRepository.SelectByIdSql,
            MySqlReturnReasonRepository.ExistsSql,
            MySqlReturnReasonRepository.InUseSql
        ];
        foreach (var statement in readStatements)
        {
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlReturnReasonRepository.InsertSql,
            MySqlReturnReasonRepository.UpdateSql,
            MySqlReturnReasonRepository.DeleteSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(
            "WHERE M.IDEMPRESA = @companyId",
            MySqlReturnReasonRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY M.DSMOTDEV",
            MySqlReturnReasonRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlReturnReasonRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM devolucao AS D WHERE D.IDMOTDEV = M.IDMOTDEV",
            MySqlReturnReasonRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "WHERE IDMOTDEV = @reasonId AND IDEMPRESA = @companyId",
            MySqlReturnReasonRepository.ExistsSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM devolucao WHERE IDMOTDEV = @reasonId",
            MySqlReturnReasonRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO motivo_devolucao",
            MySqlReturnReasonRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "DELETE FROM motivo_devolucao",
            MySqlReturnReasonRepository.DeleteSql,
            StringComparison.Ordinal);
        Assert.Equal(
            "%a\\%\\_\\\\b%",
            MySqlReturnReasonRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlReturnReasonRepository.BuildSearchPattern("  "));
        Assert.Equal(1, MySqlReturnReasonRepository.ActiveStatus);
        Assert.Equal(50, ReturnReasonEndpoint.MaximumNameLength);
        Assert.Equal("TAG:2151", ReturnReasonEndpoint.CreateTag);
        Assert.Equal("TAG:2152", ReturnReasonEndpoint.DeleteTag);
        Assert.Equal("TAG:2154", ReturnReasonEndpoint.UpdateTag);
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
