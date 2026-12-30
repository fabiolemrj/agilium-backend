using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Finance;
using Agilium.Manager.Application.Finance;
using Agilium.Manager.Infrastructure.Finance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class FinancialCategoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestFinancialCategoryRepository _repository;

    public FinancialCategoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestFinancialCategoryRepository)_factory.Services
            .GetRequiredService<IFinancialCategoryRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryCategoryEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/finance/categories");
        using var detail = await client.GetAsync("/api/v1/finance/categories/3101");
        using var create = await client.PostAsJsonAsync("/api/v1/finance/categories", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/finance/categories/3101", new { });
        using var delete = await client.DeleteAsync("/api/v1/finance/categories/3102");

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
            "/api/v1/finance/categories",
            new { name = "NOVA" });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/finance/categories/3101",
            new { name = "CLIENTE 2" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/finance/categories/3103");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(FinancialCategoryEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/finance/categories",
            new { name = "  IMPOSTOS  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("4200", createdBody.GetProperty("id").GetString());

        var creatorCategory = await _repository.GetByIdAsync(4200, CancellationToken.None);
        Assert.NotNull(creatorCategory);
        Assert.Equal("IMPOSTOS", creatorCategory!.Name);
        Assert.Equal(1, creatorCategory.Status);

        using var updater = CreateAuthorizedClient(FinancialCategoryEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/finance/categories/3101",
            new { name = "CLIENTE", status = 0 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedCategory = await _repository.GetByIdAsync(3101, CancellationToken.None);
        Assert.Equal(0, updatedCategory!.Status);

        using var deleter = CreateAuthorizedClient(FinancialCategoryEndpoint.DeleteTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/finance/categories/3103");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await _repository.GetByIdAsync(3103, CancellationToken.None));

        using var wrongTag = CreateAuthorizedClient(FinancialCategoryEndpoint.UpdateTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/finance/categories/3102",
            new { name = "FORNECEDOR 2" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListsCategoriesOrderedByNameWithFiltersAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/finance/categories");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["CLIENTE", "FORNECEDOR", "INATIVA"],
            body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
                .ToArray());
        Assert.Equal(3, body.GetProperty("totalCount").GetInt64());
        var first = body.GetProperty("items")[0];
        Assert.Equal("3101", first.GetProperty("id").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());

        using var active = await client.GetAsync("/api/v1/finance/categories?status=1");
        var activeBody = await active.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, activeBody.GetProperty("totalCount").GetInt64());

        using var search = await client.GetAsync("/api/v1/finance/categories?search=fornec");
        var searchBody = await search.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, searchBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "FORNECEDOR",
            searchBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var secondPage = await client.GetAsync("/api/v1/finance/categories?page=2&pageSize=2");
        var secondBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, secondBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "INATIVA",
            secondBody.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task RejectsInvalidQueryParameters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var invalidStatus = await client.GetAsync("/api/v1/finance/categories?status=2");
        using var invalidPage = await client.GetAsync("/api/v1/finance/categories?page=0");
        using var invalidPageSize = await client.GetAsync("/api/v1/finance/categories?pageSize=101");
        using var invalidSearch = await client.GetAsync(
            "/api/v1/finance/categories?search=" + new string('a', 101));

        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidSearch.StatusCode);
    }

    [Fact]
    public async Task ReturnsCategoryDetailAndRejectsUnknownIdentifiers()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/finance/categories/3101");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var body = await found.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["id", "name", "status"],
            body.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("CLIENTE", body.GetProperty("name").GetString());

        using var missing = await client.GetAsync("/api/v1/finance/categories/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "FINANCIAL_CATEGORY_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/finance/categories/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ValidatesCategoryPayload()
    {
        using var client = CreateAuthorizedClient(FinancialCategoryEndpoint.CreateTag);

        var invalidPayloads = new object[]
        {
            new { name = "" },
            new { name = "   " },
            new { name = new string('a', 21) },
            new { name = "VÁLIDA", status = 2 }
        };

        foreach (var payload in invalidPayloads)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/finance/categories", payload);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        using var invalidStatusResponse = await client.PostAsJsonAsync(
            "/api/v1/finance/categories",
            new { name = "OK", status = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatusResponse.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(await invalidStatusResponse.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task UpdateAndDeleteRejectUnknownCategories()
    {
        using var updater = CreateAuthorizedClient(FinancialCategoryEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/finance/categories/999",
            new { name = "X" });
        Assert.Equal(HttpStatusCode.NotFound, updated.StatusCode);

        using var invalid = await updater.PutAsJsonAsync(
            "/api/v1/finance/categories/abc",
            new { name = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using var deleter = CreateAuthorizedClient(FinancialCategoryEndpoint.DeleteTag);
        using var missing = await deleter.DeleteAsync("/api/v1/finance/categories/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await deleter.DeleteAsync("/api/v1/finance/categories/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task DeleteIsBlockedWhenTheCategoryIsUsed()
    {
        using var client = CreateAuthorizedClient(FinancialCategoryEndpoint.DeleteTag);

        using var payables = await client.DeleteAsync("/api/v1/finance/categories/3102");
        Assert.Equal(HttpStatusCode.Conflict, payables.StatusCode);
        Assert.Contains(
            "FINANCIAL_CATEGORY_IN_USE",
            await payables.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var receivables = await client.DeleteAsync("/api/v1/finance/categories/3101");
        Assert.Equal(HttpStatusCode.Conflict, receivables.StatusCode);

        using var deleted = await client.DeleteAsync("/api/v1/finance/categories/3103");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var again = await client.DeleteAsync("/api/v1/finance/categories/3103");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task RejectsTokensWithoutActorClaims()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var response = await client.GetAsync("/api/v1/finance/categories");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void CategorySqlStaysParameterized()
    {
        string[] readStatements =
        [
            MySqlFinancialCategoryRepository.SelectPageSql,
            MySqlFinancialCategoryRepository.CountPageSql,
            MySqlFinancialCategoryRepository.SelectByIdSql,
            MySqlFinancialCategoryRepository.ExistsSql,
            MySqlFinancialCategoryRepository.InUseSql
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
            MySqlFinancialCategoryRepository.InsertSql,
            MySqlFinancialCategoryRepository.UpdateSql,
            MySqlFinancialCategoryRepository.DeleteSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains(
            "ORDER BY C.NMCATEG, C.IDCATEG",
            MySqlFinancialCategoryRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlFinancialCategoryRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM contas_pagar WHERE IDCATEG_FINANC = @categoryId",
            MySqlFinancialCategoryRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM contas_receber WHERE IDCATEG_FINANC = @categoryId",
            MySqlFinancialCategoryRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO categ_financ",
            MySqlFinancialCategoryRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "DELETE FROM categ_financ",
            MySqlFinancialCategoryRepository.DeleteSql,
            StringComparison.Ordinal);
        Assert.DoesNotContain("IDEMPRESA", MySqlFinancialCategoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Equal(
            "%a\\%\\_\\\\b%",
            MySqlFinancialCategoryRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlFinancialCategoryRepository.BuildSearchPattern("  "));
        Assert.Equal(1, MySqlFinancialCategoryRepository.ActiveStatus);
        Assert.Equal(20, FinancialCategoryEndpoint.MaximumNameLength);
        Assert.Equal("TAG:2096", FinancialCategoryEndpoint.CreateTag);
        Assert.Equal("TAG:2097", FinancialCategoryEndpoint.DeleteTag);
        Assert.Equal("TAG:2098", FinancialCategoryEndpoint.ViewTag);
        Assert.Equal("TAG:2099", FinancialCategoryEndpoint.UpdateTag);
        Assert.Equal("TAG:2100", FinancialCategoryEndpoint.ExportTag);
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
