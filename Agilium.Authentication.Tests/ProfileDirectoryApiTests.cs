using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Profiles;
using Agilium.Manager.Application.Profiles;
using Agilium.Manager.Infrastructure.Profiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class ProfileDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;

    public ProfileDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        ((TestProfileDirectoryRepository)_factory.Services
            .GetRequiredService<IProfileDirectoryRepository>()).Reset();
    }

    [Fact]
    public async Task ProfileWritesRequireTheirOwnExactPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "Auditor" });
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var createForbidden = await viewer.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "Auditor" });
        using var renameForbidden = await viewer.PutAsJsonAsync(
            "/api/v1/profiles/2",
            new { description = "Auditor" });
        using var deleteForbidden = await viewer.DeleteAsync("/api/v1/profiles/2");
        using var permissionsForbidden = await viewer.PutAsJsonAsync(
            "/api/v1/profiles/2/permissions",
            new { areaIds = new[] { "10" } });

        Assert.Equal(HttpStatusCode.Forbidden, createForbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, renameForbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deleteForbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, permissionsForbidden.StatusCode);

        using var wrongTag = CreateAuthorizedClient("TAG:10050");
        using var wrongTagCreate = await wrongTag.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "Auditor" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagCreate.StatusCode);
    }

    [Fact]
    public async Task CreateProfileValidatesPayloadAndRejectsDuplicates()
    {
        using var creator = CreateAuthorizedClient(ProfileDirectoryEndpoint.CreateProfileTag);
        foreach (var payload in new object[]
                 {
                     new { description = (string?)null },
                     new { description = "   " },
                     new { description = new string('a', 51) }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/profiles", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "  Auditor  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("3", createdJson.RootElement.GetProperty("id").GetString());

        using var duplicate = await creator.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "auditor" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains(
            "PROFILE_DESCRIPTION_ALREADY_EXISTS",
            await duplicate.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var list = await viewer.GetAsync("/api/v1/profiles");
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(3, listJson.RootElement.GetArrayLength());
        Assert.Contains(
            listJson.RootElement.EnumerateArray(),
            item => item.GetProperty("description").GetString() == "Auditor");
    }

    [Fact]
    public async Task RenameProfileProtectsAdministratorAndRejectsDuplicates()
    {
        using var renamer = CreateAuthorizedClient(ProfileDirectoryEndpoint.RenameProfileTag);

        using var renamed = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/2",
            new { description = "Operador" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        using var renamedJson = JsonDocument.Parse(await renamed.Content.ReadAsStringAsync());
        Assert.Equal("2", renamedJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("Operador", renamedJson.RootElement.GetProperty("description").GetString());

        using var sameName = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/2",
            new { description = "Operador" });
        Assert.Equal(HttpStatusCode.OK, sameName.StatusCode);

        using var duplicate = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/2",
            new { description = "Manager" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        using var protectedById = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/1",
            new { description = "Outro" });
        Assert.Equal(HttpStatusCode.Conflict, protectedById.StatusCode);
        Assert.Contains(
            "PROFILE_PROTECTED",
            await protectedById.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var creator = CreateAuthorizedClient(ProfileDirectoryEndpoint.CreateProfileTag);
        using var administrator = await creator.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "Administrador" });
        Assert.Equal(HttpStatusCode.Created, administrator.StatusCode);

        using var protectedByName = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/3",
            new { description = "Outro" });
        Assert.Equal(HttpStatusCode.Conflict, protectedByName.StatusCode);

        using var missing = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/999",
            new { description = "Outro" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalid = await renamer.PutAsJsonAsync(
            "/api/v1/profiles/2",
            new { description = " " });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task DeleteProfileBlocksProtectedOrInUseAndRemovesUnusedProfiles()
    {
        using var deleter = CreateAuthorizedClient(ProfileDirectoryEndpoint.DeleteProfileTag);

        using var protectedProfile = await deleter.DeleteAsync("/api/v1/profiles/1");
        Assert.Equal(HttpStatusCode.Conflict, protectedProfile.StatusCode);
        Assert.Contains(
            "PROFILE_PROTECTED",
            await protectedProfile.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var inUse = await deleter.DeleteAsync("/api/v1/profiles/2");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "PROFILE_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var creator = CreateAuthorizedClient(ProfileDirectoryEndpoint.CreateProfileTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "Auditor" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var deleted = await deleter.DeleteAsync("/api/v1/profiles/3");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/profiles/3");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        using var invalid = await deleter.DeleteAsync("/api/v1/profiles/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ReplacePermissionsReplacesTheSetAndValidatesAreas()
    {
        using var editor = CreateAuthorizedClient(ProfileDirectoryEndpoint.EditPermissionsTag);

        using var replaced = await editor.PutAsJsonAsync(
            "/api/v1/profiles/2/permissions",
            new { areaIds = new[] { "10", "12", "12" } });
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        using var replacedJson = JsonDocument.Parse(await replaced.Content.ReadAsStringAsync());
        Assert.Equal("2", replacedJson.RootElement.GetProperty("profileId").GetString());
        Assert.Equal(2, replacedJson.RootElement.GetProperty("selectedCount").GetInt32());
        Assert.False(replacedJson.RootElement.GetProperty("allAreasSelected").GetBoolean());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var current = await viewer.GetAsync("/api/v1/profiles/2/permissions");
        using var currentJson = JsonDocument.Parse(await current.Content.ReadAsStringAsync());
        Assert.Contains(
            currentJson.RootElement.GetProperty("areas").EnumerateArray(),
            area => area.GetProperty("areaId").GetString() == "12"
                && area.GetProperty("selected").GetBoolean());
        Assert.False(
            currentJson.RootElement.GetProperty("areas").EnumerateArray()
                .Single(area => area.GetProperty("areaId").GetString() == "11")
                .GetProperty("selected").GetBoolean());

        using var unknownArea = await editor.PutAsJsonAsync(
            "/api/v1/profiles/2/permissions",
            new { areaIds = new[] { "10", "999" } });
        Assert.Equal(HttpStatusCode.BadRequest, unknownArea.StatusCode);
        Assert.Contains(
            "areaIds",
            await unknownArea.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        foreach (var payload in new object[]
                 {
                     new { areaIds = (string[]?)null },
                     new { areaIds = new[] { "abc" } },
                     new { areaIds = new[] { "0" } },
                     new { areaIds = new[] { "-1" } }
                 })
        {
            using var invalid = await editor.PutAsJsonAsync(
                "/api/v1/profiles/2/permissions",
                payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var missing = await editor.PutAsJsonAsync(
            "/api/v1/profiles/999/permissions",
            new { areaIds = new[] { "10" } });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await editor.PutAsJsonAsync(
            "/api/v1/profiles/abc/permissions",
            new { areaIds = new[] { "10" } });
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task ReplacePermissionsAlwaysGrantsEveryAreaToAdministrator()
    {
        using var editor = CreateAuthorizedClient(ProfileDirectoryEndpoint.EditPermissionsTag);
        using var response = await editor.PutAsJsonAsync(
            "/api/v1/profiles/1/permissions",
            new { areaIds = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(3, json.RootElement.GetProperty("selectedCount").GetInt32());
        Assert.True(json.RootElement.GetProperty("allAreasSelected").GetBoolean());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var current = await viewer.GetAsync("/api/v1/profiles/1/permissions");
        using var currentJson = JsonDocument.Parse(await current.Content.ReadAsStringAsync());
        Assert.All(
            currentJson.RootElement.GetProperty("areas").EnumerateArray(),
            area => Assert.True(area.GetProperty("selected").GetBoolean()));
    }

    [Fact]
    public void ProfileWriteStatementsAreParameterizedAndProtectedRuleMatchesLegacy()
    {
        string[] writeStatements =
        [
            MySqlProfileDirectoryRepository.InsertProfileSql,
            MySqlProfileDirectoryRepository.RenameProfileSql,
            MySqlProfileDirectoryRepository.DeleteProfilePermissionsSql,
            MySqlProfileDirectoryRepository.DeleteProfileSql,
            MySqlProfileDirectoryRepository.InsertPermissionSql,
            MySqlProfileDirectoryRepository.DescriptionExistsSql,
            MySqlProfileDirectoryRepository.DescriptionInUseSql,
            MySqlProfileDirectoryRepository.ProfileUserCountSql
        ];

        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var statement in writeStatements)
        {
            if (statement == MySqlProfileDirectoryRepository.ProfileUserCountSql)
            {
                continue;
            }

            Assert.DoesNotContain("ca_usuarios", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.StartsWith("INSERT INTO ca_perfis", MySqlProfileDirectoryRepository.InsertProfileSql, StringComparison.Ordinal);
        Assert.StartsWith("UPDATE ca_perfis SET descricao", MySqlProfileDirectoryRepository.RenameProfileSql, StringComparison.Ordinal);
        Assert.Contains("WHERE id_perfil = @profileId", MySqlProfileDirectoryRepository.DeleteProfileSql, StringComparison.Ordinal);
        Assert.Contains("WHERE id_perfil = @profileId", MySqlProfileDirectoryRepository.DeleteProfilePermissionsSql, StringComparison.Ordinal);
        Assert.Contains("VALUES (@profileId, @areaId)", MySqlProfileDirectoryRepository.InsertPermissionSql, StringComparison.Ordinal);
        Assert.Contains("FOR UPDATE", MySqlProfileDirectoryRepository.SelectProfileForUpdateSql, StringComparison.Ordinal);

        Assert.True(MySqlProfileDirectoryRepository.IsProtectedProfile(1, "Manager"));
        Assert.True(MySqlProfileDirectoryRepository.IsProtectedProfile(2, "Administrador"));
        Assert.True(MySqlProfileDirectoryRepository.IsProtectedProfile(2, " administrador "));
        Assert.False(MySqlProfileDirectoryRepository.IsProtectedProfile(2, "Operator"));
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
