using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.Application.Users;
using Agilium.Manager.Infrastructure.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class UserCompanyAccessApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;

    public UserCompanyAccessApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        ((TestUserCompanyAccessRepository)_factory.Services
            .GetRequiredService<IUserCompanyAccessRepository>()).Reset();
    }

    [Fact]
    public async Task CompanyAuthorizationRequiresItsOwnExactPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = new[] { "1" } });
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = new[] { "1" } });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var wrongTag = CreateAuthorizedClient("TAG:20430");
        using var wrongTagResponse = await wrongTag.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = new[] { "1" } });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagResponse.StatusCode);
    }

    [Fact]
    public async Task ReplaceCompaniesValidatesPayloadAndPersists()
    {
        using var authorizer = CreateAuthorizedClient("TAG:2043");

        using var updated = await authorizer.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = new[] { "2", "1", "1" } });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("9", updatedJson.RootElement.GetProperty("userId").GetString());
        Assert.Equal(2, updatedJson.RootElement.GetProperty("authorizedCount").GetInt32());
        Assert.False(updatedJson.RootElement.GetProperty("allCompaniesAuthorized").GetBoolean());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var access = await viewer.GetAsync("/api/v1/users/9/companies");
        using var accessJson = JsonDocument.Parse(await access.Content.ReadAsStringAsync());
        Assert.All(
            accessJson.RootElement.GetProperty("companies").EnumerateArray(),
            company => Assert.True(company.GetProperty("authorized").GetBoolean()));

        foreach (var payload in new object[]
                 {
                     new { companyIds = (string[]?)null },
                     new { companyIds = new[] { "abc" } },
                     new { companyIds = new[] { "0" } },
                     new { companyIds = new[] { "-1" } },
                     new { companyIds = Enumerable.Repeat("1", 5001).ToArray() }
                 })
        {
            using var invalid = await authorizer.PutAsJsonAsync(
                "/api/v1/users/9/companies",
                payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var unknownCompany = await authorizer.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = new[] { "1", "999" } });
        Assert.Equal(HttpStatusCode.BadRequest, unknownCompany.StatusCode);
        Assert.Contains(
            "companyIds",
            await unknownCompany.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var unknownUser = await authorizer.PutAsJsonAsync(
            "/api/v1/users/999/companies",
            new { companyIds = new[] { "1" } });
        Assert.Equal(HttpStatusCode.NotFound, unknownUser.StatusCode);

        foreach (var userId in new[] { "abc", "0", "-1" })
        {
            using var invalidUser = await authorizer.PutAsJsonAsync(
                "/api/v1/users/" + userId + "/companies",
                new { companyIds = new[] { "1" } });
            Assert.Equal(HttpStatusCode.BadRequest, invalidUser.StatusCode);
        }
    }

    [Fact]
    public async Task ReplaceCompaniesCanClearAllAuthorizations()
    {
        using var authorizer = CreateAuthorizedClient("TAG:2043");
        using var cleared = await authorizer.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        using var clearedJson = JsonDocument.Parse(await cleared.Content.ReadAsStringAsync());
        Assert.Equal(0, clearedJson.RootElement.GetProperty("authorizedCount").GetInt32());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var access = await viewer.GetAsync("/api/v1/users/9/companies");
        using var accessJson = JsonDocument.Parse(await access.Content.ReadAsStringAsync());
        Assert.All(
            accessJson.RootElement.GetProperty("companies").EnumerateArray(),
            company => Assert.False(company.GetProperty("authorized").GetBoolean()));
    }

    [Fact]
    public async Task AdministratorLoginAlwaysReceivesAllCompanies()
    {
        using var authorizer = CreateAuthorizedClient("TAG:2043");
        using var response = await authorizer.PutAsJsonAsync(
            "/api/v1/users/10/companies",
            new { companyIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, json.RootElement.GetProperty("authorizedCount").GetInt32());
        Assert.True(json.RootElement.GetProperty("allCompaniesAuthorized").GetBoolean());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var access = await viewer.GetAsync("/api/v1/users/10/companies");
        using var accessJson = JsonDocument.Parse(await access.Content.ReadAsStringAsync());
        Assert.All(
            accessJson.RootElement.GetProperty("companies").EnumerateArray(),
            company => Assert.True(company.GetProperty("authorized").GetBoolean()));
    }

    [Fact]
    public void CompanyAuthorizationStatementsAreParameterizedAndScoped()
    {
        string[] writeStatements =
        [
            MySqlUserCompanyAccessRepository.SelectUserForUpdateSql,
            MySqlUserCompanyAccessRepository.SelectAllCompanyIdsSql,
            MySqlUserCompanyAccessRepository.DeleteUserCompaniesSql,
            MySqlUserCompanyAccessRepository.InsertUserCompanySql,
            MySqlUserCompanyAccessRepository.CompanyCountSqlPrefix
        ];

        foreach (var statement in writeStatements)
        {
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CSC", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CLIENTSECRET", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("NUCNPJ", statement, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var parameterized in new[]
                 {
                     MySqlUserCompanyAccessRepository.SelectUserForUpdateSql,
                     MySqlUserCompanyAccessRepository.DeleteUserCompaniesSql,
                     MySqlUserCompanyAccessRepository.InsertUserCompanySql
                 })
        {
            Assert.Contains("@", parameterized, StringComparison.Ordinal);
        }

        Assert.StartsWith("DELETE FROM emp_auth", MySqlUserCompanyAccessRepository.DeleteUserCompaniesSql, StringComparison.Ordinal);
        Assert.Contains("WHERE IDUSUARIO = @userId", MySqlUserCompanyAccessRepository.DeleteUserCompaniesSql, StringComparison.Ordinal);
        Assert.Equal(
            "INSERT INTO emp_auth (IDUSUARIO, IDEMPRESA) VALUES (@userId, @companyId)",
            MySqlUserCompanyAccessRepository.InsertUserCompanySql);
        Assert.Contains("FOR UPDATE", MySqlUserCompanyAccessRepository.SelectUserForUpdateSql, StringComparison.Ordinal);

        Assert.True(MySqlUserCompanyAccessRepository.IsAdministratorLogin("ADMIN"));
        Assert.True(MySqlUserCompanyAccessRepository.IsAdministratorLogin(" admin "));
        Assert.False(MySqlUserCompanyAccessRepository.IsAdministratorLogin("gamma"));
        Assert.False(MySqlUserCompanyAccessRepository.IsAdministratorLogin(null));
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
