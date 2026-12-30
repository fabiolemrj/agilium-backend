using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Agilium.Authentication.Tests;

public sealed class LegacyUnavailableApiTests : IClassFixture<UnconfiguredDirectoryApiFactory>
{
    private readonly UnconfiguredDirectoryApiFactory _factory;

    public LegacyUnavailableApiTests(UnconfiguredDirectoryApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/api/v1/users")]
    [InlineData("/api/v1/users/1")]
    [InlineData("/api/v1/users/1/companies")]
    [InlineData("/api/v1/profiles")]
    [InlineData("/api/v1/profiles/1/permissions")]
    [InlineData("/api/v1/companies")]
    [InlineData("/api/v1/companies/1/users")]
    [InlineData("/api/v1/payables")]
    [InlineData("/api/v1/receivables")]
    [InlineData("/api/v1/payables/lookups")]
    [InlineData("/api/v1/receivables/lookups")]
    [InlineData("/api/v1/finance/categories")]
    [InlineData("/api/v1/finance/categories/1")]
    [InlineData("/api/v1/cash-registers")]
    [InlineData("/api/v1/cash-registers/1")]
    [InlineData("/api/v1/cash-registers/1/sales")]
    [InlineData("/api/v1/cash-registers/1/movements")]
    [InlineData("/api/v1/cash-registers/1/coins")]
    [InlineData("/api/v1/shifts")]
    [InlineData("/api/v1/shifts/open")]
    [InlineData("/api/v1/products")]
    [InlineData("/api/v1/products/lookups")]
    [InlineData("/api/v1/products/1")]
    [InlineData("/api/v1/products/1/barcodes")]
    [InlineData("/api/v1/products/1/photos")]
    [InlineData("/api/v1/products/1/photos/1/content")]
    [InlineData("/api/v1/products/1/stock-movements")]
    [InlineData("/api/v1/products/1/price-history")]
    [InlineData("/api/v1/products/1/client-prices")]
    [InlineData("/api/v1/products/1/client-lookups")]
    [InlineData("/api/v1/clients")]
    [InlineData("/api/v1/clients/1")]
    [InlineData("/api/v1/suppliers")]
    [InlineData("/api/v1/suppliers/1")]
    [InlineData("/api/v1/units")]
    [InlineData("/api/v1/units/1")]
    [InlineData("/api/v1/inventory")]
    [InlineData("/api/v1/inventory/1")]
    [InlineData("/api/v1/inventory/1/products")]
    [InlineData("/api/v1/inventory/1/movements")]
    [InlineData("/api/v1/inventory/1/composition")]
    [InlineData("/api/v1/inventory-counts")]
    [InlineData("/api/v1/inventory-counts/lookups")]
    [InlineData("/api/v1/inventory-counts/1")]
    [InlineData("/api/v1/inventory-counts/1/items")]
    [InlineData("/api/v1/inventory-counts/1/product-options")]
    [InlineData("/api/v1/losses")]
    [InlineData("/api/v1/losses/lookups")]
    [InlineData("/api/v1/losses/product-options")]
    [InlineData("/api/v1/losses/1")]
    [InlineData("/api/v1/vouchers")]
    [InlineData("/api/v1/vouchers/client-options")]
    [InlineData("/api/v1/vouchers/1")]
    [InlineData("/api/v1/vouchers/1/coupon")]
    [InlineData("/api/v1/reports/sales/simplified?dateFrom=2026-01-01&dateTo=2026-01-31")]
    [InlineData("/api/v1/reports/sales/detailed?dateFrom=2026-01-01&dateTo=2026-01-31")]
    [InlineData("/api/v1/reports/sales/lookups")]
    [InlineData("/api/v1/reports/stock-position?stockId=1")]
    [InlineData("/api/v1/reports/stock-position/lookups")]
    [InlineData("/api/v1/reports/cash-difference?dateFrom=2026-01-01&dateTo=2026-01-31")]
    [InlineData("/api/v1/reports/cash-difference/lookups")]
    [InlineData("/api/v1/sales")]
    [InlineData("/api/v1/sales/1")]
    [InlineData("/api/v1/sales/1/items")]
    [InlineData("/api/v1/sales/1/payments")]
    [InlineData("/api/v1/sales/1/fiscal")]
    [InlineData("/api/v1/sales/1/receipt")]
    [InlineData("/api/v1/returns")]
    [InlineData("/api/v1/returns/lookups")]
    [InlineData("/api/v1/returns/reasons")]
    [InlineData("/api/v1/returns/reasons/1")]
    [InlineData("/api/v1/pdvs")]
    [InlineData("/api/v1/pdvs/lookups")]
    [InlineData("/api/v1/pdvs/1")]
    [InlineData("/api/v1/currencies")]
    [InlineData("/api/v1/currencies/1")]
    [InlineData("/api/v1/employees")]
    [InlineData("/api/v1/employees/lookups")]
    [InlineData("/api/v1/employees/1")]
    [InlineData("/api/v1/returns/sales/1/items")]
    [InlineData("/api/v1/returns/1")]
    [InlineData("/api/v1/returns/1/items")]
    [InlineData("/api/v1/returns/1/sale-items")]
    [InlineData("/api/v1/returns/1/voucher")]
    [InlineData("/api/v1/purchases")]
    [InlineData("/api/v1/purchases/lookups")]
    [InlineData("/api/v1/purchases/lookups/products")]
    [InlineData("/api/v1/purchases/1")]
    [InlineData("/api/v1/purchases/1/items")]
    [InlineData("/api/v1/purchases/1/fiscal")]
    [InlineData("/api/v1/products/groups")]
    [InlineData("/api/v1/products/groups/1")]
    [InlineData("/api/v1/products/groups/1/subgroups")]
    [InlineData("/api/v1/products/departments")]
    [InlineData("/api/v1/products/departments/1")]
    [InlineData("/api/v1/products/brands")]
    [InlineData("/api/v1/products/brands/1")]
    public async Task DirectoryEndpointsReturn503WhenConnectionIsMissing(string path)
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("LEGACY_DATABASE_UNAVAILABLE", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UserWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var updated = await client.PutAsJsonAsync(
            "/api/v1/users/1",
            new
            {
                displayName = "Synthetic",
                userName = "synthetic",
                email = (string?)null,
                profileId = "1"
            });
        using var deactivated = await client.PostAsync("/api/v1/users/1/deactivate", null);
        using var activated = await client.PostAsync("/api/v1/users/1/activate", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deactivated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, activated.StatusCode);
    }

    [Fact]
    public async Task ProductWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Synthetic", classification = "1", type = 2 };

        using var created = await client.PostAsJsonAsync("/api/v1/products", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/products/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/products/1");
        using var barcodeCreated = await client.PostAsJsonAsync(
            "/api/v1/products/1/barcodes",
            new { code = "7891234567890" });
        using var barcodeDeleted = await client.DeleteAsync("/api/v1/products/1/barcodes/1");
        using var photoCreated = await client.PostAsJsonAsync(
            "/api/v1/products/1/photos",
            new { description = "Synthetic", contentBase64 = SyntheticJpegBase64 });
        using var photoUpdated = await client.PutAsJsonAsync(
            "/api/v1/products/1/photos/1",
            new { description = "Synthetic" });
        using var photoDeleted = await client.DeleteAsync("/api/v1/products/1/photos/1");
        using var clientPriceCreated = await client.PostAsJsonAsync(
            "/api/v1/products/1/client-prices",
            new { clientId = "1", differenceType = 1, valueType = 1, value = 10d });
        using var clientPriceDeleted = await client.DeleteAsync(
            "/api/v1/products/1/client-prices/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, barcodeCreated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, barcodeDeleted.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, photoCreated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, photoUpdated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, photoDeleted.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, clientPriceCreated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, clientPriceDeleted.StatusCode);
    }

    private static string SyntheticJpegBase64 =>
        Convert.ToBase64String(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x01 });

    [Fact]
    public async Task ClientWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Synthetic" };

        using var created = await client.PostAsJsonAsync("/api/v1/clients", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/clients/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/clients/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task SupplierWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new
        {
            corporateName = "Synthetic",
            address = new { street = "Synthetic" }
        };

        using var created = await client.PostAsJsonAsync("/api/v1/suppliers", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/suppliers/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/suppliers/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task UnitWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { sigla = "UN", description = "Unidade" };

        using var created = await client.PostAsJsonAsync("/api/v1/units", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/units/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/units/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task InventoryWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { description = "Tanque", type = 1, capacity = 100, status = 1 };

        using var created = await client.PostAsJsonAsync("/api/v1/inventory", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/inventory/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/inventory/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task InventoryCountWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new
        {
            description = "Contagem",
            stockId = "1",
            date = "2026-12-30",
            analysisType = 1,
            observation = (string?)null
        };

        using var created = await client.PostAsJsonAsync("/api/v1/inventory-counts", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/inventory-counts/1", payload);
        using var cancelled = await client.PostAsync("/api/v1/inventory-counts/1/cancel", null);
        using var started = await client.PostAsync("/api/v1/inventory-counts/1/start", null);
        using var refreshed = await client.PostAsync("/api/v1/inventory-counts/1/refresh-stock", null);
        using var finished = await client.PostAsync("/api/v1/inventory-counts/1/finish", null);
        using var added = await client.PostAsJsonAsync(
            "/api/v1/inventory-counts/1/items",
            new { productIds = new[] { "1" } });
        using var fromStock = await client.PostAsync(
            "/api/v1/inventory-counts/1/items/from-stock",
            null);
        using var updatedItem = await client.PutAsJsonAsync(
            "/api/v1/inventory-counts/1/items/1",
            new { quantity = 1 });
        using var removedItem = await client.DeleteAsync("/api/v1/inventory-counts/1/items/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, started.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refreshed.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, finished.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, added.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, fromStock.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updatedItem.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, removedItem.StatusCode);
    }

    [Fact]
    public async Task SaleCancelReturns503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var cancelled = await client.PostAsJsonAsync(
            "/api/v1/sales/1/cancel",
            new { reason = "Cancelamento para teste de indisponibilidade" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, cancelled.StatusCode);
    }

    [Fact]
    public async Task ReturnWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new
        {
            saleId = "1",
            reasonId = "1",
            items = new[] { new { saleItemId = "1", quantity = 1, value = 1 } }
        };

        using var created = await client.PostAsJsonAsync("/api/v1/returns", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/returns/1", payload);
        using var cancelled = await client.PostAsync("/api/v1/returns/1/cancel", null);
        using var realized = await client.PostAsync("/api/v1/returns/1/realize", null);
        using var voucher = await client.PostAsync("/api/v1/returns/1/voucher", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, realized.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, voucher.StatusCode);
    }

    [Fact]
    public async Task PurchaseWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new
        {
            supplierId = "1",
            items = new[]
            {
                new { description = "GASOLINA", unit = "UN", quantity = 1, unitPrice = 10 }
            }
        };

        using var created = await client.PostAsJsonAsync("/api/v1/purchases", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/purchases/1", payload);
        using var cancelled = await client.PostAsync("/api/v1/purchases/1/cancel", null);
        using var realized = await client.PostAsync("/api/v1/purchases/1/realize", null);
        using var autoProducts = await client.PostAsync(
            "/api/v1/purchases/1/auto-products",
            null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, realized.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, autoProducts.StatusCode);
    }

    [Fact]
    public async Task ProductClassificationWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Teste" };

        using var createdGroup = await client.PostAsJsonAsync("/api/v1/products/groups", payload);
        using var updatedGroup = await client.PutAsJsonAsync("/api/v1/products/groups/1", payload);
        using var deletedGroup = await client.DeleteAsync("/api/v1/products/groups/1");
        using var createdSubGroup = await client.PostAsJsonAsync(
            "/api/v1/products/groups/1/subgroups",
            payload);
        using var updatedSubGroup = await client.PutAsJsonAsync(
            "/api/v1/products/groups/1/subgroups/1",
            payload);
        using var deletedSubGroup = await client.DeleteAsync("/api/v1/products/groups/1/subgroups/1");
        using var createdDepartment = await client.PostAsJsonAsync(
            "/api/v1/products/departments",
            payload);
        using var updatedDepartment = await client.PutAsJsonAsync(
            "/api/v1/products/departments/1",
            payload);
        using var deletedDepartment = await client.DeleteAsync("/api/v1/products/departments/1");
        using var createdBrand = await client.PostAsJsonAsync("/api/v1/products/brands", payload);
        using var updatedBrand = await client.PutAsJsonAsync("/api/v1/products/brands/1", payload);
        using var deletedBrand = await client.DeleteAsync("/api/v1/products/brands/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, createdGroup.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updatedGroup.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deletedGroup.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, createdSubGroup.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updatedSubGroup.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deletedSubGroup.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, createdDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updatedDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deletedDepartment.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, createdBrand.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updatedBrand.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deletedBrand.StatusCode);
    }

    [Fact]
    public async Task ReturnReasonWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Synthetic", status = 1 };

        using var created = await client.PostAsJsonAsync("/api/v1/returns/reasons", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/returns/reasons/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/returns/reasons/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task PdvWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Synthetic", stockId = "1" };

        using var created = await client.PostAsJsonAsync("/api/v1/pdvs", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/pdvs/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/pdvs/1");
        using var detached = await client.PostAsync("/api/v1/pdvs/1/detach-machine", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, detached.StatusCode);
    }

    [Fact]
    public async Task CurrencyWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Synthetic" };

        using var created = await client.PostAsJsonAsync("/api/v1/currencies", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/currencies/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/currencies/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task EmployeeWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new { name = "Synthetic" };

        using var created = await client.PostAsJsonAsync("/api/v1/employees", payload);
        using var updated = await client.PutAsJsonAsync("/api/v1/employees/1", payload);
        using var deleted = await client.DeleteAsync("/api/v1/employees/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task CompanyAuthorizationWriteReturns503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var response = await client.PutAsJsonAsync(
            "/api/v1/users/9/companies",
            new { companyIds = new[] { "1" } });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ProfileWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var created = await client.PostAsJsonAsync(
            "/api/v1/profiles",
            new { description = "Synthetic" });
        using var renamed = await client.PutAsJsonAsync(
            "/api/v1/profiles/2",
            new { description = "Synthetic" });
        using var permissions = await client.PutAsJsonAsync(
            "/api/v1/profiles/2/permissions",
            new { areaIds = new[] { "10" } });
        using var deleted = await client.DeleteAsync("/api/v1/profiles/2");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, permissions.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task FinanceWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());
        var payload = new
        {
            partyId = "11",
            description = "Synthetic",
            baseAmount = 1m,
            categoryId = "31",
            dueDate = "2026-02-10"
        };

        using var payables = await client.PostAsJsonAsync("/api/v1/payables", payload);
        using var receivables = await client.PostAsJsonAsync("/api/v1/receivables", payload);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, payables.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, receivables.StatusCode);

        foreach (var path in new[]
                 {
                     "/api/v1/payables/1/consolidate",
                     "/api/v1/payables/1/reopen",
                     "/api/v1/receivables/1/consolidate",
                     "/api/v1/receivables/1/reopen"
                 })
        {
            using var response = await client.PostAsync(path, null);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }

        using var payableInstallments = await client.PostAsJsonAsync(
            "/api/v1/payables/1/installments",
            new { installments = 1 });
        using var receivableInstallments = await client.PostAsJsonAsync(
            "/api/v1/receivables/1/installments",
            new { installments = 1 });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, payableInstallments.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, receivableInstallments.StatusCode);
    }

    [Fact]
    public async Task FinancialCategoryWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var created = await client.PostAsJsonAsync(
            "/api/v1/finance/categories",
            new { name = "SYNTHETIC" });
        using var updated = await client.PutAsJsonAsync(
            "/api/v1/finance/categories/1",
            new { name = "SYNTHETIC" });
        using var deleted = await client.DeleteAsync("/api/v1/finance/categories/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, created.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, updated.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, deleted.StatusCode);
    }

    [Fact]
    public async Task ShiftWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var opened = await client.PostAsync("/api/v1/shifts/open", null);
        using var closed = await client.PostAsJsonAsync(
            "/api/v1/shifts/1/close",
            new { observations = "SYNTHETIC" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, opened.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, closed.StatusCode);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await opened.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await closed.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task CashWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var correction = await client.PostAsJsonAsync(
            "/api/v1/cash-registers/1/coins/1/correction",
            new { correctedAmount = 10m });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, correction.StatusCode);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await correction.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task LossWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var create = await client.PostAsJsonAsync(
            "/api/v1/losses",
            new
            {
                stockId = "1",
                productId = "1",
                movement = 1,
                reason = 1,
                quantity = 1,
                observation = (string?)null
            });
        using var update = await client.PutAsJsonAsync(
            "/api/v1/losses/1",
            new
            {
                stockId = "1",
                productId = "1",
                movement = 1,
                reason = 1,
                quantity = 1,
                observation = (string?)null
            });
        using var delete = await client.DeleteAsync("/api/v1/losses/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, create.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, update.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, delete.StatusCode);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await create.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task VoucherWritesReturn503WhenConnectionIsMissing()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken());

        using var create = await client.PostAsJsonAsync(
            "/api/v1/vouchers",
            new { clientId = (string?)null, code = (string?)null, type = 3, value = 10 });
        using var update = await client.PutAsJsonAsync(
            "/api/v1/vouchers/1",
            new { clientId = (string?)null, code = (string?)null, type = 3, value = 10 });
        using var cancel = await client.PostAsync("/api/v1/vouchers/1/cancel", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, create.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, update.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, cancel.StatusCode);
        Assert.Contains(
            "LEGACY_DATABASE_UNAVAILABLE",
            await create.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    private static string CreateToken()
    {
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, "9"),
            new Claim("company_id", "1"),
            new Claim("permission", "TAG:1011"),
            new Claim("permission", "TAG:1003"),
            new Claim("permission", "TAG:1004"),
            new Claim("permission", "TAG:1005"),
            new Claim("permission", "TAG:1006"),
            new Claim("permission", "TAG:1007"),
            new Claim("permission", "TAG:1008"),
            new Claim("permission", "TAG:2057"),
            new Claim("permission", "TAG:2058"),
            new Claim("permission", "TAG:2059"),
            new Claim("permission", "TAG:2020"),
            new Claim("permission", "TAG:2021"),
            new Claim("permission", "TAG:2023"),
            new Claim("permission", "TAG:2026"),
            new Claim("permission", "TAG:2027"),
            new Claim("permission", "TAG:2029"),
            new Claim("permission", "TAG:2007"),
            new Claim("permission", "TAG:2008"),
            new Claim("permission", "TAG:2010"),
            new Claim("permission", "TAG:2051"),
            new Claim("permission", "TAG:2052"),
            new Claim("permission", "TAG:2054"),
            new Claim("permission", "TAG:2168"),
            new Claim("permission", "TAG:2169"),
            new Claim("permission", "TAG:2171"),
            new Claim("permission", "TAG:2173"),
            new Claim("permission", "TAG:2174"),
            new Claim("permission", "TAG:2067"),
            new Claim("permission", "TAG:2151"),
            new Claim("permission", "TAG:2152"),
            new Claim("permission", "TAG:2154"),
            new Claim("permission", "TAG:2121"),
            new Claim("permission", "TAG:2122"),
            new Claim("permission", "TAG:2124"),
            new Claim("permission", "TAG:2126"),
            new Claim("permission", "TAG:2128"),
            new Claim("permission", "TAG:2129"),
            new Claim("permission", "TAG:2131"),
            new Claim("permission", "TAG:2032"),
            new Claim("permission", "TAG:2033"),
            new Claim("permission", "TAG:2035"),
            new Claim("permission", "TAG:2012"),
            new Claim("permission", "TAG:2013"),
            new Claim("permission", "TAG:2015"),
            new Claim("permission", "TAG:2176"),
            new Claim("permission", "TAG:2177"),
            new Claim("permission", "TAG:2179"),
            new Claim("permission", "TAG:2182"),
            new Claim("permission", "TAG:2183"),
            new Claim("permission", "TAG:2185"),
            new Claim("permission", "TAG:2068"),
            new Claim("permission", "TAG:2070"),
            new Claim("permission", "TAG:2072"),
            new Claim("permission", "TAG:2043"),
            new Claim(JwtRegisteredClaimNames.UniqueName, "tester"),
            new Claim("permission", "TAG:2096"),
            new Claim("permission", "TAG:2097"),
            new Claim("permission", "TAG:2099"),
            new Claim("permission", "TAG:2080"),
            new Claim("permission", "TAG:2085"),
            new Claim("permission", "TAG:2086"),
            new Claim("permission", "TAG:2088"),
            new Claim("permission", "TAG:2093"),
            new Claim("permission", "TAG:2094"),
            new Claim("permission", "TAG:2135"),
            new Claim("permission", "TAG:2136"),
            new Claim("permission", "TAG:2158"),
            new Claim("permission", "TAG:2108"),
            new Claim("permission", "TAG:2109"),
            new Claim("permission", "TAG:2111"),
            new Claim("permission", "TAG:2113"),
            new Claim("permission", "TAG:2114"),
            new Claim("permission", "TAG:2117"),
            new Claim("permission", "TAG:2118"),
            new Claim("permission", "TAG:2119"),
            new Claim("permission", "TAG:2102"),
            new Claim("permission", "TAG:2103"),
            new Claim("permission", "TAG:2105"),
            new Claim("permission", "TAG:2199"),
            new Claim("permission", "TAG:2200"),
            new Claim("permission", "TAG:2202"),
            new Claim("permission", "TAG:2204"),
            new Claim("permission", "TAG:2188"),
            new Claim("permission", "TAG:2189"),
            new Claim("permission", "TAG:2195"),
            new Claim("permission", "TAG:2190"),
            new Claim("permission", "TAG:2160")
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

public sealed class UnconfiguredDirectoryApiFactory : WebApplicationFactory<Program>
{
    private readonly string? _previousConnectionString;

    public UnconfiguredDirectoryApiFactory()
    {
        _previousConnectionString = Environment.GetEnvironmentVariable(
            "AGILIUM_LEGACY_MYSQL_CONNECTION_STRING");
        Environment.SetEnvironmentVariable(
            "AGILIUM_LEGACY_MYSQL_CONNECTION_STRING",
            null);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SigningKey"] = UserDirectoryApiFactory.TestSigningKey,
                ["Jwt:Issuer"] = UserDirectoryApiFactory.TestIssuer,
                ["Jwt:Audience"] = UserDirectoryApiFactory.TestAudience
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Environment.SetEnvironmentVariable(
            "AGILIUM_LEGACY_MYSQL_CONNECTION_STRING",
            _previousConnectionString);
    }
}
