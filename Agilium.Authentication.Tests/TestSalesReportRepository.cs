using System.Globalization;
using Agilium.Manager.Application.Reports;

namespace Agilium.Authentication.Tests;

internal sealed class TestSalesReportRepository : ISalesReportRepository
{
    private sealed class SaleRow
    {
        public long SaleId { get; set; }

        public long CompanyId { get; set; } = 1;

        public int Number { get; set; }

        public DateTime SoldAt { get; set; }

        public int Status { get; set; }

        public decimal Amount { get; set; }

        public decimal Increase { get; set; }

        public decimal Discount { get; set; }

        public decimal Total { get; set; }

        public decimal Returned { get; set; }

        public int? RegisterNumber { get; set; }

        public string? OperatorName { get; set; }

        public long? EmployeeId { get; set; }

        public string? PointOfSaleName { get; set; }

        public string? CustomerName { get; set; }

        public string? CustomerDocument { get; set; }

        public int? TurnNumber { get; set; }

        public DateOnly? TurnDate { get; set; }

        public string? CancelledBy { get; set; }

        public DateTime? CancelledAt { get; set; }

        public SalesReportSaleItem[] Items { get; set; } = [];

        public SalesReportPayment[] Payments { get; set; } = [];
    }

    private readonly List<SaleRow> _rows = [];
    private readonly Lock _gate = new();

    public string? CompanyName { get; set; }

    public TestSalesReportRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            CompanyName = "Empresa Teste";
            _rows.Add(new SaleRow
            {
                SaleId = 801,
                Number = 12,
                SoldAt = new DateTime(2026, 12, 20, 10, 30, 0),
                Status = SalesReportStatus.Active,
                Amount = 100m,
                Increase = 5m,
                Discount = 2m,
                Total = 103m,
                Returned = 10m,
                RegisterNumber = 2388,
                OperatorName = "Maria",
                EmployeeId = 11,
                PointOfSaleName = "PDV001",
                CustomerName = "Cliente A",
                CustomerDocument = "12345678900",
                TurnNumber = 1,
                TurnDate = new DateOnly(2026, 12, 20),
                Items =
                [
                    new SalesReportSaleItem(1, "Café", 10m, 2m, 20m, 1),
                    new SalesReportSaleItem(2, "Açúcar", 5m, 1m, 5m, 1)
                ],
                Payments =
                [
                    new SalesReportPayment("DINHEIRO", 60m),
                    new SalesReportPayment("PIX", 43m)
                ]
            });
            _rows.Add(new SaleRow
            {
                SaleId = 802,
                Number = 13,
                SoldAt = new DateTime(2026, 12, 21, 11, 0, 0),
                Status = SalesReportStatus.Cancelled,
                Amount = 50m,
                Increase = 0m,
                Discount = 0m,
                Total = 50m,
                Returned = 0m,
                RegisterNumber = 2389,
                OperatorName = "João",
                EmployeeId = 12,
                PointOfSaleName = "PDV002",
                CustomerName = null,
                CustomerDocument = null,
                TurnNumber = 2,
                TurnDate = new DateOnly(2026, 12, 21),
                CancelledBy = "Administrador",
                CancelledAt = new DateTime(2026, 12, 21, 12, 0, 0),
                Items = [new SalesReportSaleItem(1, "Detergente", 50m, 1m, 50m, 1)],
                Payments = [new SalesReportPayment("DINHEIRO", 50m)]
            });
            _rows.Add(new SaleRow
            {
                SaleId = 803,
                Number = 14,
                SoldAt = new DateTime(2026, 12, 22, 9, 0, 0),
                Status = SalesReportStatus.Active,
                Amount = 30m,
                Increase = 0m,
                Discount = 1m,
                Total = 29m,
                Returned = 0m,
                RegisterNumber = 2388,
                OperatorName = "Maria",
                EmployeeId = 11,
                PointOfSaleName = "PDV001",
                CustomerName = "Cliente B",
                CustomerDocument = null,
                TurnNumber = 1,
                TurnDate = new DateOnly(2026, 12, 22),
                Items = [new SalesReportSaleItem(1, "Vela", 30m, 1m, 29m, 1)],
                Payments = [new SalesReportPayment("PIX", 29m)]
            });
        }
    }

    public Task<SalesReportResult> GetAsync(
        long companyId,
        SalesReportQuery query,
        bool detailed,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var exclusiveEnd = query.DateTo.AddDays(1);
            var filtered = _rows
                .Where(row => row.CompanyId == companyId)
                .Where(row => row.SoldAt >= query.DateFrom && row.SoldAt < exclusiveEnd)
                .Where(row => query.EmployeeId is null || row.EmployeeId == query.EmployeeId)
                .Where(row => query.TurnNumber is null || row.TurnNumber == query.TurnNumber)
                .Where(row => query.Statuses.Count == 0 || query.Statuses.Contains(row.Status))
                .ToArray();

            var ordered = filtered
                .OrderByDescending(row => row.SoldAt)
                .ThenByDescending(row => row.RegisterNumber)
                .ThenByDescending(row => row.Number)
                .ToArray();

            var summary = new SalesReportSummary(
                ordered.LongLength,
                ordered.Sum(row => row.Amount),
                ordered.Sum(row => row.Increase),
                ordered.Sum(row => row.Discount),
                ordered.Sum(row => row.Total),
                ordered.Sum(row => row.Returned),
                ordered.Sum(row => row.Total - row.Returned));

            var currencies = ordered
                .SelectMany(row => row.Payments)
                .GroupBy(payment => payment.CurrencyName ?? string.Empty, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => new SalesReportCurrencyTotal(group.Key, group.Sum(item => item.Amount)))
                .ToArray();

            var page = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(row => ToSale(row, detailed))
                .ToArray();

            return Task.FromResult(new SalesReportResult(
                DateOnly.FromDateTime(query.DateFrom),
                DateOnly.FromDateTime(query.DateTo),
                CompanyName,
                summary,
                currencies,
                page,
                query.Page,
                query.PageSize,
                summary.Count));
        }
    }

    public Task<SalesReportLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(new SalesReportLookups(
        [
            new SalesReportEmployeeOption("11", "Maria"),
            new SalesReportEmployeeOption("12", "João")
        ]));
    }

    private static SalesReportSale ToSale(SaleRow row, bool detailed) =>
        new(
            row.SaleId.ToString(CultureInfo.InvariantCulture),
            row.Number,
            row.SoldAt,
            row.Status,
            row.Amount,
            row.Increase,
            row.Discount,
            row.Total,
            row.Returned,
            row.Total - row.Returned,
            row.RegisterNumber,
            row.OperatorName,
            row.PointOfSaleName,
            row.CustomerName,
            row.CustomerDocument,
            row.TurnNumber,
            row.TurnDate,
            row.CancelledBy,
            row.CancelledAt,
            detailed ? row.Items : [],
            detailed ? row.Payments : []);
}

