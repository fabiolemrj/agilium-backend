using Agilium.PDV.Application.Sale;

namespace Agilium.Pdv.Tests;

internal sealed class TestSaleRepository : ISaleRepository
{
    private readonly Lock _gate = new();

    public SaleLookups Lookups { get; set; } = new(
        [
            new SaleCurrencyOption(
                "101",
                "000001",
                "DINHEIRO",
                1,
                true,
                "F3",
                "#008000",
                "#ffffff"),
            new SaleCurrencyOption(
                "102",
                "000002",
                "PIX",
                4,
                false,
                null,
                "#ff0000",
                "#000000")
        ],
        NegativeStockAllowed: true,
        FiscalEmissionRequired: false);

    public SaleDetail? Detail { get; set; }

    public SaleNumberLookupOutcome LookupOutcome { get; set; } = SaleNumberLookupOutcome.Found;

    public int? LastNumber { get; private set; }

    public SaleCompleteOutcome CompleteOutcome { get; set; } = SaleCompleteOutcome.Success;

    public SaleCompleteResult? CompleteResultOverride { get; set; }

    public SaleCancelOutcome CancelOutcome { get; set; } = SaleCancelOutcome.Success;

    public SaleCancelResult? CancelResultOverride { get; set; }

    public List<SaleProductOption> Products { get; } =
    [
        new SaleProductOption(
            "402",
            "000002",
            "Açúcar",
            "1",
            "Simples",
            "UN",
            5m,
            4.2m,
            40m,
            0m,
            0m,
            0m,
            0m,
            []),
        new SaleProductOption(
            "403",
            "000003",
            "Combo Café",
            "3",
            "Combo",
            "UN",
            8m,
            5m,
            10m,
            0m,
            0m,
            0m,
            0m,
            [
                new SaleProductComponentOption(
                    "401",
                    "000001",
                    "Café",
                    "1",
                    "UN",
                    2m,
                    4m,
                    3m,
                    0m,
                    0m,
                    0m,
                    0m)
            ])
    ];

    public List<SaleCustomerOption> Customers { get; } =
    [
        new SaleCustomerOption("77", "000054", "Cliente Teste", "12345678901")
    ];

    public SaleVoucherOption? Voucher { get; set; } = new(
        "55",
        "000002",
        "2612277658",
        1,
        SaleRules.VoucherStatusActive,
        21.5m);

    public string? LastSearchQuery { get; private set; }

    public string? LastVoucherCode { get; private set; }

    public long? LastStockUserId { get; private set; }

    public long? LastCompanyId { get; private set; }

    public long? LastUserId { get; private set; }

    public string? LastUserName { get; private set; }

    public long? LastSaleId { get; private set; }

    public string? LastReason { get; private set; }

    public CompleteSaleCommand? LastCommand { get; private set; }

    public void Reset()
    {
        lock (_gate)
        {
            Detail = CreateDetail();
            LookupOutcome = SaleNumberLookupOutcome.Found;
            LastNumber = null;
            CompleteOutcome = SaleCompleteOutcome.Success;
            CompleteResultOverride = null;
            CancelOutcome = SaleCancelOutcome.Success;
            CancelResultOverride = null;
            LastCompanyId = null;
            LastUserId = null;
            LastUserName = null;
            LastSaleId = null;
            LastReason = null;
            LastCommand = null;
            LastSearchQuery = null;
            LastVoucherCode = null;
            LastStockUserId = null;
            Voucher = new SaleVoucherOption(
                "55",
                "000002",
                "2612277658",
                1,
                SaleRules.VoucherStatusActive,
                21.5m);
        }
    }

