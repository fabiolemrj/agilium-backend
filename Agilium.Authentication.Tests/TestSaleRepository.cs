using System.Globalization;
using Agilium.Manager.Application.Sales;

namespace Agilium.Authentication.Tests;

internal sealed class TestSaleRepository : ISaleRepository
{
    private sealed class SaleRow
    {
        public long Id { get; set; }

        public int Number { get; set; }

        public DateTime? SoldAt { get; set; }

        public string? CustomerName { get; set; }

        public string? CustomerDocument { get; set; }

        public string? OperatorName { get; set; }

        public string? PointOfSaleName { get; set; }

        public int? RegisterNumber { get; set; }

        public int RegisterStatus { get; set; } = 1;

        public int? TurnNumber { get; set; }

        public DateTime? TurnDate { get; set; }

        public int Status { get; set; } = SaleStatus.Active;

        public decimal Amount { get; set; }

        public decimal Increase { get; set; }

        public decimal Discount { get; set; }

        public decimal Total { get; set; }

        public decimal Returned { get; set; }

        public string? FiscalSeries { get; set; }

        public int? FiscalNumber { get; set; }

        public int FiscalDocumentType { get; set; } = SaleFiscalDocumentType.Nfce;

        public int EmissionStatus { get; set; }

        public string? AccessKey { get; set; }

        public int Origin { get; set; } = SaleOrigin.Direct;

        public string? CancelledBy { get; set; }

        public DateTime? CancelledAt { get; set; }

        public string? CancelReason { get; set; }

        public List<SaleItem> Items { get; } = [];

        public List<SalePayment> Payments { get; } = [];

        public SaleFiscalInfo? Fiscal { get; set; }

        public string? ReceiptText { get; set; }
    }

    private readonly List<SaleRow> _rows = [];
    private readonly Lock _gate = new();

    public TestSaleRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();

            var sale = new SaleRow
            {
                Id = 9001,
                Number = 1,
                SoldAt = new DateTime(2024, 4, 1, 16, 33, 44, DateTimeKind.Unspecified),
                CustomerName = "Maria da Silva",
                CustomerDocument = "12345678909",
                OperatorName = "Ana",
                PointOfSaleName = "PDV001",
                RegisterNumber = 2392,
                RegisterStatus = 1,
                TurnNumber = 1,
                TurnDate = new DateTime(2024, 4, 1),
                Amount = 10m,
                Increase = 1m,
                Discount = 0.5m,
                Total = 10.5m,
                ReceiptText = "CUPOM VENDA 1"
            };
            sale.Items.Add(new SaleItem(
                "90011",
                1,
                "1001",
                "000001",
                "Gasolina Comum",
                5m,
                1m,
                5m,
                0m,
                0m,
                5m,
                4m,
                SaleItemStatus.Active));
            sale.Items.Add(new SaleItem(
                "90012",
                2,
                "1002",
                "000002",
                "Etanol Hidratado",
                5m,
                1m,
                5m,
                0m,
                0m,
                5m,
                4m,
                SaleItemStatus.Returned));
            sale.Payments.Add(new SalePayment(
                "90013",
                "1",
                "DINHEIRO",
                null,
                null,
                10.5m,
                0m,
                1,
                null));
            _rows.Add(sale);

            _rows.Add(new SaleRow
            {
                Id = 9002,
                Number = 2,
                SoldAt = new DateTime(2024, 4, 2, 9, 0, 0, DateTimeKind.Unspecified),
                OperatorName = "Bruno",
                PointOfSaleName = "PDV002",
                RegisterNumber = 2390,
                RegisterStatus = 0,
                Total = 20m,
                Amount = 20m,
                ReceiptText = null
            });

            _rows.Add(new SaleRow
            {
                Id = 9003,
                Number = 3,
                SoldAt = new DateTime(2024, 4, 3, 10, 0, 0, DateTimeKind.Unspecified),
                OperatorName = "Bruno",
                PointOfSaleName = "PDV002",
                RegisterNumber = 2392,
                RegisterStatus = 1,
                Status = SaleStatus.Cancelled,
                EmissionStatus = SaleEmissionStatus.Cancelled,
                Amount = 30m,
                Total = 30m,
                CancelledBy = "tester",
                CancelledAt = new DateTime(2024, 4, 3, 11, 0, 0, DateTimeKind.Unspecified),
                CancelReason = "Cancelamento de teste legado"
            });

