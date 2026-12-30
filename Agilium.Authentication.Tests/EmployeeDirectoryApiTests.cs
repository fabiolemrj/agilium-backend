using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Employees;
using Agilium.Manager.Application.Employees;
using Agilium.Manager.Infrastructure.Employees;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class EmployeeDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestEmployeeRepository _repository;

    public EmployeeDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestEmployeeRepository)_factory.Services
            .GetRequiredService<IEmployeeRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryEmployeeEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/employees");
        using var lookups = await client.GetAsync("/api/v1/employees/lookups");
        using var detail = await client.GetAsync("/api/v1/employees/6201");
        using var create = await client.PostAsJsonAsync("/api/v1/employees", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/employees/6201", new { });
        using var delete = await client.DeleteAsync("/api/v1/employees/6202");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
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
            "/api/v1/employees",
            new { name = "Novo" });
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/employees/6201",
            new { name = "Ana Maria" });
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/employees/6202");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(EmployeeEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/employees",
            new { name = "Novo" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("6300", createdBody.GetProperty("id").GetString());

        using var updater = CreateAuthorizedClient(EmployeeEndpoint.UpdateTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/employees/6201",
            new { name = "Ana Maria" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(EmployeeEndpoint.DeleteTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/employees/6202");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(EmployeeEndpoint.UpdateTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/employees/6201",
            new { name = "Ana Maria 2" });
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListsOnlyCompanyEmployeesOrderedByCodeWithUserProfileAndCompany()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/employees");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var items = body.GetProperty("items").EnumerateArray().ToArray();

        Assert.Equal(
            ["000001", "000002"],
            items.Select(item => item.GetProperty("code").GetString() ?? string.Empty).ToArray());
        Assert.Equal(2, body.GetProperty("totalCount").GetInt64());

        var first = items[0];
        Assert.Equal("6201", first.GetProperty("employeeId").GetString());
        Assert.Equal("Ana", first.GetProperty("name").GetString());
        Assert.Equal(1, first.GetProperty("status").GetInt32());
        Assert.Equal(1, first.GetProperty("shift").GetInt32());
        Assert.Equal("12345678901", first.GetProperty("document").GetString());
        Assert.Equal("ana", first.GetProperty("userName").GetString());
        Assert.Equal("Operador", first.GetProperty("profileName").GetString());
        Assert.Equal("Empresa Teste", first.GetProperty("companyName").GetString());

        var second = items[1];
        Assert.Equal("RFID-2", second.GetProperty("rfidCode").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("userName").ValueKind);
    }

    [Fact]
    public async Task FiltersBySearchStatusAndRejectsInvalidQueryParameters()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var byName = await client.GetAsync("/api/v1/employees?search=bruno");
        var nameBody = await byName.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, nameBody.GetProperty("totalCount").GetInt64());
        Assert.Equal("Bruno", nameBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var byRfid = await client.GetAsync("/api/v1/employees?search=rfid-2");
        var rfidBody = await byRfid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "Bruno",
            rfidBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var inactive = await client.GetAsync("/api/v1/employees?status=0");
        var inactiveBody = await inactive.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["Bruno"],
            inactiveBody.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("name").GetString() ?? string.Empty)
                .ToArray());

        using var secondPage = await client.GetAsync("/api/v1/employees?page=2&pageSize=1");
        var pageBody = await secondPage.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, pageBody.GetProperty("totalCount").GetInt64());
        Assert.Equal("Bruno", pageBody.GetProperty("items")[0].GetProperty("name").GetString());

        using var invalidStatus = await client.GetAsync("/api/v1/employees?status=2");
        using var invalidPage = await client.GetAsync("/api/v1/employees?page=0");
        using var invalidPageSize = await client.GetAsync("/api/v1/employees?pageSize=500");
        using var longSearch = await client.GetAsync(
            $"/api/v1/employees?search={new string('a', 101)}");
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPageSize.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, longSearch.StatusCode);
    }

    [Fact]
    public async Task ReturnsDetailWithAddressAndUserLinkAndNotFound()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/employees/6201");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Ana", body.GetProperty("name").GetString());
        Assert.Equal(0, body.GetProperty("nightShift").GetInt32());
        Assert.Equal(1, body.GetProperty("role").GetInt32());
        Assert.Equal("RG1", body.GetProperty("rg").GetString());
        Assert.Equal("2024-01-10", body.GetProperty("hiredAt").GetString());
        Assert.Equal("901", body.GetProperty("userId").GetString());
        Assert.Equal("ana", body.GetProperty("userName").GetString());
        Assert.Equal("Operador", body.GetProperty("profileName").GetString());
        var address = body.GetProperty("address");
        Assert.Equal("Rua A", address.GetProperty("street").GetString());
        Assert.Equal("São Paulo", address.GetProperty("city").GetString());
        Assert.Equal("SP", address.GetProperty("state").GetString());

        using var withoutAddress = await client.GetAsync("/api/v1/employees/6202");
        var withoutBody = await withoutAddress.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("2024-05-01", withoutBody.GetProperty("dismissedAt").GetString());
        Assert.Equal(JsonValueKind.Null, withoutBody.GetProperty("address").ValueKind);
        Assert.Equal(JsonValueKind.Null, withoutBody.GetProperty("userId").ValueKind);

        using var otherCompany = await client.GetAsync("/api/v1/employees/6203");
        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Contains(
            "EMPLOYEE_NOT_FOUND",
            await otherCompany.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalidId = await client.GetAsync("/api/v1/employees/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task LookupsReturnTheUsersNotLinkedToAnotherEmployee()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/employees/lookups");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["carla", "diego"],
            body.GetProperty("users").EnumerateArray()
                .Select(item => item.GetProperty("userName").GetString() ?? string.Empty)
                .ToArray());

        using var editing = await client.GetAsync("/api/v1/employees/lookups?employeeId=6201");
        var editingBody = await editing.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            ["ana", "carla", "diego"],
            editingBody.GetProperty("users").EnumerateArray()
                .Select(item => item.GetProperty("userName").GetString() ?? string.Empty)
                .ToArray());

        using var invalidId = await client.GetAsync("/api/v1/employees/lookups?employeeId=abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
    }

    [Fact]
    public async Task ValidatesFieldsOnCreate()
    {
        using var client = CreateAuthorizedClient(EmployeeEndpoint.CreateTag);

        async Task AssertFieldError(object payload, string field)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/employees", payload);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(
                field,
                await response.Content.ReadAsStringAsync(),
                StringComparison.Ordinal);
        }

        await AssertFieldError(new { name = "   " }, "name");
        await AssertFieldError(new { name = "Novo", code = "AB" }, "code");
        await AssertFieldError(new { name = "Novo", shift = 3 }, "shift");
        await AssertFieldError(new { name = "Novo", nightShift = 2 }, "nightShift");
        await AssertFieldError(new { name = "Novo", role = 3 }, "role");
        await AssertFieldError(new { name = "Novo", cpf = new string('1', 16) }, "cpf");
        await AssertFieldError(new { name = "Novo", rg = new string('r', 21) }, "rg");
        await AssertFieldError(new { name = "Novo", rfidCode = new string('f', 51) }, "rfidCode");
        await AssertFieldError(
            new { name = "Novo", hiredAt = "2024-06-01", dismissedAt = "2024-05-01" },
            "dismissedAt");
        await AssertFieldError(new { name = "Novo", userId = "abc" }, "userId");
        await AssertFieldError(
            new { name = "Novo", address = new { street = "   " } },
            "address.street");
        await AssertFieldError(
            new { name = "Novo", address = new { street = new string('r', 91) } },
            "address.street");
        await AssertFieldError(
            new { name = "Novo", address = new { street = "Rua A", ibge = -1 } },
            "address.ibge");

        using var unknownUser = await client.PostAsJsonAsync(
            "/api/v1/employees",
            new { name = "Novo", userId = "999" });
        Assert.Equal(HttpStatusCode.BadRequest, unknownUser.StatusCode);
        Assert.Contains(
            "userId",
            await unknownUser.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreatesEmployeeWithGeneratedCodeAddressAndDefaults()
    {
        using var client = CreateAuthorizedClient(EmployeeEndpoint.CreateTag);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/employees",
            new
            {
                name = "  Carla  ",
                address = new { street = "Rua B", number = "20", city = "Campinas", state = "SP" }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("6300", body.GetProperty("id").GetString());

        var stored = await _repository.GetByIdAsync(1, 6300, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal("000003", stored!.Code);
        Assert.Equal("Carla", stored.Name);
        Assert.Equal(1, stored.Status);
        Assert.Equal(1, stored.Shift);
        Assert.Equal(0, stored.NightShift);
        Assert.Equal(1, stored.Role);
        Assert.Null(stored.Cpf);
        Assert.Null(stored.UserId);
        Assert.NotNull(stored.Address);
        Assert.Equal("Rua B", stored.Address!.Street);
        Assert.Equal("Campinas", stored.Address.City);
    }

    [Fact]
    public async Task CreatesEmployeeWithExplicitCodeAndUserAndRejectsConflicts()
    {
        using var client = CreateAuthorizedClient(EmployeeEndpoint.CreateTag);

        using var created = await client.PostAsJsonAsync(
            "/api/v1/employees",
            new
            {
                name = "Diego",
                code = "000009",
                userId = "903",
                cpf = "123",
                rg = "RG-9",
                hiredAt = "2024-02-01",
                rfidCode = "RFID-9",
                shift = 2,
                nightShift = 1,
                role = 2
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var stored = await _repository.GetByIdAsync(1, 6300, CancellationToken.None);
        Assert.Equal("000009", stored!.Code);
        Assert.Equal("903", stored.UserId);
        Assert.Equal("carla", stored.UserName);
        Assert.Equal(2, stored.Shift);
        Assert.Equal(1, stored.NightShift);
        Assert.Equal(2, stored.Role);
        Assert.Equal("123", stored.Cpf);
        Assert.Equal("RG-9", stored.Rg);
        Assert.Equal(new DateOnly(2024, 2, 1), stored.HiredAt);
        Assert.Equal("RFID-9", stored.RfidCode);

        using var duplicatedCode = await client.PostAsJsonAsync(
            "/api/v1/employees",
            new { name = "Outro", code = "000001" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedCode.StatusCode);
        Assert.Contains(
            "EMPLOYEE_CODE_IN_USE",
            await duplicatedCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var linkedUser = await client.PostAsJsonAsync(
            "/api/v1/employees",
            new { name = "Outro", userId = "901" });
        Assert.Equal(HttpStatusCode.Conflict, linkedUser.StatusCode);
        Assert.Contains(
            "EMPLOYEE_USER_IN_USE",
            await linkedUser.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateKeepsCodeUpdatesFieldsAndRejectsConflicts()
    {
        using var client = CreateAuthorizedClient(EmployeeEndpoint.UpdateTag);

        using var updated = await client.PutAsJsonAsync(
            "/api/v1/employees/6201",
            new
            {
                name = "Ana Maria",
                shift = 2,
                nightShift = 1,
                role = 2,
                rfidCode = "RFID-1",
                hiredAt = "2024-01-10",
                userId = "901",
                address = new { street = "Rua C", number = "30", city = "Santos", state = "SP" }
            });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var stored = await _repository.GetByIdAsync(1, 6201, CancellationToken.None);
        Assert.Equal("000001", stored!.Code);
        Assert.Equal("Ana Maria", stored.Name);
        Assert.Equal(2, stored.Shift);
        Assert.Equal(1, stored.NightShift);
        Assert.Equal(2, stored.Role);
        Assert.Equal("RFID-1", stored.RfidCode);
        Assert.Equal("901", stored.UserId);
        Assert.Equal("701", stored.Address!.AddressId);
        Assert.Equal("Rua C", stored.Address.Street);

        using var duplicatedCode = await client.PutAsJsonAsync(
            "/api/v1/employees/6201",
            new { name = "Ana Maria", code = "000002" });
        Assert.Equal(HttpStatusCode.Conflict, duplicatedCode.StatusCode);
        Assert.Contains(
            "EMPLOYEE_CODE_IN_USE",
            await duplicatedCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var linkedUser = await client.PutAsJsonAsync(
            "/api/v1/employees/6202",
            new { name = "Bruno", userId = "901" });
        Assert.Equal(HttpStatusCode.Conflict, linkedUser.StatusCode);
        Assert.Contains(
            "EMPLOYEE_USER_IN_USE",
            await linkedUser.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await client.PutAsJsonAsync(
            "/api/v1/employees/9999",
            new { name = "Sem Registro" });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task BlocksDeletionWhenEmployeeIsInUseAndDeletesAddressWithTheEmployee()
    {
        using var client = CreateAuthorizedClient(EmployeeEndpoint.DeleteTag);

        using var inUse = await client.DeleteAsync("/api/v1/employees/6201");
        Assert.Equal(HttpStatusCode.Conflict, inUse.StatusCode);
        Assert.Contains(
            "EMPLOYEE_IN_USE",
            await inUse.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.True(_repository.HasAddress(701));

        using var deleted = await client.DeleteAsync("/api/v1/employees/6202");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Null(await _repository.GetByIdAsync(1, 6202, CancellationToken.None));

        using var missing = await client.DeleteAsync("/api/v1/employees/6202");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var creator = CreateAuthorizedClient(EmployeeEndpoint.CreateTag);
        using var created = await creator.PostAsJsonAsync(
            "/api/v1/employees",
            new
            {
                name = "Temporário",
                address = new { street = "Rua D", number = "40", city = "Recife", state = "PE" }
            });
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var createdId = long.Parse(createdBody.GetProperty("id").GetString()!);
        var detail = await _repository.GetByIdAsync(1, createdId, CancellationToken.None);
        var addressId = long.Parse(detail!.Address!.AddressId);

        using var deletedWithAddress = await client.DeleteAsync($"/api/v1/employees/{createdId}");
        Assert.Equal(HttpStatusCode.NoContent, deletedWithAddress.StatusCode);
        Assert.False(_repository.HasAddress(addressId));
    }

    [Fact]
    public async Task RejectsTokensWithoutActorClaims()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken("TAG:1011", includeActorClaims: false));

        using var response = await client.GetAsync("/api/v1/employees");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await response.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EmployeeSqlStaysParameterizedAndScopedToTheCompany()
    {
        string[] readStatements =
        [
            MySqlEmployeeRepository.SelectPageSql,
            MySqlEmployeeRepository.CountPageSql,
            MySqlEmployeeRepository.SelectByIdSql,
            MySqlEmployeeRepository.SelectExistingSql,
            MySqlEmployeeRepository.SelectAvailableUsersSql,
            MySqlEmployeeRepository.SelectAddressSql,
            MySqlEmployeeRepository.ExistsSql,
            MySqlEmployeeRepository.CodeInUseSql,
            MySqlEmployeeRepository.UserExistsSql,
            MySqlEmployeeRepository.UserInUseSql,
            MySqlEmployeeRepository.NextCodeSql,
            MySqlEmployeeRepository.InUseSql
        ];
        foreach (var statement in readStatements)
        {
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlEmployeeRepository.InsertSql,
            MySqlEmployeeRepository.UpdateSql,
            MySqlEmployeeRepository.DeleteSql,
            MySqlEmployeeRepository.InsertAddressSql,
            MySqlEmployeeRepository.UpdateAddressSql,
            MySqlEmployeeRepository.DeleteAddressSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
        }

        Assert.Contains(
            "WHERE F.IDEMPRESA = @companyId",
            MySqlEmployeeRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains("ORDER BY F.CDFUNC", MySqlEmployeeRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains(
            "LIMIT @pageSize OFFSET @offset",
            MySqlEmployeeRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LEFT JOIN ca_usuarios AS U ON U.id_usuario = F.IDUSUARIO",
            MySqlEmployeeRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "LEFT JOIN ca_perfis AS P ON P.id_perfil = U.id_perfil",
            MySqlEmployeeRepository.SelectPageSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "AND F.IDFUNC <> @excludeId",
            MySqlEmployeeRepository.SelectAvailableUsersSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM caixa WHERE IDFUNC = @employeeId",
            MySqlEmployeeRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "FROM pedido WHERE IDFUNC = @employeeId",
            MySqlEmployeeRepository.InUseSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO funcionario",
            MySqlEmployeeRepository.InsertSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "DELETE FROM funcionario WHERE IDFUNC = @employeeId",
            MySqlEmployeeRepository.DeleteSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "INSERT INTO endereco",
            MySqlEmployeeRepository.InsertAddressSql,
            StringComparison.Ordinal);
        Assert.Contains(
            "NOT EXISTS (SELECT 1 FROM funcionario WHERE IDENDERECO = @addressId)",
            MySqlEmployeeRepository.DeleteAddressSql,
            StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlEmployeeRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlEmployeeRepository.BuildSearchPattern("  "));
        Assert.Equal("000011", MySqlEmployeeRepository.FormatCode(11));
        Assert.Equal(50, EmployeeEndpoint.MaximumNameLength);
        Assert.Equal(6, EmployeeEndpoint.MaximumCodeLength);
        Assert.Equal("TAG:2032", EmployeeEndpoint.CreateTag);
        Assert.Equal("TAG:2033", EmployeeEndpoint.DeleteTag);
        Assert.Equal("TAG:2035", EmployeeEndpoint.UpdateTag);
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
