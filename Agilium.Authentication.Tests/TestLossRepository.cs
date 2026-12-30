using System.Globalization;
using Agilium.Manager.Application.Losses;

namespace Agilium.Authentication.Tests;

internal sealed class TestLossRepository : ILossRepository
{
    private sealed class LossRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; } = 1;

        public string Code { get; set; } = string.Empty;

        public DateTime? OccurredAt { get; set; }

        public long ProductId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string? Unit { get; set; }

        public long StockId { get; set; }

        public string StockDescription { get; set; } = string.Empty;

        public double Quantity { get; set; }

        public int Movement { get; set; }

        public int Reason { get; set; }

        public string? UserName { get; set; }

        public string? Observation { get; set; }

        public double? AverageCost { get; set; }

        public long? HistoryId { get; set; }
    }

    private static readonly (long Id, string Code, string Name, string? Unit)[] ProductOptions =
    [
        (401, "P0001", "Café Torrado", "UN"),
        (402, "P0002", "Açúcar", "KG"),
        (403, "P0003", "Detergente", "UN")
    ];

    private readonly List<LossRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 505;
    private long _nextHistoryId;

    public long? BlockedProductId { get; set; }

    public long? MissingStockId { get; set; }

    public long? MissingProductId { get; set; }

    public List<RecordedMovement> Movements { get; } = [];

    public TestLossRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            Movements.Clear();
            BlockedProductId = 499;
            MissingStockId = 399;
            MissingProductId = 399;
            _nextId = 505;
            _nextHistoryId = 9004;
            _rows.Add(new LossRow
            {
                Id = 501,
                Code = "000001",
                OccurredAt = new DateTime(2026, 12, 20, 10, 30, 0),
                ProductId = 401,
                ProductName = "Café Torrado",
                Unit = "UN",
                StockId = 301,
                StockDescription = "Loja",
                Quantity = 5,
                Movement = LossMovement.Loss,
                Reason = LossReasonType.Breakage,
                UserName = "Maria",
                Observation = "Quebra no transporte",
                AverageCost = 18.5,
                HistoryId = 9001
            });
            _rows.Add(new LossRow
            {
                Id = 502,
                Code = "000002",
                OccurredAt = new DateTime(2026, 12, 21, 9, 0, 0),
                ProductId = 402,
                ProductName = "Açúcar",
                Unit = "KG",
                StockId = 302,
                StockDescription = "Depósito",
                Quantity = 12.5,
                Movement = LossMovement.Surplus,
                Reason = LossReasonType.BalanceAdjustment,
                UserName = "João",
                Observation = null,
                AverageCost = 4.2,
                HistoryId = 9002
            });
            _rows.Add(new LossRow
            {
                Id = 503,
                Code = "000003",
                OccurredAt = new DateTime(2026, 12, 21, 15, 0, 0),
                ProductId = 401,
                ProductName = "Café Torrado",
                Unit = "UN",
                StockId = 301,
                StockDescription = "Loja",
                Quantity = 1.25,
                Movement = LossMovement.Loss,
                Reason = LossReasonType.Expired,
                UserName = "Maria",
                Observation = "Vencido",
                AverageCost = 18.5,
                HistoryId = 9003
            });
        }
    }

    public Task<LossPage> GetPageAsync(
        long companyId,
        LossQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<LossRow> filtered = _rows.Where(row => row.CompanyId == companyId);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row =>
                    row.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || row.ProductName.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || row.StockDescription.Contains(
                        query.Search,
                        StringComparison.OrdinalIgnoreCase)
                    || (row.UserName?.Contains(
                        query.Search,
                        StringComparison.OrdinalIgnoreCase) ?? false));
            }

            if (query.Movement is int movement)
            {
                filtered = filtered.Where(row => row.Movement == movement);
            }

            if (query.Reason is int reason)
            {
                filtered = filtered.Where(row => row.Reason == reason);
            }

            if (query.DateFrom is DateTime from)
            {
                filtered = filtered.Where(row => row.OccurredAt >= from);
            }

            if (query.DateTo is DateTime to)
            {
                var exclusiveEnd = to.AddDays(1);
                filtered = filtered.Where(row => row.OccurredAt < exclusiveEnd);
            }

            var ordered = filtered
                .OrderByDescending(row => row.OccurredAt)
                .ThenByDescending(row => row.Id)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(
                new LossPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<LossDetail?> GetByIdAsync(
        long companyId,
        long lossId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == lossId && item.CompanyId == companyId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<LossLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var stocks = _rows
                .Where(row => row.CompanyId == companyId)
                .Select(row => new LossStockOption(
                    row.StockId.ToString(CultureInfo.InvariantCulture),
                    row.StockDescription))
                .Distinct()
                .OrderBy(option => option.StockId, StringComparer.Ordinal)
                .ToArray();
            return Task.FromResult(new LossLookups(stocks));
        }
    }

    public Task<LossProductOption[]> SearchProductsAsync(
        long companyId,
        string? search,
        CancellationToken cancellationToken)
    {
        var options = ProductOptions
            .Where(option => string.IsNullOrWhiteSpace(search)
                || option.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || option.Code.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(option => new LossProductOption(
                option.Id.ToString(CultureInfo.InvariantCulture),
                option.Code,
                option.Name,
                option.Unit))
            .ToArray();
        return Task.FromResult(options);
    }

    public Task<LossWriteResult> CreateAsync(
        long companyId,
        long userId,
        string userName,
        LossWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (MissingStockId == input.StockId
                || !_rows.Any(row => row.CompanyId == companyId && row.StockId == input.StockId))
            {
                return Task.FromResult(new LossWriteResult(LossWriteOutcome.StockNotFound));
            }

            if (BlockedProductId == input.ProductId)
            {
                return Task.FromResult(new LossWriteResult(LossWriteOutcome.BlockedProduct));
            }

            if (MissingProductId == input.ProductId
                || !ProductOptions.Any(option => option.Id == input.ProductId))
            {
                return Task.FromResult(new LossWriteResult(LossWriteOutcome.ProductNotFound));
            }

            var nextCode = _rows
                .Where(row => row.CompanyId == companyId)
                .Select(row => int.Parse(row.Code, CultureInfo.InvariantCulture))
                .DefaultIfEmpty(0)
                .Max() + 1;
            var code = nextCode.ToString("D6", CultureInfo.InvariantCulture);
            var stock = _rows.First(row =>
                row.CompanyId == companyId && row.StockId == input.StockId);
            var product = ProductOptions.First(option => option.Id == input.ProductId);
            var row = new LossRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = code,
                OccurredAt = DateTime.Now,
                ProductId = product.Id,
                ProductName = product.Name,
                Unit = product.Unit,
                StockId = stock.StockId,
                StockDescription = stock.StockDescription,
                Quantity = input.Quantity,
                Movement = input.Movement,
                Reason = input.Reason,
                UserName = userName,
                Observation = input.Observation,
                AverageCost = 18.5,
                HistoryId = _nextHistoryId++
            };
            _rows.Add(row);
            Movements.Add(new RecordedMovement(
                row.StockId,
                row.ProductId,
                row.Movement,
                row.Quantity,
                userName,
                LossRules.BuildHistoryDescription(
                    row.Movement,
                    row.Reason,
                    row.Code,
                    row.Observation)));
            return Task.FromResult(new LossWriteResult(
                LossWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code));
        }
    }

    public Task<LossWriteResult> UpdateAsync(
        long companyId,
        long lossId,
        LossWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == lossId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new LossWriteResult(LossWriteOutcome.NotFound));
            }

            var editable = row.StockId == input.StockId
                && row.ProductId == input.ProductId
                && row.Movement == input.Movement
                && Math.Abs(row.Quantity - input.Quantity) < 0.0000001;
            if (!editable)
            {
                return Task.FromResult(new LossWriteResult(LossWriteOutcome.NotEditable));
            }

            row.Reason = input.Reason;
            row.Observation = input.Observation;
            return Task.FromResult(new LossWriteResult(
                LossWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code));
        }
    }

    public Task<LossWriteResult> DeleteAsync(
        long companyId,
        long lossId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == lossId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new LossWriteResult(LossWriteOutcome.NotFound));
            }

            _rows.Remove(row);
            return Task.FromResult(new LossWriteResult(
                LossWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code));
        }
    }

    private static LossListItem ToListItem(LossRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.OccurredAt,
            row.ProductId.ToString(CultureInfo.InvariantCulture),
            row.ProductName,
            row.Unit,
            row.StockId.ToString(CultureInfo.InvariantCulture),
            row.StockDescription,
            row.Quantity,
            row.Movement,
            row.Reason,
            row.UserName,
            row.Observation);

    private static LossDetail ToDetail(LossRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.OccurredAt,
            row.ProductId.ToString(CultureInfo.InvariantCulture),
            row.ProductName,
            row.Unit,
            row.StockId.ToString(CultureInfo.InvariantCulture),
            row.StockDescription,
            row.Quantity,
            row.Movement,
            row.Reason,
            row.UserName,
            row.Observation,
            row.AverageCost,
            row.HistoryId?.ToString(CultureInfo.InvariantCulture));

    internal sealed record RecordedMovement(
        long StockId,
        long ProductId,
        int Movement,
        double Quantity,
        string UserName,
        string Description);
}