            var fiscalSale = new SaleRow
            {
                Id = 9004,
                Number = 4,
                SoldAt = new DateTime(2024, 4, 4, 8, 0, 0, DateTimeKind.Unspecified),
                OperatorName = "Ana",
                PointOfSaleName = "PDV001",
                RegisterNumber = 2392,
                RegisterStatus = 1,
                EmissionStatus = SaleEmissionStatus.Issued,
                FiscalNumber = 4184,
                FiscalSeries = "1",
                AccessKey = "33240350488395000191650010000041841010041843",
                Amount = 40m,
                Total = 40m,
                Fiscal = new SaleFiscalInfo(
                    SaleFiscalDocumentType.Nfce,
                    SaleFiscalStatus.Issued,
                    new DateTime(2024, 4, 4, 8, 5, 0, DateTimeKind.Unspecified),
                    4184,
                    "1",
                    "33240350488395000191650010000041841010041843",
                    true),
                ReceiptText = "CUPOM VENDA 4"
            };
            _rows.Add(fiscalSale);
        }
    }

    public Task<SalePage> GetPageAsync(
        long companyId,
        SaleQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var filtered = _rows.Where(row => Matches(row, query));
            var ordered = filtered
                .OrderByDescending(row => row.SoldAt)
                .ThenByDescending(row => row.RegisterNumber)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToList)
                .ToArray();
            return Task.FromResult(new SalePage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<SaleDetail?> GetByIdAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == saleId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<SaleItemPage?> GetItemsAsync(
        long companyId,
        long saleId,
        SaleItemQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == saleId);
            if (row is null)
            {
                return Task.FromResult<SaleItemPage?>(null);
            }

            IEnumerable<SaleItem> filtered = row.Items;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(item =>
                    (item.ProductName?.Contains(query.Search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (item.ProductCode?.Contains(query.Search, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var ordered = filtered.ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult<SaleItemPage?>(
                new SaleItemPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<IReadOnlyList<SalePayment>?> GetPaymentsAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == saleId);
            return Task.FromResult<IReadOnlyList<SalePayment>?>(row?.Payments.ToArray());
        }
    }

    public Task<SaleFiscalInfo?> GetFiscalAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == saleId);
            if (row is null)
            {
                return Task.FromResult<SaleFiscalInfo?>(null);
            }

            return Task.FromResult<SaleFiscalInfo?>(
                row.Fiscal ?? new SaleFiscalInfo(null, null, null, null, null, null, false));
        }
    }

    public Task<SaleReceiptResult> GetReceiptAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == saleId);
            if (row is null)
            {
                return Task.FromResult(new SaleReceiptResult(SaleReceiptOutcome.SaleNotFound));
            }

            return Task.FromResult(string.IsNullOrWhiteSpace(row.ReceiptText)
                ? new SaleReceiptResult(SaleReceiptOutcome.ReceiptNotFound)
                : new SaleReceiptResult(
                    SaleReceiptOutcome.Success,
                    new SaleReceipt(row.ReceiptText)));
        }
    }

    public Task<SaleCancelResult> CancelAsync(
        long companyId,
        long saleId,
        long userId,
        string reason,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == saleId);
            if (row is null)
            {
                return Task.FromResult(new SaleCancelResult(SaleCancelOutcome.NotFound));
            }

            if (row.Status != SaleStatus.Active)
            {
                return Task.FromResult(new SaleCancelResult(SaleCancelOutcome.NotActive));
            }

            if (row.RegisterStatus != 1)
            {
                return Task.FromResult(new SaleCancelResult(SaleCancelOutcome.CashRegisterClosed));
            }

            if (row.Fiscal is not null)
            {
                return Task.FromResult(new SaleCancelResult(SaleCancelOutcome.FiscalDocumentPresent));
            }

            row.Status = SaleStatus.Cancelled;
            row.EmissionStatus = SaleEmissionStatus.Cancelled;
            row.CancelledBy = "tester";
            row.CancelledAt = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Unspecified);
            row.CancelReason = reason;
            return Task.FromResult(new SaleCancelResult(SaleCancelOutcome.Success));
        }
    }

    private static bool Matches(SaleRow row, SaleQuery query)
    {
        if (query.Status is int status && row.Status != status)
        {
            return false;
        }

        if (query.EmissionStatus is int emission && row.EmissionStatus != emission)
        {
            return false;
        }

        if (query.DocumentType is int documentType && row.FiscalDocumentType != documentType)
        {
            return false;
        }

        if (query.From is DateTime from && row.SoldAt?.Date < from.Date)
        {
            return false;
        }

        if (query.To is DateTime to && row.SoldAt?.Date > to.Date)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(query.Search))
        {
            return true;
        }

        var search = query.Search;
        return row.Number.ToString(CultureInfo.InvariantCulture)
                .Contains(search, StringComparison.OrdinalIgnoreCase)
            || (row.CustomerName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || (row.CustomerDocument?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || (row.OperatorName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || (row.PointOfSaleName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || (row.FiscalNumber?.ToString(CultureInfo.InvariantCulture)
                .Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || (row.FiscalSeries?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
            || row.Items.Any(item =>
                item.ProductName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static SaleListItem ToList(SaleRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Number,
            row.SoldAt,
            row.CustomerName,
            row.CustomerDocument,
            row.OperatorName,
            row.PointOfSaleName,
            row.RegisterNumber,
            row.RegisterStatus,
            row.TurnNumber,
            row.TurnDate,
            row.Status,
            row.Amount,
            row.Increase,
            row.Discount,
            row.Total,
            row.Returned,
            row.Total - row.Returned,
            row.FiscalNumber,
            row.FiscalSeries,
            row.FiscalDocumentType,
            row.EmissionStatus,
            row.AccessKey,
            row.Origin,
            row.CancelledBy,
            row.CancelledAt,
            row.CancelReason);

    private static SaleDetail ToDetail(SaleRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Number,
            row.SoldAt,
            row.Status,
            null,
            row.CustomerName,
            row.CustomerDocument,
            row.Amount,
            row.Increase,
            row.Discount,
            row.Total,
            row.Returned,
            row.Total - row.Returned,
            0m,
            0m,
            0m,
            0m,
            null,
            row.Origin,
            row.FiscalDocumentType,
            row.EmissionStatus,
            row.FiscalNumber,
            row.FiscalSeries,
            row.AccessKey,
            row.RegisterNumber,
            row.RegisterStatus,
            null,
            null,
            null,
            null,
            row.OperatorName,
            row.PointOfSaleName,
            row.TurnNumber,
            row.TurnDate,
            row.CancelledBy,
            row.CancelledAt,
            row.CancelReason);
}
