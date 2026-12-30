using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Losses;
using Agilium.Manager.Application.Losses;
using Agilium.Manager.Infrastructure.Losses;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class LossDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestLossRepository _repository;

    public LossDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestLossRepository)_factory.Services
            .GetRequiredService<ILossRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryLossEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/losses");
        using var lookups = await client.GetAsync("/api/v1/losses/lookups");
        using var options = await client.GetAsync("/api/v1/losses/product-options");
        using var detail = await client.GetAsync("/api/v1/losses/501");
        using var create = await client.PostAsJsonAsync("/api/v1/losses", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/losses/501", new { });
        using var delete = await client.DeleteAsync("/api/v1/losses/501");

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, lookups.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, options.StatusCode);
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
            "/api/v1/losses",
            ValidPayload());
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/losses/501",
            ValidPayload(quantity: 5, reason: 5, observation: "Revisado"));
        using var forbiddenDelete = await viewer.DeleteAsync("/api/v1/losses/501");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDelete.StatusCode);

        using var creator = CreateAuthorizedClient(LossEndpoint.CreateLossTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/losses", ValidPayload());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("505", createdJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000004", createdJson.RootElement.GetProperty("code").GetString());

        using var creatorUpdate = await creator.PutAsJsonAsync(
            "/api/v1/losses/505",
            ValidPayload(observation: "Outra"));
        Assert.Equal(HttpStatusCode.Forbidden, creatorUpdate.StatusCode);

        using var updater = CreateAuthorizedClient(LossEndpoint.UpdateLossTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/losses/501",
            ValidPayload(quantity: 5, reason: 5, observation: "Revisado"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("501", updatedJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000001", updatedJson.RootElement.GetProperty("code").GetString());

        using var deleter = CreateAuthorizedClient(LossEndpoint.DeleteLossTag);
        using var deleted = await deleter.DeleteAsync("/api/v1/losses/501");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var wrongTag = CreateAuthorizedClient(LossEndpoint.UpdateLossTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/losses/502",
            ValidPayload(
                stockId: "302",
                productId: "402",
                movement: 2,
                reason: 5,
                quantity: 12.5));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithSearchFiltersAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/losses");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("503", items[0].GetProperty("lossId").GetString());
        Assert.Equal("000003", items[0].GetProperty("code").GetString());
        Assert.Equal("Café Torrado", items[0].GetProperty("productName").GetString());
        Assert.Equal("UN", items[0].GetProperty("unit").GetString());
        Assert.Equal("Loja", items[0].GetProperty("stockDescription").GetString());
        Assert.Equal(1.25, items[0].GetProperty("quantity").GetDouble());
        Assert.Equal(1, items[0].GetProperty("movement").GetInt32());
        Assert.Equal(3, items[0].GetProperty("reason").GetInt32());
        Assert.Equal("Maria", items[0].GetProperty("userName").GetString());
        Assert.Equal("Vencido", items[0].GetProperty("observation").GetString());
        Assert.True(items[0].TryGetProperty("occurredAt", out _));
        Assert.Equal("502", items[1].GetProperty("lossId").GetString());
        Assert.Equal("501", items[2].GetProperty("lossId").GetString());

        foreach (var query in new[]
                 {
                     "?search=000002",
                     "?search=açúcar",
                     "?search=depósito",
                     "?search=joão"
                 })
        {
            using var search = await client.GetAsync("/api/v1/losses" + query);
            using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
            Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());
            Assert.Equal("502", searchJson.RootElement.GetProperty("items")[0]
                .GetProperty("lossId").GetString());
        }

        using var byUser = await client.GetAsync("/api/v1/losses?search=maria");
        using var byUserJson = JsonDocument.Parse(await byUser.Content.ReadAsStringAsync());
        Assert.Equal(2, byUserJson.RootElement.GetProperty("totalCount").GetInt64());

        using var movement = await client.GetAsync("/api/v1/losses?movement=2");
        using var movementJson = JsonDocument.Parse(await movement.Content.ReadAsStringAsync());
        Assert.Equal(1, movementJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("502", movementJson.RootElement.GetProperty("items")[0]
            .GetProperty("lossId").GetString());

        using var reason = await client.GetAsync("/api/v1/losses?reason=1");
        using var reasonJson = JsonDocument.Parse(await reason.Content.ReadAsStringAsync());
        Assert.Equal(1, reasonJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("501", reasonJson.RootElement.GetProperty("items")[0]
            .GetProperty("lossId").GetString());

        using var period = await client.GetAsync(
            "/api/v1/losses?dateFrom=2026-12-21&dateTo=2026-12-21");
        using var periodJson = JsonDocument.Parse(await period.Content.ReadAsStringAsync());
        Assert.Equal(2, periodJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("503", periodJson.RootElement.GetProperty("items")[0]
            .GetProperty("lossId").GetString());

        using var secondPage = await client.GetAsync("/api/v1/losses?page=2&pageSize=2");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(3, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, secondPageJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("501", secondPageJson.RootElement.GetProperty("items")[0]
            .GetProperty("lossId").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?movement=3",
                     "?reason=7",
                     "?dateFrom=2026-13-01",
                     "?dateTo=2026-12-01&dateFrom=2026-12-02",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/losses" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailReturnsLossAndMapsNotFoundAndInvalidId()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/losses/501");
        var body = await found.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("501", root.GetProperty("lossId").GetString());
        Assert.Equal("000001", root.GetProperty("code").GetString());
        Assert.Equal("401", root.GetProperty("productId").GetString());
        Assert.Equal("Café Torrado", root.GetProperty("productName").GetString());
        Assert.Equal("UN", root.GetProperty("unit").GetString());
        Assert.Equal("301", root.GetProperty("stockId").GetString());
        Assert.Equal("Loja", root.GetProperty("stockDescription").GetString());
        Assert.Equal(5, root.GetProperty("quantity").GetDouble());
        Assert.Equal(1, root.GetProperty("movement").GetInt32());
        Assert.Equal(1, root.GetProperty("reason").GetInt32());
        Assert.Equal("Maria", root.GetProperty("userName").GetString());
        Assert.Equal("Quebra no transporte", root.GetProperty("observation").GetString());
        Assert.Equal(18.5, root.GetProperty("averageCost").GetDouble());
        Assert.Equal("9001", root.GetProperty("historyId").GetString());

        using var missing = await client.GetAsync("/api/v1/losses/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "LOSS_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/losses/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task LookupsAndProductOptionsReturnOptions()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var lookups = await client.GetAsync("/api/v1/losses/lookups");
        var lookupsBody = await lookups.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, lookups.StatusCode);
        using var lookupsJson = JsonDocument.Parse(lookupsBody);
        var stocks = lookupsJson.RootElement.GetProperty("stocks");
        Assert.Equal(2, stocks.GetArrayLength());
        Assert.Equal("301", stocks[0].GetProperty("stockId").GetString());
        Assert.Equal("Loja", stocks[0].GetProperty("description").GetString());
        Assert.Equal("302", stocks[1].GetProperty("stockId").GetString());

        using var options = await client.GetAsync("/api/v1/losses/product-options");
        using var optionsJson = JsonDocument.Parse(await options.Content.ReadAsStringAsync());
        Assert.Equal(3, optionsJson.RootElement.GetArrayLength());
        Assert.Equal("401", optionsJson.RootElement[0].GetProperty("productId").GetString());
        Assert.Equal("P0001", optionsJson.RootElement[0].GetProperty("code").GetString());
        Assert.Equal("Café Torrado", optionsJson.RootElement[0].GetProperty("name").GetString());
        Assert.Equal("UN", optionsJson.RootElement[0].GetProperty("unit").GetString());

        using var search = await client.GetAsync("/api/v1/losses/product-options?search=açúcar");
        using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetArrayLength());
        Assert.Equal("402", searchJson.RootElement[0].GetProperty("productId").GetString());

        using var invalid = await client.GetAsync(
            "/api/v1/losses/product-options?search=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadRoundsQuantityAndRecordsStockMovement()
    {
        using var creator = CreateAuthorizedClient(LossEndpoint.CreateLossTag);

        foreach (var payload in new object[]
                 {
                     ValidPayload(stockId: null),
                     ValidPayload(stockId: "abc"),
                     ValidPayload(stockId: "0"),
                     ValidPayload(productId: null),
                     ValidPayload(productId: "abc"),
                     ValidPayload(movement: 0),
                     ValidPayload(movement: 3),
                     ValidPayload(reason: 0),
                     ValidPayload(reason: 7),
                     ValidPayload(quantity: null),
                     ValidPayload(quantity: 0),
                     ValidPayload(quantity: -1),
                     ValidPayload(quantity: 10_000_000),
                     ValidPayload(observation: new string('o', 201))
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/losses", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/losses",
            ValidPayload(quantity: 2.34567, observation: "  Quebra  "));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("505", createdJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000004", createdJson.RootElement.GetProperty("code").GetString());

        var movement = Assert.Single(_repository.Movements);
        Assert.Equal(301, movement.StockId);
        Assert.Equal(401, movement.ProductId);
        Assert.Equal(LossMovement.Loss, movement.Movement);
        Assert.Equal(2.346, movement.Quantity);
        Assert.Equal("tester", movement.UserName);
        Assert.Equal(
            "Baixa pelo lançamento de Perda nº 000004 | motivo: Quebra ou Inutilização " +
            "| Obs: Quebra",
            movement.Description);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/losses/505");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000004", root.GetProperty("code").GetString());
        Assert.Equal(2.346, root.GetProperty("quantity").GetDouble());
        Assert.Equal("Quebra", root.GetProperty("observation").GetString());
        Assert.Equal("tester", root.GetProperty("userName").GetString());
        Assert.Equal("Loja", root.GetProperty("stockDescription").GetString());
        Assert.Equal("Café Torrado", root.GetProperty("productName").GetString());
        Assert.Equal(18.5, root.GetProperty("averageCost").GetDouble());
        Assert.Equal("9004", root.GetProperty("historyId").GetString());

        using var surplus = await creator.PostAsJsonAsync(
            "/api/v1/losses",
            ValidPayload(movement: 2, reason: 4, observation: null));
        Assert.Equal(HttpStatusCode.Created, surplus.StatusCode);
        var surplusMovement = _repository.Movements[1];
        Assert.Equal(LossMovement.Surplus, surplusMovement.Movement);
        Assert.Equal(
            "Entrada pelo lançamento de Sobra nº 000005 | motivo: Acerto de Saldo | Obs: ",
            surplusMovement.Description);
    }

    [Fact]
    public async Task CreateMapsStockProductAndBlockedOutcomes()
    {
        using var creator = CreateAuthorizedClient(LossEndpoint.CreateLossTag);

        using var missingStock = await creator.PostAsJsonAsync(
            "/api/v1/losses",
            ValidPayload(stockId: "399"));
        Assert.Equal(HttpStatusCode.BadRequest, missingStock.StatusCode);
        Assert.Contains(
            "LOSS_STOCK_NOT_FOUND",
            await missingStock.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missingProduct = await creator.PostAsJsonAsync(
            "/api/v1/losses",
            ValidPayload(productId: "399"));
        Assert.Equal(HttpStatusCode.BadRequest, missingProduct.StatusCode);
        Assert.Contains(
            "LOSS_PRODUCT_NOT_FOUND",
            await missingProduct.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var blocked = await creator.PostAsJsonAsync(
            "/api/v1/losses",
            ValidPayload(productId: "499"));
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains(
            "LOSS_BLOCKED_PRODUCT",
            await blocked.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.Empty(_repository.Movements);
    }

    [Fact]
    public async Task UpdateRestrictsStockFieldsAndMapsNotFound()
    {
        using var updater = CreateAuthorizedClient(LossEndpoint.UpdateLossTag);

        using var changedQuantity = await updater.PutAsJsonAsync(
            "/api/v1/losses/501",
            ValidPayload(quantity: 6));
        Assert.Equal(HttpStatusCode.Conflict, changedQuantity.StatusCode);
        Assert.Contains(
            "LOSS_NOT_EDITABLE",
            await changedQuantity.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var changedMovement = await updater.PutAsJsonAsync(
            "/api/v1/losses/501",
            ValidPayload(movement: 2, quantity: 5));
        Assert.Equal(HttpStatusCode.Conflict, changedMovement.StatusCode);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/losses/501",
            ValidPayload(quantity: 5, reason: 5, observation: "Revisado"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/losses/501");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(5, detailJson.RootElement.GetProperty("reason").GetInt32());
        Assert.Equal("Revisado", detailJson.RootElement.GetProperty("observation").GetString());

        using var missing = await updater.PutAsJsonAsync(
            "/api/v1/losses/999",
            ValidPayload(quantity: 5));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalid = await updater.PutAsJsonAsync(
            "/api/v1/losses/abc",
            ValidPayload(quantity: 5));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using var invalidPayload = await updater.PutAsJsonAsync(
            "/api/v1/losses/501",
            ValidPayload(quantity: 0));
        Assert.Equal(HttpStatusCode.BadRequest, invalidPayload.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesLossAndMapsNotFound()
    {
        using var deleter = CreateAuthorizedClient(LossEndpoint.DeleteLossTag);

        using var deleted = await deleter.DeleteAsync("/api/v1/losses/501");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/losses/501");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        using var again = await deleter.DeleteAsync("/api/v1/losses/501");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);

        using var invalid = await deleter.DeleteAsync("/api/v1/losses/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public void RepositorySqlStatementsAndRulesMatchLegacy()
    {
        string[] readStatements =
        [
            MySqlLossRepository.SelectPageSql,
            MySqlLossRepository.CountSql,
            MySqlLossRepository.SelectByIdSql,
            MySqlLossRepository.SelectLookupStocksSql,
            MySqlLossRepository.SelectProductsSql,
            MySqlLossRepository.SelectStockExistsSql,
            MySqlLossRepository.SelectProductForLossSql,
            MySqlLossRepository.SelectNextCodeSql,
            MySqlLossRepository.SelectStockProductSql,
            MySqlLossRepository.SelectForUpdateSql,
            MySqlLossRepository.SelectUuidShortSql
        ];

        foreach (var statement in readStatements)
        {
            var withoutLock = statement.Replace(
                "FOR UPDATE",
                string.Empty,
                StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("SELECT", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("INSERT", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", withoutLock, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        string[] writeStatements =
        [
            MySqlLossRepository.InsertSql,
            MySqlLossRepository.InsertStockProductSql,
            MySqlLossRepository.IncreaseStockProductSql,
            MySqlLossRepository.DecreaseStockProductSql,
            MySqlLossRepository.InsertStockHistorySql,
            MySqlLossRepository.UpdateLossHistorySql,
            MySqlLossRepository.UpdateSql,
            MySqlLossRepository.UpdateHistoryDescriptionSql,
            MySqlLossRepository.DeleteSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM perda AS P", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN estoque AS E ON P.IDESTOQUE = E.IDESTOQUE", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN produto AS PR ON P.IDPRODUTO = PR.IDPRODUTO", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN ca_usuarios AS U ON P.IDUSUARIO = U.ID_USUARIO", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("AND (@movement IS NULL OR P.TPMOV = @movement)", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("AND (@reason IS NULL OR P.TPPERDA = @reason)", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY P.DTHRPERDA DESC", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlLossRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("WHERE P.IDPERDA = @lossId AND P.IDEMPRESA = @companyId", MySqlLossRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("MAX(CAST(CDPERDA AS UNSIGNED))", MySqlLossRepository.SelectNextCodeSql, StringComparison.Ordinal);
        Assert.Contains("NOT IN ('2', '3')", MySqlLossRepository.SelectProductsSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO perda", MySqlLossRepository.InsertSql, StringComparison.Ordinal);
        Assert.Contains("UPDATE perda SET IDESTOQUEHST = @historyId", MySqlLossRepository.UpdateLossHistorySql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO estoquehst", MySqlLossRepository.InsertStockHistorySql, StringComparison.Ordinal);
        Assert.Contains("UPDATE estoquehst SET DSHST = @description", MySqlLossRepository.UpdateHistoryDescriptionSql, StringComparison.Ordinal);
        Assert.Contains("DELETE FROM perda WHERE IDPERDA = @lossId", MySqlLossRepository.DeleteSql, StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlLossRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlLossRepository.BuildSearchPattern("  "));
        Assert.Equal("api", MySqlLossRepository.NormalizeUserName("  "));
        Assert.Equal(new string('x', 50), MySqlLossRepository.NormalizeUserName(new string('x', 60)));

        Assert.Equal("Perda", LossRules.MovementLabel(LossMovement.Loss));
        Assert.Equal("Sobra", LossRules.MovementLabel(LossMovement.Surplus));
        Assert.Equal("Indefinido", LossRules.MovementLabel(9));
        Assert.Equal("Quebra ou Inutilização", LossRules.ReasonLabel(1));
        Assert.Equal("Acerto de Saldo", LossRules.ReasonLabel(4));
        Assert.Equal("Outros", LossRules.ReasonLabel(6));
        Assert.Equal("Indefinido", LossRules.ReasonLabel(9));
        Assert.True(LossRules.IsBlockedProductType("2"));
        Assert.True(LossRules.IsBlockedProductType("3"));
        Assert.False(LossRules.IsBlockedProductType("1"));
        Assert.False(LossRules.IsBlockedProductType(null));
        Assert.Equal(
            "Baixa pelo lançamento de Perda nº 000001 | motivo: Validade Vencida | Obs: vencido",
            LossRules.BuildHistoryDescription(1, 3, "000001", "vencido"));
        Assert.Equal(
            "Entrada pelo lançamento de Sobra nº 000002 | motivo: Outros | Obs: ",
            LossRules.BuildHistoryDescription(2, 6, "000002", null));
        Assert.Equal(
            LossRules.MaximumHistoryDescriptionLength,
            LossRules.BuildHistoryDescription(1, 1, "000001", new string('o', 400)).Length);

        Assert.Equal("TAG:2102", LossEndpoint.CreateLossTag);
        Assert.Equal("TAG:2105", LossEndpoint.UpdateLossTag);
        Assert.Equal("TAG:2103", LossEndpoint.DeleteLossTag);
    }

    private static object ValidPayload(
        string? stockId = "301",
        string? productId = "401",
        int? movement = 1,
        int? reason = 1,
        double? quantity = 5,
        string? observation = "Quebra") =>
        new { stockId, productId, movement, reason, quantity, observation };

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
        var claims = new List<Claim>
        {
            new("permission", permission),
            new(JwtRegisteredClaimNames.Sub, "9"),
            new(JwtRegisteredClaimNames.UniqueName, "tester"),
            new("company_id", "1")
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
