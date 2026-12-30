using System.Globalization;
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
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class FinanceApiTests : IClassFixture<UserDirectoryApiFactory>
{
    private readonly UserDirectoryApiFactory _factory;

    public FinanceApiTests(UserDirectoryApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PayablesReturnEntriesAndSummary()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/payables");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("totalCount").GetInt64());
        var item = root.GetProperty("items")[0];
        Assert.Equal(
            new[]
            {
                "id", "dueDate", "paymentDate", "partyName", "description", "installment",
                "totalInstallments", "baseAmount", "discountAmount", "additionAmount",
                "totalAmount", "accountPlanName", "categoryName", "status", "kind", "createdDate",
                "parentId"
            },
            item.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("Supplier One", item.GetProperty("partyName").GetString());
        Assert.Equal("pending", item.GetProperty("status").GetString());
        var summary = root.GetProperty("summary");
        Assert.Equal(
            new[] { "totalAmount", "overdueAmount", "dueTodayAmount", "consolidatedAmount" },
            summary.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal(249.5m, summary.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(99.0m, summary.GetProperty("consolidatedAmount").GetDecimal());
        Assert.DoesNotContain("senha", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cpf", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReceivablesUseTheReceivableRepository()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync("/api/v1/receivables");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var item = json.RootElement.GetProperty("items")[0];
        Assert.Equal("Customer One", item.GetProperty("partyName").GetString());
        Assert.Equal("consolidated", item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("/api/v1/payables?status=pending", 1)]
    [InlineData("/api/v1/payables?status=consolidated", 1)]
    [InlineData("/api/v1/payables?status=all", 2)]
    public async Task StatusFilterNarrowsResults(string url, long expectedTotal)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(url);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(expectedTotal, json.RootElement.GetProperty("totalCount").GetInt64());
    }

    [Fact]
    public async Task DateRangeAndSearchFiltersAreApplied()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var byDate = await client.GetAsync("/api/v1/payables?dueFrom=2026-01-01&dueTo=2026-01-31");
        using var dateJson = JsonDocument.Parse(await byDate.Content.ReadAsStringAsync());
        Assert.Equal(1, dateJson.RootElement.GetProperty("totalCount").GetInt64());

        using var bySearch = await client.GetAsync("/api/v1/payables?search=second");
        using var searchJson = JsonDocument.Parse(await bySearch.Content.ReadAsStringAsync());
        Assert.Equal(1, searchJson.RootElement.GetProperty("totalCount").GetInt64());

        using var byPaymentDate = await client.GetAsync(
            "/api/v1/payables?paymentFrom=2026-02-01&paymentTo=2026-02-28");
        using var paymentJson = JsonDocument.Parse(await byPaymentDate.Content.ReadAsStringAsync());
        Assert.Equal(1, paymentJson.RootElement.GetProperty("totalCount").GetInt64());
        Assert.Equal(
            "102",
            paymentJson.RootElement.GetProperty("items")[0].GetProperty("id").GetString());
    }

    [Theory]
    [InlineData("/api/v1/payables?page=0")]
    [InlineData("/api/v1/payables?pageSize=101")]
    [InlineData("/api/v1/payables?status=invalid")]
    [InlineData("/api/v1/payables?dueFrom=31-12-2026")]
    [InlineData("/api/v1/payables?dueFrom=2026-02-01&dueTo=2026-01-01")]
    [InlineData("/api/v1/payables?paymentFrom=invalid")]
    [InlineData("/api/v1/payables?paymentFrom=2026-02-01&paymentTo=2026-01-01")]
    [InlineData("/api/v1/receivables?dueTo=invalid")]
    [InlineData("/api/v1/receivables?search=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task InvalidFiltersAreRejected(string url)
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FinanceEndpointsRequireViewPermission()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.GetAsync("/api/v1/payables");
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var forbidden = CreateAuthorizedClient("TAG:1001");
        using var payablesForbidden = await forbidden.GetAsync("/api/v1/payables");
        Assert.Equal(HttpStatusCode.Forbidden, payablesForbidden.StatusCode);

        using var receivablesForbidden = await forbidden.GetAsync("/api/v1/receivables");
        Assert.Equal(HttpStatusCode.Forbidden, receivablesForbidden.StatusCode);
    }

    [Fact]
    public async Task FinanceEndpointsRequireActorClaims()
    {
        using var anonymous = CreateAuthorizedClient("TAG:1011", includeActorClaims: false);

        using var list = await anonymous.GetAsync("/api/v1/payables");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Contains(
            "ACTOR_NOT_IDENTIFIED",
            await list.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var detail = await anonymous.GetAsync("/api/v1/payables/301");
        Assert.Equal(HttpStatusCode.Forbidden, detail.StatusCode);

        using var creator = CreateAuthorizedClient(
            FinanceEndpoint.CreatePayableTag,
            includeActorClaims: false);
        using var created = await creator.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        Assert.Equal(HttpStatusCode.Forbidden, created.StatusCode);

        using var updater = CreateAuthorizedClient(
            FinanceEndpoint.UpdatePayableTag,
            includeActorClaims: false);
        using var updated = await updater.PutAsJsonAsync(
            "/api/v1/payables/301",
            PayablePayload());
        Assert.Equal(HttpStatusCode.Forbidden, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(
            FinanceEndpoint.DeletePayableTag,
            includeActorClaims: false);
        using var deleted = await deleter.DeleteAsync("/api/v1/payables/301");
        Assert.Equal(HttpStatusCode.Forbidden, deleted.StatusCode);

        using var consolidator = CreateAuthorizedClient(
            FinanceEndpoint.ConsolidatePayableTag,
            includeActorClaims: false);
        using var consolidated = await consolidator.PostAsync(
            "/api/v1/payables/301/consolidate",
            null);
        Assert.Equal(HttpStatusCode.Forbidden, consolidated.StatusCode);

        using var reopened = await consolidator.PostAsync("/api/v1/payables/302/reopen", null);
        Assert.Equal(HttpStatusCode.Forbidden, reopened.StatusCode);
    }

    [Fact]
    public async Task EntriesAreScopedToTheCompanyOfTheToken()
    {
        using var otherCompany = CreateAuthorizedClient("TAG:1011", companyId: "2");

        using var list = await otherCompany.GetAsync("/api/v1/payables");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(0, listJson.RootElement.GetProperty("totalCount").GetInt64());

        using var detail = await otherCompany.GetAsync("/api/v1/payables/301");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        using var editor = CreateAuthorizedClient(
            FinanceEndpoint.UpdatePayableTag,
            companyId: "2");
        using var updated = await editor.PutAsJsonAsync("/api/v1/payables/301", PayablePayload());
        Assert.Equal(HttpStatusCode.NotFound, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(FinanceEndpoint.DeletePayableTag, companyId: "2");
        using var deleted = await deleter.DeleteAsync("/api/v1/payables/301");
        Assert.Equal(HttpStatusCode.NotFound, deleted.StatusCode);

        using var consolidator = CreateAuthorizedClient(
            FinanceEndpoint.ConsolidatePayableTag,
            companyId: "2");
        using var consolidated = await consolidator.PostAsync(
            "/api/v1/payables/301/consolidate",
            null);
        Assert.Equal(HttpStatusCode.NotFound, consolidated.StatusCode);

        using var installer = CreateAuthorizedClient(
            FinanceEndpoint.InstallmentsPayableTag,
            companyId: "2");
        using var installments = await installer.PostAsJsonAsync(
            "/api/v1/payables/301/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.NotFound, installments.StatusCode);

        using var owned = CreateAuthorizedClient("TAG:1011");
        using var ownedDetail = await owned.GetAsync("/api/v1/payables/301");
        Assert.Equal(HttpStatusCode.OK, ownedDetail.StatusCode);
    }

    [Fact]
    public void FinanceQueriesStayReadOnlyAndParameterized()
    {
        foreach (var sql in new[]
                 {
                     MySqlFinanceRepository.PayableSelectSql,
                     MySqlFinanceRepository.PayableCountSql,
                     MySqlFinanceRepository.PayableSummarySql,
                     MySqlFinanceRepository.ReceivableSelectSql,
                     MySqlFinanceRepository.ReceivableCountSql,
                     MySqlFinanceRepository.ReceivableSummarySql
                 })
        {
            Assert.DoesNotContain("INSERT", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("UPDATE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DELETE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("@companyId", sql, StringComparison.Ordinal);
            Assert.Contains("@status", sql, StringComparison.Ordinal);
            Assert.Contains("@pattern", sql, StringComparison.Ordinal);
            Assert.Contains("@dueFrom", sql, StringComparison.Ordinal);
            Assert.Contains("@dueTo", sql, StringComparison.Ordinal);
            Assert.Contains("@paymentFrom", sql, StringComparison.Ordinal);
            Assert.Contains("@paymentTo", sql, StringComparison.Ordinal);
        }

        Assert.Contains("FROM contas_pagar AS c", MySqlFinanceRepository.PayableSelectSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN fornecedor", MySqlFinanceRepository.PayableSelectSql, StringComparison.Ordinal);
        Assert.Contains("VLACRESC", MySqlFinanceRepository.PayableSelectSql, StringComparison.Ordinal);
        Assert.Contains("c.VLCONTA, c.VLDESC, c.VLACRESC", MySqlFinanceRepository.PayableSelectSql, StringComparison.Ordinal);
        Assert.Contains("AS TOTPARC", MySqlFinanceRepository.PayableSelectSql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @pageSize OFFSET @offset", MySqlFinanceRepository.PayableSelectSql, StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY c.DTVENC DESC, f.NMFANTASIA, c.PARCINI",
            MySqlFinanceRepository.PayableSelectSql,
            StringComparison.Ordinal);

        Assert.Contains("FROM contas_receber AS c", MySqlFinanceRepository.ReceivableSelectSql, StringComparison.Ordinal);
        Assert.Contains("INNER JOIN cliente", MySqlFinanceRepository.ReceivableSelectSql, StringComparison.Ordinal);
        Assert.Contains("c.VLCONTA, c.VLDESC, c.VLACRES", MySqlFinanceRepository.ReceivableSelectSql, StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY c.DTVENC DESC, k.NMCLIENTE, c.PARCINI",
            MySqlFinanceRepository.ReceivableSelectSql,
            StringComparison.Ordinal);
        Assert.Contains("VLACRES,", MySqlFinanceRepository.ReceivableTotalExpression, StringComparison.Ordinal);
        Assert.DoesNotContain("VLACRESC", MySqlFinanceRepository.ReceivableTotalExpression, StringComparison.Ordinal);
        Assert.Contains("WHERE c.IDEMPRESA = @companyId", MySqlFinanceRepository.PayableCountSql, StringComparison.Ordinal);
        Assert.Contains("WHERE c.IDEMPRESA = @companyId", MySqlFinanceRepository.ReceivableCountSql, StringComparison.Ordinal);

        Assert.Contains("CURDATE()", MySqlFinanceRepository.PayableSummarySql, StringComparison.Ordinal);
        Assert.Contains("CURDATE()", MySqlFinanceRepository.ReceivableSummarySql, StringComparison.Ordinal);
        Assert.Equal(
            "(SELECT COUNT(*) FROM contas_pagar AS x WHERE x.IDCONTAPAI = COALESCE(c.IDCONTAPAI, c.IDCONTAPAG))",
            MySqlFinanceRepository.TotalInstallmentsSql("contas_pagar", "IDCONTAPAI", "IDCONTAPAG"));
    }

    [Fact]
    public void FinanceHelpersValidateInputs()
    {
        Assert.Equal("%a\\%\\_\\\\b%", MySqlFinanceRepository.BuildSearchPattern(" a%_\\b "));
        Assert.Null(MySqlFinanceRepository.BuildSearchPattern("  "));
        Assert.Equal("pending", MySqlFinanceRepository.MapStatus(1));
        Assert.Equal("consolidated", MySqlFinanceRepository.MapStatus(2));
        Assert.Equal("unknown", MySqlFinanceRepository.MapStatus(null));
        Assert.Equal("eventual", MySqlFinanceRepository.MapKind(1));
        Assert.Equal("fixed", MySqlFinanceRepository.MapKind(2));
        Assert.Equal("unknown", MySqlFinanceRepository.MapKind(9));

        var query = FinanceEndpoint.TryBuildQuery(
            "  term ",
            "consolidated",
            "2026-01-01",
            "2026-01-31",
            "2026-02-01",
            "2026-02-28",
            2,
            30,
            out var errors);
        Assert.Empty(errors);
        Assert.NotNull(query);
        Assert.Equal("term", query!.Search);
        Assert.Equal(2, query.Status);
        Assert.Equal(new DateOnly(2026, 1, 1), query.DueFrom);
        Assert.Equal(new DateOnly(2026, 1, 31), query.DueTo);
        Assert.Equal(new DateOnly(2026, 2, 1), query.PaymentFrom);
        Assert.Equal(new DateOnly(2026, 2, 28), query.PaymentTo);

        var allStatus = FinanceEndpoint.TryBuildQuery(
            null, "all", null, null, null, null, 1, 20, out _);
        Assert.Null(allStatus!.Status);

        var invalidPaymentRange = FinanceEndpoint.TryBuildQuery(
            null, null, null, null, "2026-02-01", "2026-01-01", 1, 20, out var rangeErrors);
        Assert.Null(invalidPaymentRange);
        Assert.Contains("paymentTo", rangeErrors.Keys);
    }

    [Fact]
    public async Task DetailsReturnFullEntryForBothResources()
    {
        using var client = CreateAuthorizedClient("TAG:1011");

        using var payable = await client.GetAsync("/api/v1/payables/301");
        var body = await payable.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, payable.StatusCode);
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal(
            new[]
            {
                "id", "parentId", "partyId", "description", "baseAmount", "discountAmount",
                "additionAmount", "totalAmount", "accountPlanId", "categoryId", "notes",
                "invoiceNumber", "invoiceDate", "dueDate", "paymentDate", "installment",
                "status", "kind", "companyId"
            },
            root.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.Equal("301", root.GetProperty("id").GetString());
        Assert.Equal("11", root.GetProperty("partyId").GetString());
        Assert.Equal(105m, root.GetProperty("totalAmount").GetDecimal());
        Assert.Equal("pending", root.GetProperty("status").GetString());

        using var receivable = await client.GetAsync("/api/v1/receivables/401");
        Assert.Equal(HttpStatusCode.OK, receivable.StatusCode);

        using var missing = await client.GetAsync("/api/v1/payables/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalid = await client.GetAsync("/api/v1/payables/abc");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task LookupsReturnOnlyThePartiesOfTheRequestedKind()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.GetAsync("/api/v1/payables/lookups");
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var client = CreateAuthorizedClient("TAG:1011");

        using var payableResponse = await client.GetAsync("/api/v1/payables/lookups");
        Assert.Equal(HttpStatusCode.OK, payableResponse.StatusCode);
        using var payableJson = JsonDocument.Parse(await payableResponse.Content.ReadAsStringAsync());
        var payable = payableJson.RootElement;
        Assert.Equal(1, payable.GetProperty("parties").GetArrayLength());
        Assert.Equal("Supplier One", payable.GetProperty("parties")[0].GetProperty("name").GetString());
        Assert.False(payable.TryGetProperty("suppliers", out _));
        Assert.False(payable.TryGetProperty("customers", out _));
        Assert.Equal(1, payable.GetProperty("categories").GetArrayLength());
        Assert.Equal(1, payable.GetProperty("accounts").GetArrayLength());

        using var receivableResponse = await client.GetAsync("/api/v1/receivables/lookups");
        Assert.Equal(HttpStatusCode.OK, receivableResponse.StatusCode);
        using var receivableJson = JsonDocument.Parse(await receivableResponse.Content.ReadAsStringAsync());
        var receivable = receivableJson.RootElement;
        Assert.Equal(1, receivable.GetProperty("parties").GetArrayLength());
        Assert.Equal(
            "Customer One",
            receivable.GetProperty("parties")[0].GetProperty("name").GetString());
        Assert.Equal(1, receivable.GetProperty("categories").GetArrayLength());
        Assert.Equal(1, receivable.GetProperty("accounts").GetArrayLength());

        using var removed = await client.GetAsync("/api/v1/finance/lookups");
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
    }

    [Fact]
    public async Task CreatePayableRequiresCreatePermissionAndPersists()
    {
        using var anonymous = _factory.CreateClient();
        using var withoutToken = await anonymous.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreatePayableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        var body = await created.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var json = JsonDocument.Parse(body);
        var id = json.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));

        using var reader = CreateAuthorizedClient("TAG:1011");
        using var fetched = await reader.GetAsync($"/api/v1/payables/{id}");
        using var fetchedJson = JsonDocument.Parse(await fetched.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal("1", fetchedJson.RootElement.GetProperty("companyId").GetString());
        Assert.Equal(10.5m, fetchedJson.RootElement.GetProperty("totalAmount").GetDecimal());

        using var deleter = CreateAuthorizedClient(FinanceEndpoint.DeletePayableTag);
        using var deleted = await deleter.DeleteAsync($"/api/v1/payables/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task CreateValidatesPayloadAndReferences()
    {
        using var client = CreateAuthorizedClient(FinanceEndpoint.CreatePayableTag);
        var invalidPayloads = new object[]
        {
            PayablePayload(description: ""),
            PayablePayload(baseAmount: -1m),
            PayablePayload(partyId: "abc"),
            PayablePayload(partyId: "999"),
            PayablePayload(categoryId: "999"),
            PayablePayload(accountPlanId: "0"),
            PayablePayload(accountPlanId: "999"),
            PayablePayload(kind: "weird")
        };

        foreach (var payload in invalidPayloads)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/payables", payload);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task UpdatePayableRequiresPermissionAndBlocksConsolidated()
    {
        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreatePayableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetString()!;

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PutAsJsonAsync($"/api/v1/payables/{id}", PayablePayload());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var editor = CreateAuthorizedClient(FinanceEndpoint.UpdatePayableTag);
        using var updated = await editor.PutAsJsonAsync(
            $"/api/v1/payables/{id}",
            PayablePayload(description: "Updated payable", baseAmount: 77.25m));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var reader = CreateAuthorizedClient("TAG:1011");
        using var fetched = await reader.GetAsync($"/api/v1/payables/{id}");
        using var fetchedJson = JsonDocument.Parse(await fetched.Content.ReadAsStringAsync());
        Assert.Equal("Updated payable", fetchedJson.RootElement.GetProperty("description").GetString());
        Assert.Equal(77.25m, fetchedJson.RootElement.GetProperty("totalAmount").GetDecimal());

        using var consolidated = await editor.PutAsJsonAsync("/api/v1/payables/302", PayablePayload());
        Assert.Equal(HttpStatusCode.Conflict, consolidated.StatusCode);

        using var missing = await editor.PutAsJsonAsync("/api/v1/payables/999", PayablePayload());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var deleter = CreateAuthorizedClient(FinanceEndpoint.DeletePayableTag);
        using var deleted = await deleter.DeleteAsync($"/api/v1/payables/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task DeletePayableRequiresPermissionAndBlocksConsolidated()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        var forbidden = await viewer.DeleteAsync("/api/v1/payables/301");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var deleter = CreateAuthorizedClient(FinanceEndpoint.DeletePayableTag);
        using var consolidated = await deleter.DeleteAsync("/api/v1/payables/302");
        Assert.Equal(HttpStatusCode.Conflict, consolidated.StatusCode);

        using var missing = await deleter.DeleteAsync("/api/v1/payables/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreatePayableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetString()!;

        using var deleted = await deleter.DeleteAsync($"/api/v1/payables/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task ReceivableCrudUsesReceivableTags()
    {
        using var wrongTag = CreateAuthorizedClient(FinanceEndpoint.CreatePayableTag);
        using var wrong = await wrongTag.PostAsJsonAsync("/api/v1/receivables", PayablePayload());
        Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);

        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreateReceivableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/receivables", PayablePayload());
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetString()!;
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var editor = CreateAuthorizedClient(FinanceEndpoint.UpdateReceivableTag);
        using var updated = await editor.PutAsJsonAsync(
            $"/api/v1/receivables/{id}",
            PayablePayload(description: "Updated receivable"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using var deleter = CreateAuthorizedClient(FinanceEndpoint.DeleteReceivableTag);
        using var deleted = await deleter.DeleteAsync($"/api/v1/receivables/{id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var consolidated = await deleter.DeleteAsync("/api/v1/receivables/402");
        Assert.Equal(HttpStatusCode.Conflict, consolidated.StatusCode);
    }

    [Fact]
    public async Task ConsolidateAndReopenPayablesUseLegacyTag()
    {
        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreatePayableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/payables", PayablePayload());
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetString()!;

        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PostAsync($"/api/v1/payables/{id}/consolidate", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var consolidator = CreateAuthorizedClient(FinanceEndpoint.ConsolidatePayableTag);
        using var consolidated = await consolidator.PostAsync($"/api/v1/payables/{id}/consolidate", null);
        Assert.Equal(HttpStatusCode.OK, consolidated.StatusCode);
        using var consolidatedJson = JsonDocument.Parse(await consolidated.Content.ReadAsStringAsync());
        var body = consolidatedJson.RootElement;
        Assert.Equal("consolidated", body.GetProperty("status").GetString());
        Assert.Equal("2026-01-25", body.GetProperty("paymentDate").GetString());
        Assert.Equal("990001", body.GetProperty("accountingEntryId").GetString());

        using var again = await consolidator.PostAsync($"/api/v1/payables/{id}/consolidate", null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains(
            "FINANCE_ENTRY_ALREADY_CONSOLIDATED",
            await again.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var reopened = await consolidator.PostAsync($"/api/v1/payables/{id}/reopen", null);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
        using var reopenedJson = JsonDocument.Parse(await reopened.Content.ReadAsStringAsync());
        Assert.Equal("pending", reopenedJson.RootElement.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, reopenedJson.RootElement.GetProperty("paymentDate").ValueKind);
        Assert.Equal(
            JsonValueKind.Null,
            reopenedJson.RootElement.GetProperty("accountingEntryId").ValueKind);

        using var reopenAgain = await consolidator.PostAsync($"/api/v1/payables/{id}/reopen", null);
        Assert.Equal(HttpStatusCode.Conflict, reopenAgain.StatusCode);
        Assert.Contains(
            "FINANCE_ENTRY_NOT_CONSOLIDATED",
            await reopenAgain.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await consolidator.PostAsync("/api/v1/payables/999/consolidate", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalid = await consolidator.PostAsync("/api/v1/payables/abc/consolidate", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task ConsolidateAndReopenReceivablesUseReceivableTag()
    {
        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreateReceivableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/receivables", PayablePayload());
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetString()!;

        using var wrong = CreateAuthorizedClient(FinanceEndpoint.ConsolidatePayableTag);
        using var forbidden = await wrong.PostAsync($"/api/v1/receivables/{id}/consolidate", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var consolidator = CreateAuthorizedClient(FinanceEndpoint.ConsolidateReceivableTag);
        using var consolidated = await consolidator.PostAsync($"/api/v1/receivables/{id}/consolidate", null);
        Assert.Equal(HttpStatusCode.OK, consolidated.StatusCode);

        using var reopened = await consolidator.PostAsync($"/api/v1/receivables/{id}/reopen", null);
        Assert.Equal(HttpStatusCode.OK, reopened.StatusCode);
    }

    [Fact]
    public async Task CreateInstallmentsRequiresPermissionAndChecksTheGroup()
    {
        using var viewer = CreateAuthorizedClient("TAG:1011");
        using var forbidden = await viewer.PostAsJsonAsync(
            "/api/v1/payables/301/installments",
            new { installments = 2 });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var installer = CreateAuthorizedClient(FinanceEndpoint.InstallmentsPayableTag);
        using var created = await installer.PostAsJsonAsync(
            "/api/v1/payables/301/installments",
            new { installments = 2 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var body = createdJson.RootElement;
        Assert.Equal("301", body.GetProperty("parentId").GetString());
        Assert.Equal(2, body.GetProperty("created").GetInt32());
        Assert.Equal(4, body.GetProperty("totalInstallments").GetInt32());

        using var child = await installer.PostAsJsonAsync(
            "/api/v1/payables/303/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.Conflict, child.StatusCode);
        Assert.Contains(
            "FINANCE_INSTALLMENT_NOT_ROOT",
            await child.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var locked = await installer.PostAsJsonAsync(
            "/api/v1/payables/304/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Contains(
            "FINANCE_INSTALLMENT_LOCKED",
            await locked.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);

        using var missing = await installer.PostAsJsonAsync(
            "/api/v1/payables/999/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        foreach (var invalid in new[] { 0, -1, 61 })
        {
            using var bad = await installer.PostAsJsonAsync(
                "/api/v1/payables/301/installments",
                new { installments = invalid });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }
    }

    [Fact]
    public async Task CreateInstallmentsUsesReceivableTag()
    {
        using var creator = CreateAuthorizedClient(FinanceEndpoint.CreateReceivableTag);
        using var created = await creator.PostAsJsonAsync("/api/v1/receivables", PayablePayload());
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetString()!;

        using var wrong = CreateAuthorizedClient(FinanceEndpoint.InstallmentsPayableTag);
        using var forbidden = await wrong.PostAsJsonAsync(
            $"/api/v1/receivables/{id}/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var installer = CreateAuthorizedClient(FinanceEndpoint.InstallmentsReceivableTag);
        using var installments = await installer.PostAsJsonAsync(
            $"/api/v1/receivables/{id}/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.Created, installments.StatusCode);
        using var installmentsJson = JsonDocument.Parse(await installments.Content.ReadAsStringAsync());
        Assert.Equal(2, installmentsJson.RootElement.GetProperty("totalInstallments").GetInt32());
    }

    [Fact]
    public void FinanceWriteQueriesAreParameterized()
    {
        foreach (var sql in new[]
                 {
                     MySqlFinanceRepository.PayableInsertSql,
                     MySqlFinanceRepository.ReceivableInsertSql,
                     MySqlFinanceRepository.PayableUpdateSql,
                     MySqlFinanceRepository.ReceivableUpdateSql
                 })
        {
            Assert.Contains("@id", sql, StringComparison.Ordinal);
            Assert.Contains("@partyId", sql, StringComparison.Ordinal);
            Assert.Contains("@description", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("'", sql, StringComparison.Ordinal);
        }

        Assert.Contains("IDEMPRESA", MySqlFinanceRepository.PayableInsertSql, StringComparison.Ordinal);
        Assert.Contains("DTCAD", MySqlFinanceRepository.PayableInsertSql, StringComparison.Ordinal);
        Assert.Contains("CURDATE()", MySqlFinanceRepository.PayableInsertSql, StringComparison.Ordinal);
        Assert.Contains("STCONTA, PARCINI, DTVENC", MySqlFinanceRepository.PayableInsertSql, StringComparison.Ordinal);
        Assert.Contains("VLACRES = @additionAmount", MySqlFinanceRepository.ReceivableUpdateSql, StringComparison.Ordinal);
        Assert.StartsWith("DELETE FROM contas_pagar", MySqlFinanceRepository.PayableDeleteSql, StringComparison.Ordinal);
        Assert.StartsWith("DELETE FROM contas_receber", MySqlFinanceRepository.ReceivableDeleteSql, StringComparison.Ordinal);
        Assert.Equal("SELECT UUID_SHORT()", MySqlFinanceRepository.UuidSql);
        Assert.DoesNotContain("INSERT", MySqlFinanceRepository.PayableDetailsSql, StringComparison.OrdinalIgnoreCase);

        foreach (var sql in new[]
                 {
                     MySqlFinanceRepository.AccountingEntryInsertSql,
                     MySqlFinanceRepository.AccountingEntryDeleteSql,
                     MySqlFinanceRepository.PayableConsolidateSql,
                     MySqlFinanceRepository.ReceivableConsolidateSql,
                     MySqlFinanceRepository.PayableReopenSql,
                     MySqlFinanceRepository.ReceivableReopenSql,
                     MySqlFinanceRepository.PayableInstallmentInsertSql,
                     MySqlFinanceRepository.ReceivableInstallmentInsertSql,
                     MySqlFinanceRepository.BalanceUpdateSql,
                     MySqlFinanceRepository.BalanceInsertSql
                 })
        {
            Assert.DoesNotContain("'", sql, StringComparison.Ordinal);
            Assert.Contains("@", sql, StringComparison.Ordinal);
        }

        Assert.Contains("STCONTA = 2", MySqlFinanceRepository.PayableConsolidateSql, StringComparison.Ordinal);
        Assert.Contains("IDLANC = @lancId", MySqlFinanceRepository.ReceivableConsolidateSql, StringComparison.Ordinal);
        Assert.Contains("STCONTA = 1", MySqlFinanceRepository.PayableReopenSql, StringComparison.Ordinal);
        Assert.Contains("IDLANC = NULL", MySqlFinanceRepository.ReceivableReopenSql, StringComparison.Ordinal);
        Assert.Contains("STLANC", MySqlFinanceRepository.AccountingEntryInsertSql, StringComparison.Ordinal);
        Assert.Contains("planoconta_saldo", MySqlFinanceRepository.BalanceInsertSql, StringComparison.Ordinal);
        Assert.Contains("PARCINI", MySqlFinanceRepository.PayableInstallmentInsertSql, StringComparison.Ordinal);
        Assert.Contains("VLACRES,", MySqlFinanceRepository.ReceivableInstallmentInsertSql, StringComparison.Ordinal);
        Assert.DoesNotContain("VLACRESC", MySqlFinanceRepository.ReceivableInstallmentInsertSql, StringComparison.Ordinal);
    }

    private HttpClient CreateAuthorizedClient(
        string permission,
        string companyId = "1",
        bool includeActorClaims = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(permission, companyId, includeActorClaims));
        return client;
    }

    private static object PayablePayload(
        string partyId = "11",
        string description = "Synthetic payable",
        decimal baseAmount = 10.5m,
        string categoryId = "31",
        string? accountPlanId = "21",
        string kind = "eventual") => new
    {
        partyId,
        description,
        baseAmount,
        discountAmount = 0m,
        additionAmount = 0m,
        categoryId,
        accountPlanId,
        dueDate = "2026-02-10",
        notes = "Synthetic note",
        invoiceNumber = "NF-1",
        invoiceDate = "2026-02-01",
        kind
    };

    private static string CreateToken(
        string permission,
        string companyId = "1",
        bool includeActorClaims = true)
    {
        var claims = new List<Claim>
        {
            new("permission", permission)
        };
        if (includeActorClaims)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, "9"));
            claims.Add(new Claim("company_id", companyId));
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

internal sealed class TestFinanceRepository : IFinanceRepository
{
    private static readonly FinanceEntry[] Payables =
    [
        new(
            "101",
            new DateOnly(2026, 1, 10),
            null,
            "Supplier One",
            "First payable",
            1,
            1,
            150.50m,
            0m,
            0m,
            150.50m,
            "Expense",
            "General",
            "pending",
            "eventual",
            new DateOnly(2026, 1, 5),
            "101"),
        new(
            "102",
            new DateOnly(2026, 2, 15),
            new DateOnly(2026, 2, 10),
            "Supplier Two",
            "Second payable",
            2,
            2,
            99.00m,
            0m,
            0m,
            99.00m,
            "Expense",
            "General",
            "consolidated",
            "fixed",
            new DateOnly(2026, 1, 20),
            "102")
    ];

    private static readonly FinanceEntry[] Receivables =
    [
        new(
            "201",
            new DateOnly(2026, 3, 5),
            new DateOnly(2026, 3, 4),
            "Customer One",
            "First receivable",
            1,
            1,
            40.00m,
            0m,
            0m,
            40.00m,
            "Revenue",
            "General",
            "consolidated",
            "eventual",
            new DateOnly(2026, 2, 25),
            "201")
    ];

    public Task<FinancePage> GetPayablesAsync(
        long companyId,
        FinanceQuery query,
        CancellationToken cancellationToken)
    {
        var filtered = Filter(Payables, query, companyId);
        return Task.FromResult(BuildPage(filtered, query));
    }

    public Task<FinancePage> GetReceivablesAsync(
        long companyId,
        FinanceQuery query,
        CancellationToken cancellationToken)
    {
        var filtered = Filter(Receivables, query, companyId);
        return Task.FromResult(BuildPage(filtered, query));
    }

    private readonly Dictionary<string, FinanceEntryDetails> _payableDetails = new()
    {
        ["301"] = new(
            "301", "301", "11", "Detail payable", 100m, 5m, 10m, 105m, "21", "31",
            "note", "NF-9", new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 15), null,
            1, "pending", "eventual", "1"),
        ["302"] = new(
            "302", "302", "11", "Consolidated payable", 50m, 0m, 0m, 50m, null, "31",
            null, null, null, new DateOnly(2026, 1, 20), new DateOnly(2026, 1, 19),
            1, "consolidated", "eventual", "1"),
        ["303"] = new(
            "303", "301", "11", "Child payable", 100m, 5m, 10m, 105m, "21", "31",
            null, null, null, new DateOnly(2026, 2, 15), null,
            2, "pending", "eventual", "1"),
        ["304"] = new(
            "304", "304", "11", "Locked group payable", 10m, 0m, 0m, 10m, null, "31",
            null, null, null, new DateOnly(2026, 3, 15), null,
            1, "pending", "eventual", "1"),
        ["305"] = new(
            "305", "304", "11", "Locked group child", 10m, 0m, 0m, 10m, null, "31",
            null, null, null, new DateOnly(2026, 4, 15), new DateOnly(2026, 4, 14),
            2, "consolidated", "eventual", "1")
    };

    private readonly Dictionary<string, FinanceEntryDetails> _receivableDetails = new()
    {
        ["401"] = new(
            "401", "401", "12", "Detail receivable", 30m, 0m, 0m, 30m, null, "31",
            null, null, null, new DateOnly(2026, 1, 15), null,
            1, "pending", "eventual", "1"),
        ["402"] = new(
            "402", "402", "12", "Consolidated receivable", 40m, 0m, 0m, 40m, null, "31",
            null, null, null, new DateOnly(2026, 1, 15), new DateOnly(2026, 1, 14),
            1, "consolidated", "eventual", "1")
    };

    private int _nextId = 9000;

    public Task<FinanceEntryDetails?> GetDetailsAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        var source = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        source.TryGetValue(id.ToString(CultureInfo.InvariantCulture), out var details);
        return Task.FromResult(
            details is null || details.CompanyId != companyId.ToString(CultureInfo.InvariantCulture)
                ? null
                : details);
    }

    public Task<FinanceLookups> GetLookupsAsync(
        FinanceKind kind,
        CancellationToken cancellationToken) =>
        Task.FromResult(new FinanceLookups(
            [kind == FinanceKind.Payable
                ? new FinanceLookupItem("11", "Supplier One")
                : new FinanceLookupItem("12", "Customer One")],
            [new FinanceLookupItem("31", "General")],
            [new FinanceLookupItem("21", "Expense")]));

    public Task<FinanceWriteResult> CreateAsync(
        FinanceKind kind,
        FinanceEntryInput input,
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        var validation = ValidateReferences(input);
        if (validation != FinanceWriteOutcome.Success)
        {
            return Task.FromResult(new FinanceWriteResult(validation, null));
        }

        var id = (++_nextId).ToString(CultureInfo.InvariantCulture);
        var details = ToDetails(id, input, "pending", companyId);
        var target = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        target[id] = details;
        return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.Success, id));
    }

    public Task<FinanceWriteResult> UpdateAsync(
        FinanceKind kind,
        long companyId,
        long id,
        FinanceEntryInput input,
        CancellationToken cancellationToken)
    {
        var target = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        var key = id.ToString(CultureInfo.InvariantCulture);
        if (!target.TryGetValue(key, out var existing)
            || existing.CompanyId != companyId.ToString(CultureInfo.InvariantCulture))
        {
            return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.NotFound, null));
        }

        if (existing.Status == "consolidated")
        {
            return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.Consolidated, null));
        }

        var validation = ValidateReferences(input);
        if (validation != FinanceWriteOutcome.Success)
        {
            return Task.FromResult(new FinanceWriteResult(validation, null));
        }

        target[key] = ToDetails(key, input, existing.Status, 1);
        return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.Success, key));
    }

    public Task<FinanceWriteResult> DeleteAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        var target = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        var key = id.ToString(CultureInfo.InvariantCulture);
        if (!target.TryGetValue(key, out var existing)
            || existing.CompanyId != companyId.ToString(CultureInfo.InvariantCulture))
        {
            return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.NotFound, null));
        }

        if (existing.Status == "consolidated")
        {
            return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.Consolidated, null));
        }

        target.Remove(key);
        return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.Success, key));
    }

    public Task<FinanceWriteResult> ConsolidateAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        var target = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        var key = id.ToString(CultureInfo.InvariantCulture);
        if (!target.TryGetValue(key, out var existing)
            || existing.CompanyId != companyId.ToString(CultureInfo.InvariantCulture))
        {
            return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.NotFound, null));
        }

        if (existing.Status == "consolidated")
        {
            return Task.FromResult(
                new FinanceWriteResult(FinanceWriteOutcome.AlreadyConsolidated, null));
        }

        var paymentDate = new DateOnly(2026, 1, 25);
        target[key] = existing with { Status = "consolidated", PaymentDate = paymentDate };
        return Task.FromResult(new FinanceWriteResult(
            FinanceWriteOutcome.Success,
            key,
            paymentDate,
            "990001"));
    }

    public Task<FinanceWriteResult> ReopenAsync(
        FinanceKind kind,
        long companyId,
        long id,
        CancellationToken cancellationToken)
    {
        var target = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        var key = id.ToString(CultureInfo.InvariantCulture);
        if (!target.TryGetValue(key, out var existing)
            || existing.CompanyId != companyId.ToString(CultureInfo.InvariantCulture))
        {
            return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.NotFound, null));
        }

        if (existing.Status != "consolidated")
        {
            return Task.FromResult(
                new FinanceWriteResult(FinanceWriteOutcome.NotConsolidated, null));
        }

        target[key] = existing with { Status = "pending", PaymentDate = null };
        return Task.FromResult(new FinanceWriteResult(FinanceWriteOutcome.Success, key));
    }

    public Task<FinanceInstallmentResult> CreateInstallmentsAsync(
        FinanceKind kind,
        long companyId,
        long id,
        int installments,
        long userId,
        CancellationToken cancellationToken)
    {
        var target = kind == FinanceKind.Payable ? _payableDetails : _receivableDetails;
        var key = id.ToString(CultureInfo.InvariantCulture);
        if (!target.TryGetValue(key, out var root)
            || root.CompanyId != companyId.ToString(CultureInfo.InvariantCulture))
        {
            return Task.FromResult(new FinanceInstallmentResult(FinanceWriteOutcome.NotFound, null, 0, 0));
        }

        if (root.ParentId != key)
        {
            return Task.FromResult(
                new FinanceInstallmentResult(FinanceWriteOutcome.InstallmentNotRoot, null, 0, 0));
        }

        if (target.Values.Any(item => item.ParentId == key && item.Status == "consolidated"))
        {
            return Task.FromResult(
                new FinanceInstallmentResult(FinanceWriteOutcome.InstallmentLocked, null, 0, 0));
        }

        var groupSize = target.Values.Count(item => item.ParentId == key);
        for (var index = 1; index <= installments; index++)
        {
            var newKey = (++_nextId).ToString(CultureInfo.InvariantCulture);
            target[newKey] = root with
            {
                Id = newKey,
                ParentId = key,
                Installment = groupSize + index,
                Status = "pending",
                PaymentDate = null,
            };
        }

        return Task.FromResult(new FinanceInstallmentResult(
            FinanceWriteOutcome.Success,
            key,
            installments,
            groupSize + installments));
    }

    private static FinanceWriteOutcome ValidateReferences(FinanceEntryInput input)
    {
        if (input.PartyId is not (11 or 12))
        {
            return FinanceWriteOutcome.InvalidParty;
        }

        if (input.CategoryId != 31)
        {
            return FinanceWriteOutcome.InvalidCategory;
        }

        if (input.AccountPlanId is long accountPlanId && accountPlanId != 21)
        {
            return FinanceWriteOutcome.InvalidAccountPlan;
        }

        return FinanceWriteOutcome.Success;
    }

    private static FinanceEntryDetails ToDetails(
        string id,
        FinanceEntryInput input,
        string status,
        long companyId)
    {
        var kind = input.Kind == 2 ? "fixed" : "eventual";
        var total = Math.Round(
            input.BaseAmount + input.AdditionAmount - input.DiscountAmount,
            2);
        return new FinanceEntryDetails(
            id,
            id,
            input.PartyId.ToString(CultureInfo.InvariantCulture),
            input.Description,
            input.BaseAmount,
            input.DiscountAmount,
            input.AdditionAmount,
            total,
            input.AccountPlanId?.ToString(CultureInfo.InvariantCulture),
            input.CategoryId.ToString(CultureInfo.InvariantCulture),
            input.Notes,
            input.InvoiceNumber,
            input.InvoiceDate,
            input.DueDate,
            null,
            1,
            status,
            kind,
            companyId.ToString(CultureInfo.InvariantCulture));
    }

    private static FinanceEntry[] Filter(
        FinanceEntry[] source,
        FinanceQuery query,
        long companyId)
    {
        if (companyId != 1)
        {
            return [];
        }

        IEnumerable<FinanceEntry> filtered = source;
        if (query.Status is int status)
        {
            var expected = MySqlFinanceRepository.MapStatus(status);
            filtered = filtered.Where(item => item.Status == expected);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            filtered = filtered.Where(item =>
                item.Description.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                || item.PartyName.Contains(query.Search, StringComparison.OrdinalIgnoreCase));
        }

        if (query.DueFrom is DateOnly from)
        {
            filtered = filtered.Where(item => item.DueDate >= from);
        }

        if (query.DueTo is DateOnly to)
        {
            filtered = filtered.Where(item => item.DueDate <= to);
        }

        if (query.PaymentFrom is DateOnly paymentFrom)
        {
            filtered = filtered.Where(item => item.PaymentDate >= paymentFrom);
        }

        if (query.PaymentTo is DateOnly paymentTo)
        {
            filtered = filtered.Where(item => item.PaymentDate <= paymentTo);
        }

        return filtered.ToArray();
    }

    private static FinancePage BuildPage(FinanceEntry[] items, FinanceQuery query)
    {
        var pageItems = items
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToArray();
        var totalAmount = items.Sum(item => item.TotalAmount);
        var consolidated = items
            .Where(item => item.Status == "consolidated")
            .Sum(item => item.TotalAmount);
        var summary = new FinanceSummary(
            totalAmount,
            totalAmount - consolidated,
            0m,
            consolidated);
        return new FinancePage(pageItems, query.Page, query.PageSize, items.LongLength, summary);
    }
}
