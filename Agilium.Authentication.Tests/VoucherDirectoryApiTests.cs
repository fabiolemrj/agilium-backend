using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Agilium.Manager.API.Vouchers;
using Agilium.Manager.Application.Vouchers;
using Agilium.Manager.Infrastructure.Vouchers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class VoucherDirectoryApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;
    private readonly TestVoucherRepository _repository;

    public VoucherDirectoryApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
        _repository = (TestVoucherRepository)_factory.Services
            .GetRequiredService<IVoucherRepository>();
        _repository.Reset();
    }

    [Fact]
    public async Task MissingTokenIsUnauthorizedOnEveryVoucherEndpoint()
    {
        using var client = _factory.CreateClient();

        using var list = await client.GetAsync("/api/v1/vouchers");
        using var options = await client.GetAsync("/api/v1/vouchers/client-options");
        using var detail = await client.GetAsync("/api/v1/vouchers/601");
        using var coupon = await client.GetAsync("/api/v1/vouchers/601/coupon");
        using var create = await client.PostAsJsonAsync("/api/v1/vouchers", new { });
        using var update = await client.PutAsJsonAsync("/api/v1/vouchers/601", new { });
        using var cancel = await client.PostAsync("/api/v1/vouchers/601/cancel", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, options.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, coupon.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, cancel.StatusCode);
    }

    [Fact]
    public async Task WriteAndCouponEndpointsRequireTheirOwnExactTag()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbiddenCreate = await viewer.PostAsJsonAsync(
            "/api/v1/vouchers",
            ValidPayload());
        using var forbiddenUpdate = await viewer.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            ValidPayload());
        using var forbiddenCancel = await viewer.PostAsync("/api/v1/vouchers/601/cancel", null);
        using var forbiddenCoupon = await viewer.GetAsync("/api/v1/vouchers/601/coupon");

        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCoupon.StatusCode);

        using var creator = CreateAuthorizedClient(VoucherEndpoint.CreateVoucherTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/vouchers", ValidPayload());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("605", createdJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000005", createdJson.RootElement.GetProperty("code").GetString());
        Assert.Equal("2612300001", createdJson.RootElement.GetProperty("barcode").GetString());

        using var updater = CreateAuthorizedClient(VoucherEndpoint.UpdateVoucherTag);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            ValidPayload(value: 15.5));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var printer = CreateAuthorizedClient(VoucherEndpoint.PrintCouponTag);
        using var coupon = await printer.GetAsync("/api/v1/vouchers/601/coupon");
        Assert.Equal(HttpStatusCode.OK, coupon.StatusCode);

        using var canceller = CreateAuthorizedClient(VoucherEndpoint.CancelVoucherTag);
        using var cancelled = await canceller.PostAsync("/api/v1/vouchers/601/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        using var wrongTag = CreateAuthorizedClient(VoucherEndpoint.UpdateVoucherTag + "0");
        using var wrongTagUpdate = await wrongTag.PutAsJsonAsync(
            "/api/v1/vouchers/602",
            ValidPayload(value: 1));
        Assert.Equal(HttpStatusCode.Forbidden, wrongTagUpdate.StatusCode);
    }

    [Fact]
    public async Task ListReturnsProjectionWithSearchStatusPeriodAndPagination()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/vouchers");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(4, root.GetProperty("totalCount").GetInt64());
        var items = root.GetProperty("items");
        Assert.Equal(4, items.GetArrayLength());
        Assert.Equal("604", items[0].GetProperty("voucherId").GetString());
        Assert.Equal("000004", items[0].GetProperty("code").GetString());
        Assert.Equal("João da Silva", items[0].GetProperty("clientName").GetString());
        Assert.Equal(2, items[0].GetProperty("type").GetInt32());
        Assert.Equal(0, items[0].GetProperty("value").GetDouble());
        Assert.Equal(0, items[0].GetProperty("status").GetInt32());
        Assert.Equal("2612270004", items[0].GetProperty("barcode").GetString());
        Assert.Equal("601", items[3].GetProperty("voucherId").GetString());
        Assert.Equal("Maria Aparecida", items[3].GetProperty("clientName").GetString());
        Assert.Equal(10, items[3].GetProperty("value").GetDouble());
        Assert.Equal(1, items[3].GetProperty("status").GetInt32());
        Assert.Equal("2612270001", items[3].GetProperty("barcode").GetString());

        foreach (var query in new[] { "?search=000002", "?search=2612270002" })
        {
            using var search = await client.GetAsync("/api/v1/vouchers" + query);
            using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
            Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());
            Assert.Equal("602", searchJson.RootElement.GetProperty("items")[0]
                .GetProperty("voucherId").GetString());
        }

        using var byClient = await client.GetAsync("/api/v1/vouchers?search=joão");
        using var byClientJson = JsonDocument.Parse(await byClient.Content.ReadAsStringAsync());
        Assert.Equal(2, byClientJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("604", byClientJson.RootElement.GetProperty("items")[0]
            .GetProperty("voucherId").GetString());

        using var active = await client.GetAsync("/api/v1/vouchers?status=1");
        using var activeJson = JsonDocument.Parse(await active.Content.ReadAsStringAsync());
        Assert.Equal(2, activeJson.RootElement.GetProperty("totalCount").GetInt64());

        using var used = await client.GetAsync("/api/v1/vouchers?status=2");
        using var usedJson = JsonDocument.Parse(await used.Content.ReadAsStringAsync());
        Assert.Equal(1, usedJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("603", usedJson.RootElement.GetProperty("items")[0]
            .GetProperty("voucherId").GetString());

        using var period = await client.GetAsync(
            "/api/v1/vouchers?dateFrom=2026-12-21&dateTo=2026-12-22");
        using var periodJson = JsonDocument.Parse(await period.Content.ReadAsStringAsync());
        Assert.Equal(2, periodJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal("603", periodJson.RootElement.GetProperty("items")[0]
            .GetProperty("voucherId").GetString());

        using var secondPage = await client.GetAsync("/api/v1/vouchers?page=2&pageSize=3");
        using var secondPageJson = JsonDocument.Parse(await secondPage.Content.ReadAsStringAsync());
        Assert.Equal(4, secondPageJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(1, secondPageJson.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("601", secondPageJson.RootElement.GetProperty("items")[0]
            .GetProperty("voucherId").GetString());

        foreach (var query in new[]
                 {
                     "?page=0",
                     "?pageSize=101",
                     "?status=3",
                     "?dateFrom=2026-13-01",
                     "?dateFrom=2026-12-22&dateTo=2026-12-01",
                     "?search=" + new string('a', 101)
                 })
        {
            using var invalid = await client.GetAsync("/api/v1/vouchers" + query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
    }

    [Fact]
    public async Task DetailAndCouponReturnVoucherAndMapErrors()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var found = await client.GetAsync("/api/v1/vouchers/601");
        var body = await found.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("601", root.GetProperty("voucherId").GetString());
        Assert.Equal("000001", root.GetProperty("code").GetString());
        Assert.Equal("11", root.GetProperty("clientId").GetString());
        Assert.Equal("Maria Aparecida", root.GetProperty("clientName").GetString());
        Assert.Equal(3, root.GetProperty("type").GetInt32());
        Assert.Equal(10, root.GetProperty("value").GetDouble());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal("2612270001", root.GetProperty("barcode").GetString());

        using var missing = await client.GetAsync("/api/v1/vouchers/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(
            "VOUCHER_NOT_FOUND",
            await missing.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var invalid = await client.GetAsync("/api/v1/vouchers/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using var printer = CreateAuthorizedClient(VoucherEndpoint.PrintCouponTag);
        using var coupon = await printer.GetAsync("/api/v1/vouchers/601/coupon");
        Assert.Equal(HttpStatusCode.OK, coupon.StatusCode);
        using var couponJson = JsonDocument.Parse(await coupon.Content.ReadAsStringAsync());
        var couponRoot = couponJson.RootElement;
        Assert.Equal("000001", couponRoot.GetProperty("code").GetString());
        Assert.Equal(3, couponRoot.GetProperty("type").GetInt32());
        Assert.Equal(1, couponRoot.GetProperty("status").GetInt32());
        Assert.Equal(10, couponRoot.GetProperty("value").GetDouble());
        Assert.Equal("2612270001", couponRoot.GetProperty("barcode").GetString());
        Assert.Equal("Maria Aparecida", couponRoot.GetProperty("clientName").GetString());
        Assert.Equal("11122233344", couponRoot.GetProperty("clientDocument").GetString());
        Assert.Equal("Empresa Teste", couponRoot.GetProperty("companyName").GetString());
        Assert.Equal("12345678000199", couponRoot.GetProperty("companyDocument").GetString());

        using var usedCoupon = await printer.GetAsync("/api/v1/vouchers/603/coupon");
        Assert.Equal(HttpStatusCode.Conflict, usedCoupon.StatusCode);
        Assert.Contains(
            "VOUCHER_NOT_ACTIVE",
            await usedCoupon.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missingCoupon = await printer.GetAsync("/api/v1/vouchers/999/coupon");
        Assert.Equal(HttpStatusCode.NotFound, missingCoupon.StatusCode);
    }

    [Fact]
    public async Task ClientOptionsReturnActiveClientsAndValidateSearch()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var all = await client.GetAsync("/api/v1/vouchers/client-options");
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        using var allJson = JsonDocument.Parse(await all.Content.ReadAsStringAsync());
        Assert.Equal(3, allJson.RootElement.GetArrayLength());
        Assert.Equal("11", allJson.RootElement[0].GetProperty("clientId").GetString());
        Assert.Equal("Maria Aparecida", allJson.RootElement[0].GetProperty("name").GetString());

        using var search = await client.GetAsync("/api/v1/vouchers/client-options?search=joão");
        using var searchJson = JsonDocument.Parse(await search.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetArrayLength());
        Assert.Equal("12", searchJson.RootElement[0].GetProperty("clientId").GetString());

        using var invalid = await client.GetAsync(
            "/api/v1/vouchers/client-options?search=" + new string('a', 101));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAppliesDefaultsAndChecksCodeAndClient()
    {
        using var creator = CreateAuthorizedClient(VoucherEndpoint.CreateVoucherTag);

        foreach (var payload in new object[]
                 {
                     new { clientId = "abc", type = 3, value = 10 },
                     new { clientId = "0", type = 3, value = 10 },
                     new { code = "1234567", type = 3, value = 10 },
                     new { code = "abc", type = 3, value = 10 },
                     new { type = 0, value = 10 },
                     new { type = 4, value = 10 },
                     new { type = 3, value = -1 },
                     new { type = 3, value = 100_000_000 }
                 })
        {
            using var invalid = await creator.PostAsJsonAsync("/api/v1/vouchers", payload);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await creator.PostAsJsonAsync(
            "/api/v1/vouchers",
            new { clientId = "11", code = "77", value = 12.345 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal("605", createdJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000077", createdJson.RootElement.GetProperty("code").GetString());
        Assert.Equal("2612300001", createdJson.RootElement.GetProperty("barcode").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/vouchers/605");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000077", root.GetProperty("code").GetString());
        Assert.Equal("11", root.GetProperty("clientId").GetString());
        Assert.Equal(3, root.GetProperty("type").GetInt32());
        Assert.Equal(12.35, root.GetProperty("value").GetDouble());
        Assert.Equal(1, root.GetProperty("status").GetInt32());
        Assert.Equal("2612300001", root.GetProperty("barcode").GetString());

        using var second = await creator.PostAsJsonAsync(
            "/api/v1/vouchers",
            new { type = 2, value = 0 });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal("606", secondJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000078", secondJson.RootElement.GetProperty("code").GetString());

        using var duplicateCode = await creator.PostAsJsonAsync(
            "/api/v1/vouchers",
            new { code = "000001", type = 3, value = 1 });
        Assert.Equal(HttpStatusCode.Conflict, duplicateCode.StatusCode);
        Assert.Contains(
            "VOUCHER_CODE_IN_USE",
            await duplicateCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missingClient = await creator.PostAsJsonAsync(
            "/api/v1/vouchers",
            new { clientId = "999", type = 3, value = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, missingClient.StatusCode);
        Assert.Contains(
            "VOUCHER_CLIENT_NOT_FOUND",
            await missingClient.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateEnforcesActiveNonExchangeRulesAndCodeUniqueness()
    {
        using var updater = CreateAuthorizedClient(VoucherEndpoint.UpdateVoucherTag);

        using var notActive = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/603",
            ValidPayload(value: 7));
        Assert.Equal(HttpStatusCode.Conflict, notActive.StatusCode);
        Assert.Contains(
            "VOUCHER_NOT_ACTIVE",
            await notActive.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var exchange = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/602",
            ValidPayload(value: 7));
        Assert.Equal(HttpStatusCode.Conflict, exchange.StatusCode);
        Assert.Contains(
            "VOUCHER_EXCHANGE_LOCKED",
            await exchange.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var typeLocked = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            ValidPayload(type: 2, value: 7));
        Assert.Equal(HttpStatusCode.Conflict, typeLocked.StatusCode);
        Assert.Contains(
            "VOUCHER_TYPE_NOT_EDITABLE",
            await typeLocked.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var duplicateCode = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            ValidPayload(code: "000004", value: 7));
        Assert.Equal(HttpStatusCode.Conflict, duplicateCode.StatusCode);
        Assert.Contains(
            "VOUCHER_CODE_IN_USE",
            await duplicateCode.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missingClient = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            ValidPayload(clientId: "999", value: 7));
        Assert.Equal(HttpStatusCode.BadRequest, missingClient.StatusCode);

        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            new { clientId = "13", code = "99", type = 3, value = 15.5 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var updatedJson = JsonDocument.Parse(await updated.Content.ReadAsStringAsync());
        Assert.Equal("000099", updatedJson.RootElement.GetProperty("code").GetString());

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/vouchers/601");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        var root = detailJson.RootElement;
        Assert.Equal("000099", root.GetProperty("code").GetString());
        Assert.Equal("13", root.GetProperty("clientId").GetString());
        Assert.Equal("Ana Paula", root.GetProperty("clientName").GetString());
        Assert.Equal(15.5, root.GetProperty("value").GetDouble());
        Assert.Equal(1, root.GetProperty("status").GetInt32());

        using var missing = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/999",
            ValidPayload(value: 1));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidId = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/abc",
            ValidPayload(value: 1));
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);

        using var invalidPayload = await updater.PutAsJsonAsync(
            "/api/v1/vouchers/601",
            ValidPayload(value: -5));
        Assert.Equal(HttpStatusCode.BadRequest, invalidPayload.StatusCode);
    }

    [Fact]
    public async Task CancelMarksVoucherAndUnlinksExchangeVouchers()
    {
        using var canceller = CreateAuthorizedClient(VoucherEndpoint.CancelVoucherTag);

        using var used = await canceller.PostAsync("/api/v1/vouchers/603/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, used.StatusCode);
        Assert.Contains(
            "VOUCHER_ALREADY_USED",
            await used.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var cancelled = await canceller.PostAsync("/api/v1/vouchers/601/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        using var cancelledJson = JsonDocument.Parse(await cancelled.Content.ReadAsStringAsync());
        Assert.Equal("601", cancelledJson.RootElement.GetProperty("id").GetString());
        Assert.Equal("000001", cancelledJson.RootElement.GetProperty("code").GetString());

        using var cancelledExchange = await canceller.PostAsync("/api/v1/vouchers/602/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelledExchange.StatusCode);
        Assert.Equal([602L], _repository.UnlinkedReturnVouchers);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var detail = await viewer.GetAsync("/api/v1/vouchers/601");
        using var detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(0, detailJson.RootElement.GetProperty("status").GetInt32());

        using var again = await canceller.PostAsync("/api/v1/vouchers/601/cancel", null);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        using var missing = await canceller.PostAsync("/api/v1/vouchers/999/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalid = await canceller.PostAsync("/api/v1/vouchers/abc/cancel", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public void RepositorySqlStatementsAndRulesMatchLegacy()
    {
        string[] readStatements =
        [
            MySqlVoucherRepository.SelectPageSql,
            MySqlVoucherRepository.CountSql,
            MySqlVoucherRepository.SelectByIdSql,
            MySqlVoucherRepository.SelectClientsSql,
            MySqlVoucherRepository.SelectClientExistsSql,
            MySqlVoucherRepository.SelectCouponSql,
            MySqlVoucherRepository.SelectNextCodeSql,
            MySqlVoucherRepository.CodeInUseSql,
            MySqlVoucherRepository.BarcodeExistsSql,
            MySqlVoucherRepository.SelectForUpdateSql,
            MySqlVoucherRepository.SelectUuidShortSql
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
            if (!string.Equals(
                    statement,
                    MySqlVoucherRepository.SelectCouponSql,
                    StringComparison.Ordinal))
            {
                Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
            }
        }

        string[] writeStatements =
        [
            MySqlVoucherRepository.InsertSql,
            MySqlVoucherRepository.UpdateSql,
            MySqlVoucherRepository.CancelSql,
            MySqlVoucherRepository.UnlinkReturnSql
        ];
        foreach (var statement in writeStatements)
        {
            Assert.Contains("@", statement, StringComparison.Ordinal);
            Assert.DoesNotContain("senha", statement, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cpf", statement, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("FROM vale AS V", MySqlVoucherRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LEFT JOIN cliente AS C ON V.IDCLIENTE = C.IDCLIENTE", MySqlVoucherRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("AND (@status IS NULL OR V.STVALE = @status)", MySqlVoucherRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY V.DTHRVALE DESC", MySqlVoucherRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlVoucherRepository.SelectPageSql, StringComparison.Ordinal);
        Assert.Contains("WHERE V.IDVALE = @voucherId AND V.IDEMPRESA = @companyId", MySqlVoucherRepository.SelectByIdSql, StringComparison.Ordinal);
        Assert.Contains("WHERE STCLIENTE = 1", MySqlVoucherRepository.SelectClientsSql, StringComparison.Ordinal);
        Assert.Contains("MAX(CAST(CDVALE AS UNSIGNED))", MySqlVoucherRepository.SelectNextCodeSql, StringComparison.Ordinal);
        Assert.Contains("COALESCE(PF.NUCPF, PJ.NUCNPJ)", MySqlVoucherRepository.SelectCouponSql, StringComparison.Ordinal);
        Assert.Contains("INSERT INTO vale", MySqlVoucherRepository.InsertSql, StringComparison.Ordinal);
        Assert.Contains("UPDATE vale SET IDCLIENTE = @clientId, CDVALE = @code, VLVALE = @value", MySqlVoucherRepository.UpdateSql, StringComparison.Ordinal);
        Assert.Contains("UPDATE vale SET STVALE = @status", MySqlVoucherRepository.CancelSql, StringComparison.Ordinal);
        Assert.Contains("UPDATE devolucao SET IDVALE = NULL WHERE IDVALE = @voucherId", MySqlVoucherRepository.UnlinkReturnSql, StringComparison.Ordinal);

        Assert.Equal("%a\\%\\_\\\\b%", MySqlVoucherRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlVoucherRepository.BuildSearchPattern("  "));

        Assert.Equal("Vale Troca", VoucherRules.TypeLabel(1));
        Assert.Equal("Vale Presente", VoucherRules.TypeLabel(2));
        Assert.Equal("Vale Promocional", VoucherRules.TypeLabel(3));
        Assert.Equal("Indefinido", VoucherRules.TypeLabel(9));
        Assert.Equal("Ativo", VoucherRules.StatusLabel(1));
        Assert.Equal("Utilizado", VoucherRules.StatusLabel(2));
        Assert.Equal("Cancelado", VoucherRules.StatusLabel(0));
        Assert.Equal("Indefinido", VoucherRules.StatusLabel(9));
        Assert.Equal("000007", VoucherRules.FormatCode(7));
        Assert.Equal("2612300042", VoucherRules.BuildBarcode(new DateTime(2026, 12, 30), 42));
        Assert.Null(VoucherRules.NormalizeCode("  "));
        Assert.Equal("000077", VoucherRules.NormalizeCode(" 77 "));
        Assert.Equal(string.Empty, VoucherRules.NormalizeCode("1234567"));
        Assert.Equal(string.Empty, VoucherRules.NormalizeCode("ab"));
        Assert.Equal(3, VoucherRules.DefaultType);
        Assert.Equal(200, VoucherRules.MaximumClientOptions);

        Assert.Equal("TAG:2199", VoucherEndpoint.CreateVoucherTag);
        Assert.Equal("TAG:2200", VoucherEndpoint.CancelVoucherTag);
        Assert.Equal("TAG:2202", VoucherEndpoint.UpdateVoucherTag);
        Assert.Equal("TAG:2204", VoucherEndpoint.PrintCouponTag);
    }

    private static object ValidPayload(
        string? clientId = null,
        string? code = null,
        int? type = 3,
        double? value = 10) =>
        new { clientId, code, type, value };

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