    public Task<IReadOnlyList<SaleProductOption>> SearchProductsAsync(
        long companyId,
        long userId,
        string query,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastStockUserId = userId;
        LastSearchQuery = query;
        IReadOnlyList<SaleProductOption> result = Products
            .Where(product =>
                product.Code == query
                || product.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<SaleCustomerOption>> SearchCustomersAsync(
        string query,
        int limit,
        CancellationToken cancellationToken)
    {
        LastSearchQuery = query;
        IReadOnlyList<SaleCustomerOption> result = Customers
            .Where(customer =>
                customer.Code == query
                || customer.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || customer.Document == query)
            .Take(limit)
            .ToArray();
        return Task.FromResult(result);
    }

    public Task<SaleVoucherOption?> FindVoucherAsync(
        long companyId,
        string code,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastVoucherCode = code;
        var voucher = Voucher is null
            || !(Voucher.Code == code || Voucher.Barcode == code)
                ? null
                : Voucher;
        return Task.FromResult(voucher);
    }

    public static SaleDetail CreateDetail() => new(
        "500",
        12,
        "300",
        2392,
        "2026-12-28 10:15:00",
        "77",
        "Cliente Teste",
        "12345678901",
        30m,
        2m,
        1m,
        31m,
        SaleRules.ActiveSaleStatus,
        0,
        SaleRules.FiscalDocNfce,
        "Observacao",
        [
            new SaleDetailItem(
                "900",
                "402",
                "000002",
                "Açúcar",
                1,
                5m,
                2m,
                10m,
                0m,
                0m,
                10m,
                SaleRules.ActiveItemStatus)
        ],
        [
            new SaleDetailPayment(
                "910",
                "101",
                "DINHEIRO",
                1,
                null,
                31m,
                0m,
                null,
                0)
        ]);

    public Task<SaleLookups> GetLookupsAsync(long companyId, CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        return Task.FromResult(Lookups);
    }

    public Task<SaleDetail?> GetAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastSaleId = saleId;
        return Task.FromResult(Detail);
    }

    public Task<SaleNumberLookupResult> GetByNumberAsync(
        long companyId,
        long userId,
        int number,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastNumber = number;
        return Task.FromResult(LookupOutcome switch
        {
            SaleNumberLookupOutcome.Found => new SaleNumberLookupResult(
                SaleNumberLookupOutcome.Found,
                Detail),
            SaleNumberLookupOutcome.CashNotOpen => new SaleNumberLookupResult(
                SaleNumberLookupOutcome.CashNotOpen),
            _ => new SaleNumberLookupResult(SaleNumberLookupOutcome.NotFound)
        });
    }

    public Task<SaleCompleteResult> CompleteAsync(
        long companyId,
        long userId,
        string? userName,
        CompleteSaleCommand command,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastUserName = userName;
        LastCommand = command;
        if (CompleteResultOverride is not null)
        {
            return Task.FromResult(CompleteResultOverride);
        }

        return Task.FromResult(CompleteOutcome switch
        {
            SaleCompleteOutcome.Success => new SaleCompleteResult(
                SaleCompleteOutcome.Success,
                SaleId: "500",
                Number: 12,
                Total: 25.9m,
                Change: 4.1m),
            SaleCompleteOutcome.MachineMismatch => new SaleCompleteResult(
                SaleCompleteOutcome.MachineMismatch,
                OpenMachineName: "DESKTOP-75MMA79"),
            SaleCompleteOutcome.ProductNotFound => new SaleCompleteResult(
                SaleCompleteOutcome.ProductNotFound,
                ProductId: "999"),
            SaleCompleteOutcome.ProductInactive => new SaleCompleteResult(
                SaleCompleteOutcome.ProductInactive,
                ProductId: "998",
                ProductName: "Produto Inativo"),
            SaleCompleteOutcome.InsufficientStock => new SaleCompleteResult(
                SaleCompleteOutcome.InsufficientStock,
                ProductId: "402",
                ProductName: "Açúcar",
                AvailableQuantity: 1.5m),
            SaleCompleteOutcome.DiscountExceedsSaleTotal => new SaleCompleteResult(
                SaleCompleteOutcome.DiscountExceedsSaleTotal,
                Total: 10m),
            SaleCompleteOutcome.CurrencyInactive => new SaleCompleteResult(
                SaleCompleteOutcome.CurrencyInactive,
                CurrencyName: "DÉBITO SAFRAPAY"),
            SaleCompleteOutcome.VoucherNotFound => new SaleCompleteResult(
                SaleCompleteOutcome.VoucherNotFound,
                CurrencyName: "VALES"),
            SaleCompleteOutcome.VoucherNotActive => new SaleCompleteResult(
                SaleCompleteOutcome.VoucherNotActive,
                CurrencyName: "VALES"),
            SaleCompleteOutcome.InsufficientPayment => new SaleCompleteResult(
                SaleCompleteOutcome.InsufficientPayment,
                Total: 25.9m),
            SaleCompleteOutcome.ChangeNotAllowed => new SaleCompleteResult(
                SaleCompleteOutcome.ChangeNotAllowed,
                Total: 25.9m,
                Change: 4.1m),
            _ => new SaleCompleteResult(CompleteOutcome)
        });
    }

    public Task<SaleCancelResult> CancelAsync(
        long companyId,
        long userId,
        long saleId,
        string reason,
        CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        LastUserId = userId;
        LastSaleId = saleId;
        LastReason = reason;
        if (CancelResultOverride is not null)
        {
            return Task.FromResult(CancelResultOverride);
        }

        return Task.FromResult(CancelOutcome switch
        {
            SaleCancelOutcome.Success => new SaleCancelResult(
                SaleCancelOutcome.Success,
                SaleId: saleId.ToString(),
                Number: 12),
            SaleCancelOutcome.HasFiscalDocument => new SaleCancelResult(
                SaleCancelOutcome.HasFiscalDocument,
                SaleId: saleId.ToString(),
                Number: 12,
                FiscalDocumentType: SaleRules.FiscalDocNfce),
            _ => new SaleCancelResult(CancelOutcome)
        });
    }
}
