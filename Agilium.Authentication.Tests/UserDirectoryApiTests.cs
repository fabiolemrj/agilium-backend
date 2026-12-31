using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.About;
using Agilium.Manager.Application.Audit;
using Agilium.Manager.Application.Cash;
using Agilium.Manager.Application.Clients;
using Agilium.Manager.Application.Companies;
using Agilium.Manager.Application.Currencies;
using Agilium.Manager.Application.Employees;
using Agilium.Manager.Application.Finance;
using Agilium.Manager.Application.Help;
using Agilium.Manager.Application.Inventory;
using Agilium.Manager.Application.InventoryCounts;
using Agilium.Manager.Application.Losses;
using Agilium.Manager.Application.Pdvs;
using Agilium.Manager.Application.Products;
using Agilium.Manager.Application.Profiles;
using Agilium.Manager.Application.Purchases;
using Agilium.Manager.Application.Reports;
using Agilium.Manager.Application.Returns;
using Agilium.Manager.Application.Sales;
using Agilium.Manager.Application.Settings;
using Agilium.Manager.Application.Suppliers;
using Agilium.Manager.Application.Units;
using Agilium.Manager.Application.Users;
using Agilium.Manager.Application.Vouchers;
using Agilium.Manager.Infrastructure.Companies;
using Agilium.Manager.Infrastructure.Inventory;
using Agilium.Manager.Infrastructure.Products;
using Agilium.Manager.Infrastructure.Profiles;
using Agilium.Manager.Infrastructure.Returns;
using Agilium.Manager.Infrastructure.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class UserDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;

    public UserDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        ((TestUserDirectoryRepository)_factory.Services
            .GetRequiredService<IUserDirectoryRepository>()).Reset();
        ((TestUserCompanyAccessRepository)_factory.Services
            .GetRequiredService<IUserCompanyAccessRepository>()).Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorized()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/users");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("TAG:1001")]
    [InlineData("TAG:10110")]
    [InlineData("")]
    public async Task TokenWithoutExactViewPermissionIsForbidden(string permission)
    {
        using var client = CreateAuthorizedClient(permission);

        using var response = await client.GetAsync("/api/v1/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ViewPermissionReturnsOnlyMinimalProjectionAndPreservesInt64Id()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var item = json.RootElement.GetProperty("items")[0];
        Assert.Equal("9223372036854775807", item.GetProperty("userId").GetString());
        Assert.Equal(
            new[] { "userId", "displayName", "userName", "email", "profileName", "active", "profileId" },
            item.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Contains("\"profileName\":null", body, StringComparison.Ordinal);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("address", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("birthDate", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("photo", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchAndPagingReturnBoundedDeterministicResults()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(
            "/api/v1/users?search=alpha&page=2&pageSize=1");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("totalCount").GetInt64());
        Assert.Equal(2, root.GetProperty("page").GetInt32());
        Assert.Equal(1, root.GetProperty("pageSize").GetInt32());
        Assert.Equal("8", root.GetProperty("items")[0].GetProperty("userId").GetString());
    }

    [Fact]
    public async Task SearchMatchesApprovedEmailField()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users?search=needle");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(1, json.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "needle@example.test",
            json.RootElement.GetProperty("items")[0].GetProperty("email").GetString());
    }

    [Theory]
    [InlineData("?page=0&pageSize=20")]
    [InlineData("?page=1&pageSize=101")]
    [InlineData("?page=100001&pageSize=20")]
    [InlineData("?search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task InvalidOrUnboundedPagingIsRejected(string query)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public void ReadQueriesUseOnlyApprovedColumnsAndParameterizedSearch()
    {
        Assert.Contains("u.id_usuario", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("u.nome", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("u.usuario", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("u.email", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("p.descricao", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("u.ativo", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("LIKE @pattern", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("ORDER BY u.nome, u.id_usuario", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlUserDirectoryRepository.SelectPageSql);
        Assert.DoesNotContain("senha", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("endereco", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nascimento", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("foto", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("SELECT COUNT(*)", MySqlUserDirectoryRepository.CountSql, StringComparison.Ordinal);
        Assert.DoesNotContain("cpf", MySqlUserDirectoryRepository.CountSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senha", MySqlUserDirectoryRepository.CountSql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WriteStatementsUseParametersAndNeverTouchCredentialsOrPersonalData()
    {
        string[] writeStatements =
        [
            MySqlUserDirectoryRepository.UpdateSql,
            MySqlUserDirectoryRepository.SetActiveSql,
            MySqlUserDirectoryRepository.UserExistsSql,
            MySqlUserDirectoryRepository.ProfileExistsSql,
            MySqlUserDirectoryRepository.UserNameInUseSql
        ];

        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("password", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("endereco", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("nascimento", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("foto", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.StartsWith("UPDATE ca_usuarios SET", MySqlUserDirectoryRepository.UpdateSql, StringComparison.Ordinal);
        Assert.Contains("nome = @displayName", MySqlUserDirectoryRepository.UpdateSql);
        Assert.Contains("usuario = @userName", MySqlUserDirectoryRepository.UpdateSql);
        Assert.Contains("email = @email", MySqlUserDirectoryRepository.UpdateSql);
        Assert.Contains("id_perfil = @profileId", MySqlUserDirectoryRepository.UpdateSql);
        Assert.Equal(
            "UPDATE ca_usuarios SET ativo = @active WHERE id_usuario = @userId",
            MySqlUserDirectoryRepository.SetActiveSql);
    }

    [Fact]
    public void SearchPatternEscapesSqlLikeWildcardsAndUnknownActiveStatusIsInactive()
    {
        Assert.Equal(
            "%a\\%\\_\\\\b%",
            MySqlUserDirectoryRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlUserDirectoryRepository.BuildSearchPattern("  "));
        Assert.True(MySqlUserDirectoryRepository.IsActiveStatus("S"));
        Assert.True(MySqlUserDirectoryRepository.IsActiveStatus("s"));
        Assert.False(MySqlUserDirectoryRepository.IsActiveStatus("N"));
        Assert.False(MySqlUserDirectoryRepository.IsActiveStatus(null));
    }

    [Fact]
    public async Task DetailReturnsMinimalProjectionAndNotFoundForUnknownId()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/users/9");
        var body = await found.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("9", json.RootElement.GetProperty("userId").GetString());
        Assert.Equal("Gamma Person", json.RootElement.GetProperty("displayName").GetString());
        Assert.Equal(
            new[] { "userId", "displayName", "userName", "email", "profileName", "active", "profileId" },
            json.RootElement.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.DoesNotContain("address", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", body, StringComparison.OrdinalIgnoreCase);

        using var missing = await client.GetAsync("/api/v1/users/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("not-a-number")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task UpdateUserRequiresUpdatePermissionAndValidatesPayload(string userId)
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PutAsJsonAsync(
            "/api/v1/users/9",
            new { displayName = "X", userName = "x", email = (string?)null, profileId = "1" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var editor = CreateAuthorizedClient(UserDirectoryEndpoint.UpdateUserTag);
        foreach (var payload in new object[]
                 {
                     new { displayName = "", userName = "gamma", email = (string?)null, profileId = "1" },
                     new { displayName = new string('a', 51), userName = "gamma", email = (string?)null, profileId = "1" },
                     new { displayName = "Gamma", userName = "", email = (string?)null, profileId = "1" },
                     new { displayName = "Gamma", userName = new string('b', 21), email = (string?)null, profileId = "1" },
                     new { displayName = "Gamma", userName = "ga mma", email = (string?)null, profileId = "1" },
                     new { displayName = "Gamma", userName = "gamma", email = "sem-arroba", profileId = "1" },
                     new { displayName = "Gamma", userName = "gamma", email = (string?)null, profileId = "abc" },
                     new { displayName = "Gamma", userName = "gamma", email = (string?)null, profileId = "0" }
                 })
        {
            using var response = await editor.PutAsJsonAsync("/api/v1/users/9", payload);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        using var invalidId = await editor.PutAsJsonAsync(
            "/api/v1/users/" + userId,
            new { displayName = "Gamma", userName = "gamma", email = (string?)null, profileId = "1" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task UpdateUserPersistsChangesAndRejectsDuplicates()
    {
        using var editor = CreateAuthorizedClient(UserDirectoryEndpoint.UpdateUserTag);

        using var updated = await editor.PutAsJsonAsync(
            "/api/v1/users/9",
            new
            {
                displayName = "Gamma Updated",
                userName = "gamma2",
                email = "gamma2@example.test",
                profileId = "2"
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("9", updatedJson.RootElement.GetProperty("id").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var details = await viewer.GetAsync("/api/v1/users/9");
        using var detailsJson = JsonDocument.Parse(await details.Content.ReadAsStringAsync());
        var root = detailsJson.RootElement;
        Assert.Equal("Gamma Updated", root.GetProperty("displayName").GetString());
        Assert.Equal("gamma2", root.GetProperty("userName").GetString());
        Assert.Equal("gamma2@example.test", root.GetProperty("email").GetString());
        Assert.Equal("Operator", root.GetProperty("profileName").GetString());
        Assert.Equal("2", root.GetProperty("profileId").GetString());

        using var duplicate = await editor.PutAsJsonAsync(
            "/api/v1/users/9",
            new { displayName = "Gamma", userName = "alpha", email = (string?)null, profileId = "1" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains(
            "USER_NAME_ALREADY_EXISTS",
            await duplicate.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidProfile = await editor.PutAsJsonAsync(
            "/api/v1/users/9",
            new { displayName = "Gamma", userName = "gamma2", email = (string?)null, profileId = "999" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidProfile.StatusCode);

        using var missing = await editor.PutAsJsonAsync(
            "/api/v1/users/999",
            new { displayName = "Ghost", userName = "ghost", email = (string?)null, profileId = "1" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task DeactivateAndActivateUserUseTheirOwnTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PostAsync("/api/v1/users/9/deactivate", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var operatorClient = CreateAuthorizedClient(UserDirectoryEndpoint.SetUserActiveTag);
        using var deactivated = await operatorClient.PostAsync("/api/v1/users/9/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        using var deactivatedJson = JsonDocument.Parse(await deactivated.Content.ReadAsStringAsync());
        Assert.False(deactivatedJson.RootElement.GetProperty("active").GetBoolean());

        using var disabled = await viewer.GetAsync("/api/v1/users/9");
        using var disabledJson = JsonDocument.Parse(await disabled.Content.ReadAsStringAsync());
        Assert.False(disabledJson.RootElement.GetProperty("active").GetBoolean());

        using var reactivated = await operatorClient.PostAsync("/api/v1/users/9/activate", null);
        Assert.Equal(HttpStatusCode.OK, reactivated.StatusCode);
        using var reactivatedJson = JsonDocument.Parse(await reactivated.Content.ReadAsStringAsync());
        Assert.True(reactivatedJson.RootElement.GetProperty("active").GetBoolean());

        using var missing = await operatorClient.PostAsync("/api/v1/users/999/deactivate", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalid = await operatorClient.PostAsync("/api/v1/users/abc/activate", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Theory]
    [InlineData("not-a-number")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task DetailRejectsInvalidUserId(string userId)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users/" + userId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("?active=true", 2L, "9223372036854775807")]
    [InlineData("?active=false", 1L, "8")]
    public async Task ActiveFilterReturnsOnlyMatchingStatus(
        string query,
        long expectedTotal,
        string expectedFirstUserId)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users" + query);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(expectedTotal, json.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            expectedFirstUserId,
            json.RootElement.GetProperty("items")[0].GetProperty("userId").GetString());
    }

    [Fact]
    public async Task ProfileFilterReturnsOnlyMatchingProfile()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users?profileId=2");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(1, json.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("8", json.RootElement.GetProperty("items")[0].GetProperty("userId").GetString());
    }

    [Theory]
    [InlineData("?active=maybe")]
    [InlineData("?profileId=0")]
    [InlineData("?profileId=abc")]
    [InlineData("?profileId=-5")]
    public async Task InvalidFiltersAreRejected(string query)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DetailAndProfilesRequireViewPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var detailWithoutToken = await anonymous.GetAsync("/api/v1/users/9");
        Assert.Equal(HttpStatusCode.Unauthorized, detailWithoutToken.StatusCode);

        using var forbidden = CreateAuthorizedClient("TAG:1001");
        using var detailForbidden = await forbidden.GetAsync("/api/v1/users/9");
        Assert.Equal(HttpStatusCode.Forbidden, detailForbidden.StatusCode);

        using var profilesForbidden = await forbidden.GetAsync("/api/v1/profiles");
        Assert.Equal(HttpStatusCode.Forbidden, profilesForbidden.StatusCode);
    }

    [Fact]
    public async Task ProfilesReturnMinimalReadOnlyProjection()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/profiles");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetArrayLength());
        Assert.Equal("1", root[0].GetProperty("profileId").GetString());
        Assert.Equal("Manager", root[0].GetProperty("description").GetString());
        Assert.Equal(1, root[0].GetProperty("userCount").GetInt64());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("permission", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProfilePermissionsReturnHierarchyAndSelectionFlags()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/profiles/1/permissions");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("1", root.GetProperty("profileId").GetString());
        Assert.Equal("Manager", root.GetProperty("profileName").GetString());
        var areas = root.GetProperty("areas");
        Assert.Equal(3, areas.GetArrayLength());
        var first = areas[0];
        Assert.Equal("10", first.GetProperty("areaId").GetString());
        Assert.Equal("Cadastros", first.GetProperty("title").GetString());
        Assert.Equal(1, first.GetProperty("hierarchy").GetInt32());
        Assert.Equal(1, first.GetProperty("order").GetInt32());
        Assert.Equal(11, first.GetProperty("subItem").GetInt32());
        Assert.Equal(1000, first.GetProperty("tag").GetInt32());
        Assert.True(first.GetProperty("selected").GetBoolean());
        Assert.False(areas[2].GetProperty("selected").GetBoolean());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task ProfilePermissionsRejectInvalidProfileId(string profileId)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync($"/api/v1/profiles/{profileId}/permissions");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ProfilePermissionsReturnNotFoundForUnknownProfile()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/profiles/999/permissions");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ProfilePermissionsRequireViewPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.GetAsync("/api/v1/profiles/1/permissions");
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var forbidden = CreateAuthorizedClient("TAG:1001");
        using var withoutPermission = await forbidden.GetAsync("/api/v1/profiles/1/permissions");
        Assert.Equal(HttpStatusCode.Forbidden, withoutPermission.StatusCode);
    }

    [Fact]
    public async Task UserCompaniesReturnAuthorizedFlagsWithoutSensitiveColumns()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users/9/companies");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("9", root.GetProperty("userId").GetString());
        Assert.Equal("Gamma Person", root.GetProperty("displayName").GetString());
        var companies = root.GetProperty("companies");
        Assert.Equal(2, companies.GetArrayLength());
        Assert.Equal("1", companies[0].GetProperty("companyId").GetString());
        Assert.Equal("Main Company", companies[0].GetProperty("displayName").GetString());
        Assert.True(companies[0].GetProperty("authorized").GetBoolean());
        Assert.False(companies[1].GetProperty("authorized").GetBoolean());
        Assert.DoesNotContain("CSC", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CLIENTSECRET", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task UserCompaniesRejectInvalidUserId(string userId)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync($"/api/v1/users/{userId}/companies");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UserCompaniesReturnNotFoundForUnknownUser()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/users/999/companies");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UserCompaniesRequireViewPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.GetAsync("/api/v1/users/9/companies");
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var forbidden = CreateAuthorizedClient("TAG:1001");
        using var withoutPermission = await forbidden.GetAsync("/api/v1/users/9/companies");
        Assert.Equal(HttpStatusCode.Forbidden, withoutPermission.StatusCode);
    }

    [Fact]
    public async Task CompaniesListAuthorizedUserCounts()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/companies");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetArrayLength());
        Assert.Equal("1", root[0].GetProperty("companyId").GetString());
        Assert.Equal("Main Company", root[0].GetProperty("displayName").GetString());
        Assert.Equal(2, root[0].GetProperty("authorizedUserCount").GetInt64());
        Assert.DoesNotContain("CSC", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CLIENTSECRET", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NUCNPJ", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CompanyUsersReturnMinimalUserProjection()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/companies/1/users");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("1", root.GetProperty("companyId").GetString());
        Assert.Equal("Main Company", root.GetProperty("displayName").GetString());
        var users = root.GetProperty("users");
        Assert.Equal(1, users.GetArrayLength());
        Assert.Equal("9", users[0].GetProperty("userId").GetString());
        Assert.Equal("Gamma Person", users[0].GetProperty("displayName").GetString());
        Assert.Equal("gamma", users[0].GetProperty("userName").GetString());
        Assert.True(users[0].GetProperty("active").GetBoolean());
        Assert.Equal(
            new[] { "userId", "displayName", "userName", "active" },
            users[0].EnumerateObject().Select(property => property.Name).ToArray());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task CompanyUsersRejectInvalidCompanyId(string companyId)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync($"/api/v1/companies/{companyId}/users");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CompanyUsersReturnNotFoundForUnknownCompany()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/companies/999/users");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CompanyEndpointsRequireViewPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var listWithoutToken = await anonymous.GetAsync("/api/v1/companies");
        Assert.Equal(HttpStatusCode.Unauthorized, listWithoutToken.StatusCode);

        using var forbidden = CreateAuthorizedClient("TAG:1001");
        using var listForbidden = await forbidden.GetAsync("/api/v1/companies");
        Assert.Equal(HttpStatusCode.Forbidden, listForbidden.StatusCode);

        using var usersForbidden = await forbidden.GetAsync("/api/v1/companies/1/users");
        Assert.Equal(HttpStatusCode.Forbidden, usersForbidden.StatusCode);
    }

    [Fact]
    public void FilterAndProfileQueriesStayReadOnlyAndParameterized()
    {
        Assert.Contains("@active", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("@profileId", MySqlUserDirectoryRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("@active", MySqlUserDirectoryRepository.CountSql, StringComparison.Ordinal);
        Assert.Contains("@profileId", MySqlUserDirectoryRepository.CountSql, StringComparison.Ordinal);
        Assert.DoesNotContain("INSERT", MySqlUserDirectoryRepository.CountSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlUserDirectoryRepository.CountSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlUserDirectoryRepository.CountSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT u.id_usuario", MySqlUserDirectoryRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("WHERE u.id_usuario = @userId", MySqlUserDirectoryRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.DoesNotContain("senha", MySqlUserDirectoryRepository.SelectByIdSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", MySqlUserDirectoryRepository.SelectByIdSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlUserDirectoryRepository.SelectByIdSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT p.id_perfil", MySqlProfileDirectoryRepository.ListSql, StringComparison.Ordinal);
        Assert.Contains("GROUP BY p.id_perfil, p.descricao", MySqlProfileDirectoryRepository.ListSql, StringComparison.Ordinal);
        Assert.DoesNotContain("senha", MySqlProfileDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT", MySqlProfileDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlProfileDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlProfileDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT id_perfil", MySqlProfileDirectoryRepository.SelectProfileSql, StringComparison.Ordinal);
        Assert.Contains("@profileId", MySqlProfileDirectoryRepository.SelectProfileSql, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDATE", MySqlProfileDirectoryRepository.SelectProfileSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT a.id_area", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN ca_permissoes AS perm", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.Ordinal);
        Assert.Contains("perm.id_perfil = @profileId", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.Ordinal);
        Assert.DoesNotContain("senha", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlProfileDirectoryRepository.SelectPermissionsSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT id_usuario", MySqlUserCompanyAccessRepository.SelectUserSql, StringComparison.Ordinal);
        Assert.Contains("@userId", MySqlUserCompanyAccessRepository.SelectUserSql, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDATE", MySqlUserCompanyAccessRepository.SelectUserSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT e.IDEMPRESA, e.NMFANTASIA", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.Ordinal);
        Assert.Contains("FROM emp_auth", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.Ordinal);
        Assert.Contains("@userId", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.Ordinal);
        Assert.DoesNotContain("CSC", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CLIENTSECRET", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NUCNPJ", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("senha", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlUserCompanyAccessRepository.SelectCompaniesSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT e.IDEMPRESA, e.NMFANTASIA", MySqlCompanyDirectoryRepository.ListSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN emp_auth", MySqlCompanyDirectoryRepository.ListSql, StringComparison.Ordinal);
        Assert.Contains("GROUP BY e.IDEMPRESA, e.NMFANTASIA", MySqlCompanyDirectoryRepository.ListSql, StringComparison.Ordinal);
        Assert.DoesNotContain("CSC", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CLIENTSECRET", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NUCNPJ", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlCompanyDirectoryRepository.ListSql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT IDEMPRESA, NMFANTASIA", MySqlCompanyDirectoryRepository.SelectCompanySql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlCompanyDirectoryRepository.SelectCompanySql, StringComparison.Ordinal);
        Assert.DoesNotContain("UPDATE", MySqlCompanyDirectoryRepository.SelectCompanySql, StringComparison.OrdinalIgnoreCase);

        Assert.StartsWith("SELECT u.id_usuario, u.nome, u.usuario, u.ativo", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN ca_usuarios", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.Ordinal);
        Assert.Contains("@companyId", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.Ordinal);
        Assert.DoesNotContain("senha", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("INSERT", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UPDATE", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DELETE", MySqlCompanyDirectoryRepository.SelectUsersSql, StringComparison.OrdinalIgnoreCase);
    }

    private HttpClient CreateAuthorizedClient(string permission)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission));
        return client;
    }

    private static string CreateToken(string permission)
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, "test-subject"),
            new Claim("permission", permission)
        };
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

public sealed class UserDirectoryApiFactory : WebApplicationFactory<Program>
{
    public const string TestSigningKey = "unit-test-only-key-with-at-least-32-bytes";
    public const string TestIssuer = "https://test.invalid";
    public const string TestAudience = "agilium-manager-tests";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = TestSigningKey,
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUserDirectoryRepository>();
            services.AddSingleton<IUserDirectoryRepository, TestUserDirectoryRepository>();
            services.RemoveAll<IProfileDirectoryRepository>();
            services.AddSingleton<IProfileDirectoryRepository, TestProfileDirectoryRepository>();
            services.RemoveAll<IUserCompanyAccessRepository>();
            services.AddSingleton<IUserCompanyAccessRepository, TestUserCompanyAccessRepository>();
            services.RemoveAll<ICompanyDirectoryRepository>();
            services.AddSingleton<ICompanyDirectoryRepository, TestCompanyDirectoryRepository>();
            services.RemoveAll<ICompanyRepository>();
            services.AddSingleton<ICompanyRepository, TestCompanyRepository>();
            services.RemoveAll<IFinanceRepository>();
            services.AddSingleton<IFinanceRepository, TestFinanceRepository>();
            services.RemoveAll<IFinancialCategoryRepository>();
            services.AddSingleton<IFinancialCategoryRepository, TestFinancialCategoryRepository>();
            services.RemoveAll<IPlanAccountRepository>();
            services.AddSingleton<IPlanAccountRepository, TestPlanAccountRepository>();
            services.RemoveAll<ICashRepository>();
            services.AddSingleton<ICashRepository, TestCashRepository>();
            services.RemoveAll<IProductRepository>();
            services.AddSingleton<IProductRepository, TestProductRepository>();
            services.RemoveAll<IClientRepository>();
            services.AddSingleton<IClientRepository, TestClientRepository>();
            services.RemoveAll<ISupplierRepository>();
            services.AddSingleton<ISupplierRepository, TestSupplierRepository>();
            services.RemoveAll<IUnitRepository>();
            services.AddSingleton<IUnitRepository, TestUnitRepository>();
            services.RemoveAll<IInventoryRepository>();
            services.AddSingleton<IInventoryRepository, TestInventoryRepository>();
            services.RemoveAll<IInventoryCountRepository>();
            services.AddSingleton<IInventoryCountRepository, TestInventoryCountRepository>();
            services.RemoveAll<ILossRepository>();
            services.AddSingleton<ILossRepository, TestLossRepository>();
            services.RemoveAll<IVoucherRepository>();
            services.AddSingleton<IVoucherRepository, TestVoucherRepository>();
            services.RemoveAll<ISalesReportRepository>();
            services.AddSingleton<ISalesReportRepository, TestSalesReportRepository>();
            services.RemoveAll<IStockPositionRepository>();
            services.AddSingleton<IStockPositionRepository, TestStockPositionRepository>();
            services.RemoveAll<ICashDifferenceRepository>();
            services.AddSingleton<ICashDifferenceRepository, TestCashDifferenceRepository>();
            services.RemoveAll<ISaleRepository>();
            services.AddSingleton<ISaleRepository, TestSaleRepository>();
            services.RemoveAll<IReturnRepository>();
            services.AddSingleton<IReturnRepository, TestReturnRepository>();
            services.RemoveAll<IReturnReasonRepository>();
            services.AddSingleton<IReturnReasonRepository, TestReturnReasonRepository>();
            services.RemoveAll<IPdvRepository>();
            services.AddSingleton<IPdvRepository, TestPdvRepository>();
            services.RemoveAll<IManagerSettingsRepository>();
            services.AddSingleton<IManagerSettingsRepository, TestManagerSettingsRepository>();
            services.RemoveAll<ICurrencyRepository>();
            services.AddSingleton<ICurrencyRepository, TestCurrencyRepository>();
            services.RemoveAll<IEmployeeRepository>();
            services.AddSingleton<IEmployeeRepository, TestEmployeeRepository>();
            services.RemoveAll<IPurchaseRepository>();
            services.AddSingleton<IPurchaseRepository, TestPurchaseRepository>();
            services.RemoveAll<IProductClassificationRepository>();
            services.AddSingleton<IProductClassificationRepository, TestProductClassificationRepository>();
            services.RemoveAll<IAuditLogRepository>();
            services.AddSingleton<IAuditLogRepository, TestAuditLogRepository>();
            services.RemoveAll<IAuditLogWriter>();
            services.AddSingleton<IAuditLogWriter, TestAuditLogWriter>();
            services.RemoveAll<IHelpRepository>();
            services.AddSingleton<IHelpRepository, TestHelpRepository>();
            services.RemoveAll<IAboutRepository>();
            services.AddSingleton<IAboutRepository, TestAboutRepository>();
        });
    }
}

internal sealed class TestUserDirectoryRepository : IUserDirectoryRepository
{
    private sealed record Row(UserDirectoryEntry Entry, long? ProfileId);

    private static readonly Dictionary<long, string> ProfileNames = new()
    {
        [1] = "Manager",
        [2] = "Operator"
    };

    private readonly List<Row> _rows = [];
    private readonly Lock _gate = new();

    public TestUserDirectoryRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _rows.AddRange(
            [
                new(new("9223372036854775807", "Alpha Person", "alpha", "alpha@example.test", null, true, null), null),
                new(new("8", "Second Alpha", "alphabet", "second@example.test", "Operator", false, "2"), 2),
                new(new("9", "Gamma Person", "gamma", "needle@example.test", "Manager", true, "1"), 1)
            ]);
        }
    }

    public Task<UserDirectoryPage> GetPageAsync(
        UserDirectoryQuery query,
        CancellationToken cancellationToken)
    {
        Row[] snapshot;
        lock (_gate)
        {
            snapshot = [.. _rows];
        }

        IEnumerable<Row> filtered = snapshot;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            filtered = filtered.Where(row =>
                row.Entry.DisplayName.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                || row.Entry.UserName.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                || (row.Entry.Email?.Contains(query.Search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (query.Active is bool active)
        {
            filtered = filtered.Where(row => row.Entry.Active == active);
        }

        if (query.ProfileId is long profileId)
        {
            filtered = filtered.Where(row => row.ProfileId == profileId);
        }

        var ordered = filtered
            .OrderBy(row => row.Entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => long.Parse(row.Entry.UserId, CultureInfo.InvariantCulture))
            .ToArray();
        var items = ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(row => row.Entry)
            .ToArray();

        return Task.FromResult(new UserDirectoryPage(
            items,
            query.Page,
            query.PageSize,
            ordered.LongLength));
    }

    public Task<UserDirectoryEntry?> GetByIdAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var match = _rows.FirstOrDefault(row =>
                long.Parse(row.Entry.UserId, CultureInfo.InvariantCulture) == userId);
            return Task.FromResult(match?.Entry);
        }
    }

    public Task<UserWriteResult> UpdateAsync(
        long userId,
        UserUpdateInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var index = _rows.FindIndex(row =>
                long.Parse(row.Entry.UserId, CultureInfo.InvariantCulture) == userId);
            if (index < 0)
            {
                return Task.FromResult(new UserWriteResult(UserWriteOutcome.NotFound, null));
            }

            if (!ProfileNames.TryGetValue(input.ProfileId, out var profileName))
            {
                return Task.FromResult(new UserWriteResult(UserWriteOutcome.InvalidProfile, null));
            }

            var duplicate = _rows.Any(row =>
                long.Parse(row.Entry.UserId, CultureInfo.InvariantCulture) != userId
                && string.Equals(row.Entry.UserName, input.UserName, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                return Task.FromResult(
                    new UserWriteResult(UserWriteOutcome.DuplicateUserName, null));
            }

            var current = _rows[index].Entry;
            var updated = current with
            {
                DisplayName = input.DisplayName,
                UserName = input.UserName,
                Email = input.Email,
                ProfileName = profileName,
                ProfileId = input.ProfileId.ToString(CultureInfo.InvariantCulture)
            };
            _rows[index] = new Row(updated, input.ProfileId);
            return Task.FromResult(new UserWriteResult(
                UserWriteOutcome.Success,
                current.UserId));
        }
    }

    public Task<UserWriteResult> SetActiveAsync(
        long userId,
        bool active,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var index = _rows.FindIndex(row =>
                long.Parse(row.Entry.UserId, CultureInfo.InvariantCulture) == userId);
            if (index < 0)
            {
                return Task.FromResult(new UserWriteResult(UserWriteOutcome.NotFound, null));
            }

            var current = _rows[index].Entry;
            _rows[index] = _rows[index] with { Entry = current with { Active = active } };
            return Task.FromResult(new UserWriteResult(
                UserWriteOutcome.Success,
                current.UserId,
                active));
        }
    }
}

internal sealed class TestProfileDirectoryRepository : IProfileDirectoryRepository
{
    private sealed record ProfileRow(long Id, string Description);

    private sealed record AreaRow(
        long Id,
        string Title,
        int Hierarchy,
        int Order,
        int SubItem,
        int Tag);

    private static readonly AreaRow[] Areas =
    [
        new(10, "Cadastros", 1, 1, 11, 1000),
        new(11, "Usuarios", 11, 1, 0, 1011),
        new(12, "Perfis", 11, 2, 0, 1007)
    ];

    private readonly List<ProfileRow> _profiles = [];
    private readonly Dictionary<long, HashSet<long>> _permissions = [];
    private readonly Dictionary<long, long> _userCounts = [];
    private readonly Lock _gate = new();
    private long _nextId = 3;

    public TestProfileDirectoryRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _profiles.Clear();
            _profiles.AddRange(
            [
                new ProfileRow(1, "Manager"),
                new ProfileRow(2, "Operator")
            ]);
            _permissions.Clear();
            _permissions[1] = [10, 11];
            _permissions[2] = [10];
            _userCounts.Clear();
            _userCounts[1] = 1;
            _userCounts[2] = 1;
            _nextId = 3;
        }
    }

    public Task<IReadOnlyList<ProfileSummary>> ListAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IReadOnlyList<ProfileSummary> profiles = _profiles
                .OrderBy(profile => profile.Description, StringComparer.Ordinal)
                .ThenBy(profile => profile.Id)
                .Select(profile => new ProfileSummary(
                    profile.Id.ToString(CultureInfo.InvariantCulture),
                    profile.Description,
                    _userCounts.GetValueOrDefault(profile.Id)))
                .ToArray();
            return Task.FromResult(profiles);
        }
    }

    public Task<ProfilePermissions?> GetPermissionsAsync(
        long profileId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var profile = _profiles.FirstOrDefault(row => row.Id == profileId);
            if (profile is null)
            {
                return Task.FromResult<ProfilePermissions?>(null);
            }

            var selected = _permissions.GetValueOrDefault(profileId) ?? [];
            var areas = Areas
                .OrderBy(area => area.Hierarchy)
                .ThenBy(area => area.Order)
                .ThenBy(area => area.Id)
                .Select(area => new PermissionArea(
                    area.Id.ToString(CultureInfo.InvariantCulture),
                    area.Title,
                    area.Hierarchy,
                    area.Order,
                    area.SubItem,
                    area.Tag,
                    selected.Contains(area.Id)))
                .ToArray();
            ProfilePermissions permissions = new(
                profile.Id.ToString(CultureInfo.InvariantCulture),
                profile.Description,
                areas);
            return Task.FromResult<ProfilePermissions?>(permissions);
        }
    }

    public Task<ProfileWriteResult> CreateAsync(
        string description,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_profiles.Any(profile =>
                    string.Equals(
                        profile.Description,
                        description,
                        StringComparison.OrdinalIgnoreCase)))
            {
                return Task.FromResult(
                    new ProfileWriteResult(ProfileWriteOutcome.DuplicateDescription));
            }

            var row = new ProfileRow(_nextId++, description);
            _profiles.Add(row);
            _permissions[row.Id] = [];
            return Task.FromResult(new ProfileWriteResult(
                ProfileWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProfileWriteResult> RenameAsync(
        long profileId,
        string description,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var index = _profiles.FindIndex(row => row.Id == profileId);
            if (index < 0)
            {
                return Task.FromResult(new ProfileWriteResult(ProfileWriteOutcome.NotFound));
            }

            if (IsProtected(_profiles[index]))
            {
                return Task.FromResult(
                    new ProfileWriteResult(ProfileWriteOutcome.ProtectedProfile));
            }

            if (_profiles.Any(row =>
                    row.Id != profileId
                    && string.Equals(
                        row.Description,
                        description,
                        StringComparison.OrdinalIgnoreCase)))
            {
                return Task.FromResult(
                    new ProfileWriteResult(ProfileWriteOutcome.DuplicateDescription));
            }

            _profiles[index] = _profiles[index] with { Description = description };
            return Task.FromResult(new ProfileWriteResult(
                ProfileWriteOutcome.Success,
                profileId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProfileWriteResult> DeleteAsync(
        long profileId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _profiles.FirstOrDefault(profile => profile.Id == profileId);
            if (row is null)
            {
                return Task.FromResult(new ProfileWriteResult(ProfileWriteOutcome.NotFound));
            }

            if (IsProtected(row))
            {
                return Task.FromResult(
                    new ProfileWriteResult(ProfileWriteOutcome.ProtectedProfile));
            }

            if (_userCounts.GetValueOrDefault(profileId) > 0)
            {
                return Task.FromResult(new ProfileWriteResult(ProfileWriteOutcome.InUse));
            }

            _profiles.Remove(row);
            _permissions.Remove(profileId);
            return Task.FromResult(new ProfileWriteResult(
                ProfileWriteOutcome.Success,
                profileId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProfileWriteResult> ReplacePermissionsAsync(
        long profileId,
        IReadOnlyCollection<long> areaIds,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _profiles.FirstOrDefault(profile => profile.Id == profileId);
            if (row is null)
            {
                return Task.FromResult(new ProfileWriteResult(ProfileWriteOutcome.NotFound));
            }

            if (IsProtected(row))
            {
                var allAreas = Areas.Select(area => area.Id).ToHashSet();
                _permissions[profileId] = allAreas;
                return Task.FromResult(new ProfileWriteResult(
                    ProfileWriteOutcome.Success,
                    profileId.ToString(CultureInfo.InvariantCulture),
                    allAreas.Count,
                    true));
            }

            var knownAreas = Areas.Select(area => area.Id).ToHashSet();
            var distinctIds = areaIds.Distinct().ToArray();
            if (distinctIds.Any(id => !knownAreas.Contains(id)))
            {
                return Task.FromResult(
                    new ProfileWriteResult(ProfileWriteOutcome.InvalidAreas));
            }

            _permissions[profileId] = distinctIds.ToHashSet();
            return Task.FromResult(new ProfileWriteResult(
                ProfileWriteOutcome.Success,
                profileId.ToString(CultureInfo.InvariantCulture),
                distinctIds.Length,
                false));
        }
    }

    private static bool IsProtected(ProfileRow row) =>
        MySqlProfileDirectoryRepository.IsProtectedProfile(row.Id, row.Description);
}

internal sealed class TestUserCompanyAccessRepository : IUserCompanyAccessRepository
{
    private sealed record CompanyRow(long Id, string Name);

    private static readonly CompanyRow[] Companies =
    [
        new(1, "Main Company"),
        new(2, "Other Company")
    ];

    private readonly Dictionary<long, string> _users = [];
    private readonly Dictionary<long, HashSet<long>> _authorized = [];
    private readonly Lock _gate = new();

    public TestUserCompanyAccessRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _users.Clear();
            _users[9] = "gamma";
            _users[10] = "ADMIN";
            _authorized.Clear();
            _authorized[9] = [1];
            _authorized[10] = [];
        }
    }

    public Task<UserCompanyAccess?> GetAsync(long userId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_users.ContainsKey(userId))
            {
                return Task.FromResult<UserCompanyAccess?>(null);
            }

            var authorized = _authorized.GetValueOrDefault(userId) ?? [];
            var companies = Companies
                .OrderBy(company => company.Name, StringComparer.Ordinal)
                .ThenBy(company => company.Id)
                .Select(company => new CompanyAccessEntry(
                    company.Id.ToString(CultureInfo.InvariantCulture),
                    company.Name,
                    authorized.Contains(company.Id)))
                .ToArray();
            UserCompanyAccess access = new(
                userId.ToString(CultureInfo.InvariantCulture),
                userId == 9 ? "Gamma Person" : "Admin User",
                companies);
            return Task.FromResult<UserCompanyAccess?>(access);
        }
    }

    public Task<UserCompanyWriteResult> ReplaceCompaniesAsync(
        long userId,
        IReadOnlyCollection<long> companyIds,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_users.TryGetValue(userId, out var userName))
            {
                return Task.FromResult(
                    new UserCompanyWriteResult(UserCompanyWriteOutcome.NotFound));
            }

            var allCompanies = MySqlUserCompanyAccessRepository.IsAdministratorLogin(userName);
            if (allCompanies)
            {
                var allIds = Companies.Select(company => company.Id).ToHashSet();
                _authorized[userId] = allIds;
                return Task.FromResult(new UserCompanyWriteResult(
                    UserCompanyWriteOutcome.Success,
                    userId.ToString(CultureInfo.InvariantCulture),
                    allIds.Count,
                    true));
            }

            var knownIds = Companies.Select(company => company.Id).ToHashSet();
            var distinctIds = companyIds.Distinct().ToArray();
            if (distinctIds.Any(id => !knownIds.Contains(id)))
            {
                return Task.FromResult(
                    new UserCompanyWriteResult(UserCompanyWriteOutcome.InvalidCompanies));
            }

            _authorized[userId] = distinctIds.ToHashSet();
            return Task.FromResult(new UserCompanyWriteResult(
                UserCompanyWriteOutcome.Success,
                userId.ToString(CultureInfo.InvariantCulture),
                distinctIds.Length,
                false));
        }
    }
}

internal sealed class TestCompanyDirectoryRepository : ICompanyDirectoryRepository
{
    public Task<IReadOnlyList<CompanySummary>> ListAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<CompanySummary> companies =
        [
            new("1", "Main Company", 2),
            new("2", "Other Company", 0)
        ];
        return Task.FromResult(companies);
    }

    public Task<CompanyUsers?> GetUsersAsync(long companyId, CancellationToken cancellationToken)
    {
        if (companyId != 1)
        {
            return Task.FromResult<CompanyUsers?>(null);
        }

        CompanyUsers company = new(
            "1",
            "Main Company",
            [
                new CompanyUserEntry("9", "Gamma Person", "gamma", true)
            ]);
        return Task.FromResult<CompanyUsers?>(company);
    }
}
