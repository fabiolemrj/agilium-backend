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

public sealed class PlanAccountApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestPlanAccountRepository _repository;

    public PlanAccountApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestPlanAccountRepository)_factory.Services
            .GetRequiredService<IPlanAccountRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryPlanAccountEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/plan-accounts");
        using var tree = await client.GetAsync("/api/v1/plan-accounts/tree");
        using var detail = await client.GetAsync("/api/v1/plan-accounts/5001");
        using var movements = await client.GetAsync("/api/v1/plan-accounts/5001/movements");
        using var create = await client.PostAsJsonAsync("/api/v1/plan-accounts", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/plan-accounts/5001", new { });
        using var delete = await client.DeleteAsync("/api/v1/plan-accounts/5006");
        using var refresh = await client.PostAsync(
            "/api/v1/plan-accounts/5001/refresh-balance",
            null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, tree.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, movements.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task WriteEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "9", name = "DESPESAS", type = 1 });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/plan-accounts/5001",
            new { name = "ATIVO 2" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/plan-accounts/5006");
        using var forbiddenRefresh = await viewer.PostAsync(
            "/api/v1/plan-accounts/5001/refresh-balance",
            null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRefresh.StatusCode);

        using var creator = CreateAuthorizedClient(PlanAccountEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "9", name = "  DESPESAS  ", type = 1 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("9", createdBody.GetProperty("code").GetString());
        var createdId = long.Parse(createdBody.GetProperty("id").GetString()!);
        var createdAccount = await _repository.GetByIdAsync(1, createdId, CancellationToken.None);
        Assert.NotNull(createdAccount);
        Assert.Equal("DESPESAS", createdAccount!.Name);
        Assert.Equal("debit", createdAccount.Type);
        Assert.Equal(1, createdAccount.Status);

        using var updater = CreateAuthorizedClient(PlanAccountEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/5001",
            new { name = "ATIVO CIRCULANTE", status = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var refresher = CreateAuthorizedClient(PlanAccountEndpoint.RefreshBalanceTag);
        using var refreshed = await refresher.PostAsync(
            "/api/v1/plan-accounts/5001/refresh-balance",
            null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var refreshedBody = await refreshed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, refreshedBody.GetProperty("updatedAccounts").GetInt32());

        using var deleter = CreateAuthorizedClient(PlanAccountEndpoint.DeleteTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/plan-accounts/5006");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(PlanAccountEndpoint.CreateTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/plan-accounts/5002",
            new { name = "CAIXA 2" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListsAccountsOrderedByCodeWithFiltersAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/plan-accounts");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["1", "1.01", "1.02", "2", "2.01", "3", "4"],
            body.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("code").GetString() ?? string.Empty)
                .ToArray());
        Assert.Equal(7, body.GetProperty("totalCount").GetInt64());
        var first = body.GetProperty("items")[0];
        Assert.Equal("5001", first.GetProperty("id").GetString());
        Assert.Equal("ATIVO", first.GetProperty("name").GetString());
        Assert.Equal("debit", first.GetProperty("type").GetString());
        Assert.Equal(1000m, first.GetProperty("balance").GetDecimal());
        Assert.True(first.GetProperty("hasChildren").GetBoolean());
        Assert.False(first.GetProperty("selectable").GetBoolean());
        Assert.Equal("5001", body.GetProperty("items")[1].GetProperty("parentId").GetString());

        using var active = await client.GetAsync("/api/v1/plan-accounts?status=1");
        var activeBody = await active.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(6, activeBody.GetProperty("totalCount").GetInt64());

        using var credit = await client.GetAsync("/api/v1/plan-accounts?type=2");
        var creditBody = await credit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, creditBody.GetProperty("totalCount").GetInt64());

        using var children = await client.GetAsync("/api/v1/plan-accounts?parentId=5001");
        var childrenBody = await children.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, childrenBody.GetProperty("totalCount").GetInt64());

        using var search = await client.GetAsync("/api/v1/plan-accounts?search=banc");
        var searchBody = await search.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, searchBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "BANCOS",
            searchBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var secondPage = await client.GetAsync("/api/v1/plan-accounts?page=2&pageSize=2");
        var secondBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(7, secondBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            ["1.02", "2"],
            secondBody.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("code").GetString() ?? string.Empty)
                .ToArray());
    }

    [Fact]
    public async Task RejectsInvalidQueryParameters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var invalidStatus = await client.GetAsync("/api/v1/plan-accounts?status=2");
        using var invalidType = await client.GetAsync("/api/v1/plan-accounts?type=0");
        using var invalidParent = await client.GetAsync("/api/v1/plan-accounts?parentId=abc");
        using var invalidPage = await client.GetAsync("/api/v1/plan-accounts?page=0");
        using var invalidPageSize = await client.GetAsync("/api/v1/plan-accounts?pageSize=101");
        using var invalidSearch = await client.GetAsync(
            "/api/v1/plan-accounts?search=" + new string('a', 101));
        using var invalidTreeStatus = await client.GetAsync("/api/v1/plan-accounts/tree?status=9");
        using var invalidFrom = await client.GetAsync(
            "/api/v1/plan-accounts/5001/movements?from=31/12/2026");
        using var invalidRange = await client.GetAsync(
            "/api/v1/plan-accounts/5001/movements?from=2026-12-31&to=2026-12-01");

        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidType.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidParent.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidSearch.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidTreeStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidFrom.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRange.StatusCode);
    }

    [Fact]
    public async Task TreeReturnsHierarchyWithDepthAndSelectableOnlyLeaves()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var tree = await client.GetAsync("/api/v1/plan-accounts/tree");
        Assert.Equal(HttpStatusCode.OK, tree.StatusCode);
        var body = await tree.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.EnumerateArray().ToArray();
        Assert.Equal(
            ["1", "1.01", "1.02", "2", "2.01", "3", "4"],
            items.Select(item => item.GetProperty("code").GetString() ?? string.Empty).ToArray());
        Assert.Equal(
            [0, 1, 1, 0, 1, 0, 0],
            items.Select(item => item.GetProperty("depth").GetInt32()).ToArray());
        Assert.True(items[1].GetProperty("selectable").GetBoolean());
        Assert.False(items[0].GetProperty("selectable").GetBoolean());
        Assert.False(items[6].GetProperty("selectable").GetBoolean());

        using var active = await client.GetAsync("/api/v1/plan-accounts/tree?status=1");
        var activeBody = await active.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(6, activeBody.GetArrayLength());

        using var selectable = await client.GetAsync(
            "/api/v1/plan-accounts/tree?status=1&selectableOnly=true");
        var selectableBody = await selectable.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["1.01", "1.02", "2.01", "3"],
            selectableBody.EnumerateArray()
                .Select(item => item.GetProperty("code").GetString() ?? string.Empty)
                .ToArray());
        Assert.All(
            selectableBody.EnumerateArray(),
            item => Assert.Equal(0, item.GetProperty("depth").GetInt32()));
    }

    [Fact]
    public async Task DetailIsScopedToCompany()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var detail = await client.GetAsync("/api/v1/plan-accounts/5001");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var body = await detail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1", body.GetProperty("code").GetString());
        Assert.Equal(1000m, body.GetProperty("balance").GetDecimal());

        using var otherCompany = await client.GetAsync("/api/v1/plan-accounts/6001");
        using var missing = await client.GetAsync("/api/v1/plan-accounts/999999");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task CreateGeneratesChildCodeAndInheritsParentType()
    {
        using var creator = CreateAuthorizedClient(PlanAccountEndpoint.CreateTag);

        using var createdChild = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { parentId = "5001", name = "APLICACOES" });
        Assert.Equal(HttpStatusCode.Created, createdChild.StatusCode);
        var childBody = await createdChild.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1.03", childBody.GetProperty("code").GetString());
        var childId = long.Parse(childBody.GetProperty("id").GetString()!);
        var child = await _repository.GetByIdAsync(1, childId, CancellationToken.None);
        Assert.NotNull(child);
        Assert.Equal("5001", child!.ParentId);
        Assert.Equal("debit", child.Type);
        Assert.Equal(1, child.Status);

        using var providedCode = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { parentId = "5001", code = "1.10", name = "OUTRAS" });
        Assert.Equal(HttpStatusCode.Created, providedCode.StatusCode);
        var providedBody = await providedCode.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("1.10", providedBody.GetProperty("code").GetString());

        using var mismatchedType = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { parentId = "5001", name = "ERRADA", type = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, mismatchedType.StatusCode);

        using var wrongPrefix = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { parentId = "5001", code = "2.10", name = "ERRADA" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongPrefix.StatusCode);

        using var duplicate = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "1", name = "DUPLICADA", type = 1 });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(
            "PLAN_ACCOUNT_CODE_IN_USE",
            (await duplicate.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var missingParent = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { parentId = "999999", name = "ORFA" });
        Assert.Equal(HttpStatusCode.BadRequest, missingParent.StatusCode);
        Assert.Equal(
            "PLAN_ACCOUNT_PARENT_NOT_FOUND",
            (await missingParent.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var inactiveParent = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { parentId = "5007", name = "FILHA INATIVA" });
        Assert.Equal(HttpStatusCode.BadRequest, inactiveParent.StatusCode);
        Assert.Equal(
            "PLAN_ACCOUNT_PARENT_INACTIVE",
            (await inactiveParent.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var invalidRoot = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { name = "SEM CODIGO", type = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidRoot.StatusCode);

        using var invalidTypeRoot = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "8", name = "TIPO INVALIDO", type = 3 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidTypeRoot.StatusCode);

        using var missingName = await creator.PostAsJsonAsync(
            "/api/v1/plan-accounts",
            new { code = "8", name = "   ", type = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, missingName.StatusCode);
    }

    [Fact]
    public async Task UpdateValidatesInheritedTypeAndNotFound()
    {
        using var updater = CreateAuthorizedClient(PlanAccountEndpoint.UpdateTag);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/5006",
            new { name = "RECEITAS OPERACIONAIS", type = 1, status = 0 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var detail = await _repository.GetByIdAsync(1, 5006, CancellationToken.None);
        Assert.Equal("RECEITAS OPERACIONAIS", detail!.Name);
        Assert.Equal("debit", detail.Type);
        Assert.Equal(0, detail.Status);

        using var childTypeChange = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/5002",
            new { name = "CAIXA", type = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, childTypeChange.StatusCode);

        using var rootWithChildrenTypeChange = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/5001",
            new { name = "ATIVO", type = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, rootWithChildrenTypeChange.StatusCode);

        using var missing = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/999999",
            new { name = "NAO EXISTE" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var otherCompany = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/6001",
            new { name = "OUTRA" });
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);

        using var invalidStatus = await updater.PutAsJsonAsync(
            "/api/v1/plan-accounts/5001",
            new { name = "ATIVO", status = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
    }

    [Fact]
    public async Task DeleteRejectsChildrenAndAccountsInUse()
    {
        using var deleter = CreateAuthorizedClient(PlanAccountEndpoint.DeleteTag);

        using var hasChildren = await deleter.DeleteAsync("/api/v1/plan-accounts/5001");
        Assert.Equal(HttpStatusCode.Conflict, hasChildren.StatusCode);
        Assert.Equal(
            "PLAN_ACCOUNT_HAS_CHILDREN",
            (await hasChildren.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var inUse = await deleter.DeleteAsync("/api/v1/plan-accounts/5002");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Equal(
            "PLAN_ACCOUNT_IN_USE",
            (await inUse.Content.ReadFromJsonAsync<JsonElement>())
                .GetProperty("error").GetString());

        using var deleted = await deleter.DeleteAsync("/api/v1/plan-accounts/5006");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await _repository.GetByIdAsync(1, 5006, CancellationToken.None));

        using var missing = await deleter.DeleteAsync("/api/v1/plan-accounts/5006");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task MovementsReturnSubtreeTotalsAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(
            "/api/v1/plan-accounts/5001/movements?from=2026-12-01&to=2026-12-31");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, body.GetProperty("totalCount").GetInt64());
        Assert.Equal(1050m, body.GetProperty("totalDebit").GetDecimal());
        Assert.Equal(50m, body.GetProperty("totalCredit").GetDecimal());
        Assert.Equal(1000m, body.GetProperty("balance").GetDecimal());
        var items = body.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(
            ["ABERTURA", "DEPOSITO", "PAGAMENTO"],
            items.Select(item => item.GetProperty("description").GetString() ?? string.Empty)
                .ToArray());
        Assert.Equal("1.01", items[0].GetProperty("accountCode").GetString());
        Assert.Equal("debit", items[0].GetProperty("type").GetString());

        using var paged = await client.GetAsync(
            "/api/v1/plan-accounts/5001/movements?page=2&pageSize=2");
        var pagedBody = await paged.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, pagedBody.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, pagedBody.GetProperty("items").GetArrayLength());
        Assert.Equal(
            "PAGAMENTO",
            pagedBody.GetProperty("items")[0].GetProperty("description").GetString());

        using var filtered = await client.GetAsync(
            "/api/v1/plan-accounts/5002/movements?from=2026-12-02");
        var filteredBody = await filtered.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, filteredBody.GetProperty("totalCount").GetInt64());

        using var missing = await client.GetAsync("/api/v1/plan-accounts/999999/movements");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task RefreshBalanceRecalculatesSubtree()
    {
        using var refresher = CreateAuthorizedClient(PlanAccountEndpoint.RefreshBalanceTag);

        using var refreshed = await refresher.PostAsync(
            "/api/v1/plan-accounts/5001/refresh-balance",
            null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var body = await refreshed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(3, body.GetProperty("updatedAccounts").GetInt32());

        var parent = await _repository.GetByIdAsync(1, 5001, CancellationToken.None);
        var child = await _repository.GetByIdAsync(1, 5003, CancellationToken.None);
        Assert.Equal(1000m, parent!.Balance);
        Assert.Equal(750m, child!.Balance);

        using var missing = await refresher.PostAsync(
            "/api/v1/plan-accounts/999999/refresh-balance",
            null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("1", "1.02", "03")]
    [InlineData("1", "1.09", "10")]
    [InlineData("1", "1.02.01", "03")]
    [InlineData("1.01", "1.01.05", "06")]
    [InlineData("1", "1", "01")]
    [InlineData("1", null, "01")]
    public void NextChildSuffixFollowsLegacyIncrement(
        string parentCode,
        string? maxChildCode,
        string expectedSuffix)
    {
        Assert.Equal(expectedSuffix, MySqlPlanAccountRepository.NextChildSuffix(parentCode, maxChildCode));
    }

    [Theory]
    [InlineData("1", "1.02", "1.03")]
    [InlineData("1.01", null, "1.01.01")]
    [InlineData("2", "2.09", "2.10")]
    public void BuildChildCodeUsesParentPrefix(
        string parentCode,
        string? maxChildCode,
        string expectedCode)
    {
        Assert.Equal(expectedCode, MySqlPlanAccountRepository.BuildChildCode(parentCode, maxChildCode));
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("1.01", true)]
    [InlineData("1234.56.7", true)]
    [InlineData("", false)]
    [InlineData("1.", false)]
    [InlineData(".1", false)]
    [InlineData("1..2", false)]
    [InlineData("1A", false)]
    [InlineData("123456789012345678901", false)]
    public void CodeValidationAcceptsLegacyDigitDotFormat(string code, bool expected)
    {
        Assert.Equal(expected, MySqlPlanAccountRepository.IsValidCode(code));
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
