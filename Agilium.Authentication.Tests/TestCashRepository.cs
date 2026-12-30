using System.Globalization;
using Agilium.Manager.Application.Cash;

namespace Agilium.Authentication.Tests;

internal sealed class TestCashRepository : ICashRepository
{
    private sealed record CashRegisterRow(long CompanyId, CashRegisterItem Item);

    private sealed record SaleRow(long CashRegisterId, CashSaleItem Item);

    private sealed record MovementRow(long CashRegisterId, CashMovementItem Item);

    private sealed record CoinRow(long CashRegisterId, CashCoinItem Item);

    private sealed record ShiftRow(long CompanyId, ShiftItem Item);

    private readonly Lock _gate = new();
    private readonly List<CashRegisterRow> _cashRegisters = [];
    private readonly List<SaleRow> _sales = [];
    private readonly List<MovementRow> _movements = [];
    private readonly List<CoinRow> _coins = [];
    private readonly List<ShiftRow> _shifts = [];
    private long _shiftNextId = 9200;

    public HashSet<string> OpenCashShiftIds { get; } = [];

    public TestCashRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _cashRegisters.Clear();
            _sales.Clear();
            _movements.Clear();
            _coins.Clear();
            _shifts.Clear();
            OpenCashShiftIds.Clear();
            _shiftNextId = 9200;

            _cashRegisters.Add(new CashRegisterRow(
                1,
                new CashRegisterItem(
                    "9001",
                    2392,
                    "open",
                    "Ana",
                    12,
                    "PDV 01",
                    new DateTime(2026, 12, 27, 8, 0, 0),
                    100m,
                    null,
                    550.75m)));
            _cashRegisters.Add(new CashRegisterRow(
                1,
                new CashRegisterItem(
                    "9002",
                    2391,
                    "closed",
                    "Bruno",
                    11,
                    "PDV 02",
                    new DateTime(2026, 12, 26, 8, 0, 0),
                    50m,
                    new DateTime(2026, 12, 26, 18, 0, 0),
                    320.10m)));
            _cashRegisters.Add(new CashRegisterRow(
                2,
                new CashRegisterItem(
                    "9003",
                    1,
                    "closed",
                    "Outra Empresa",
                    1,
                    "PDV 99",
                    new DateTime(2026, 1, 1, 8, 0, 0),
                    0m,
                    new DateTime(2026, 1, 1, 18, 0, 0),
                    0m)));

            _sales.Add(new SaleRow(
                9001,
                new CashSaleItem(
                    "8001",
                    1,
                    new DateTime(2026, 12, 27, 9, 15, 0),
                    100m,
                    5m,
                    0m,
                    105m,
                    "active",
                    "Cliente Um",
                    "12345678901")));
            _sales.Add(new SaleRow(
                9001,
                new CashSaleItem(
                    "8002",
                    2,
                    new DateTime(2026, 12, 27, 10, 0, 0),
                    50m,
                    0m,
                    5m,
                    45m,
                    "cancelled",
                    null,
                    null)));
            _sales.Add(new SaleRow(
                9002,
                new CashSaleItem(
                    "8003",
                    1,
                    new DateTime(2026, 12, 26, 9, 0, 0),
                    200m,
                    0m,
                    0m,
                    200m,
                    "active",
                    "Cliente Dois",
                    null)));

            _movements.Add(new MovementRow(
                9001,
                new CashMovementItem("7001", "sangria", "Retirada", 100m, "active")));
            _movements.Add(new MovementRow(
                9001,
                new CashMovementItem("7002", "suprimento", "Troco", 50m, "active")));
            _movements.Add(new MovementRow(
                9002,
                new CashMovementItem("7003", "sangria", "Cancelada", 10m, "cancelled")));

            _coins.Add(new CoinRow(
                9001,
                new CashCoinItem("6001", "DINHEIRO", 300m, 305.5m, "ana", new DateTime(2026, 12, 27, 18, 0, 0))));
            _coins.Add(new CoinRow(
                9001,
                new CashCoinItem("6002", "PIX", 250.75m, null, null, null)));
            _coins.Add(new CoinRow(
                9002,
                new CashCoinItem("6003", "DINHEIRO", 320.1m, 320.1m, null, null)));

            _shifts.Add(new ShiftRow(
                1,
                new ShiftItem(
                    "9101",
                    12,
                    new DateOnly(2026, 12, 27),
                    new DateTime(2026, 12, 27, 7, 0, 0),
                    null,
                    "Empresa Teste",
                    "ana",
                    null,
                    null)));
            _shifts.Add(new ShiftRow(
                1,
                new ShiftItem(
                    "9102",
                    11,
                    new DateOnly(2026, 12, 26),
                    new DateTime(2026, 12, 26, 7, 0, 0),
                    new DateTime(2026, 12, 26, 19, 0, 0),
                    "Empresa Teste",
                    "ana",
                    "bruno",
                    "Fechamento manual")));
            _shifts.Add(new ShiftRow(
                2,
                new ShiftItem(
                    "9103",
                    1,
                    new DateOnly(2026, 1, 1),
                    new DateTime(2026, 1, 1, 7, 0, 0),
                    new DateTime(2026, 1, 1, 19, 0, 0),
                    "Outra Empresa",
                    "outro",
                    "outro",
                    null)));
        }
    }

    public Task<CashRegisterPage> GetCashRegistersAsync(
        long companyId,
        CashRegisterQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<CashRegisterItem> rows = _cashRegisters
                .Where(row => row.CompanyId == companyId)
                .Select(row => row.Item);
            if (query.Status is int status)
            {
                var expected = status == 1 ? "open" : "closed";
                rows = rows.Where(item => item.Status == expected);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(item =>
                    item.Number.ToString(CultureInfo.InvariantCulture).Contains(search, StringComparison.Ordinal)
                    || item.OperatorName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || item.PointOfSaleName.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = rows
                .OrderByDescending(item => item.Number)
                .ThenBy(item => item.OperatorName, StringComparer.Ordinal)
                .ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult(
                new CashRegisterPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<CashRegisterItem?> GetCashRegisterAsync(
        long companyId,
        long cashRegisterId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var item = _cashRegisters
                .Where(row => row.CompanyId == companyId)
                .FirstOrDefault(row => row.Item.Id == Number(cashRegisterId))
                ?.Item;
            return Task.FromResult(item);
        }
    }

    public Task<CashSalePage?> GetSalesAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        Task.FromResult(BuildSublist(
            companyId,
            cashRegisterId,
            _sales.Where(row => row.CashRegisterId == cashRegisterId).Select(row => row.Item),
            page,
            pageSize,
            (items, total) => new CashSalePage(items, page, pageSize, total)));

    public Task<CashMovementPage?> GetMovementsAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        Task.FromResult(BuildSublist(
            companyId,
            cashRegisterId,
            _movements.Where(row => row.CashRegisterId == cashRegisterId).Select(row => row.Item),
            page,
            pageSize,
            (items, total) => new CashMovementPage(items, page, pageSize, total)));

    public Task<CashCoinPage?> GetCoinsAsync(
        long companyId,
        long cashRegisterId,
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        Task.FromResult(BuildSublist(
            companyId,
            cashRegisterId,
            _coins.Where(row => row.CashRegisterId == cashRegisterId).Select(row => row.Item),
            page,
            pageSize,
            (items, total) => new CashCoinPage(items, page, pageSize, total)));

    public Task<ShiftPage> GetShiftsAsync(
        long companyId,
        ShiftQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<ShiftItem> rows = _shifts
                .Where(row => row.CompanyId == companyId)
                .Select(row => row.Item);
            if (query.DateFrom is DateOnly from)
            {
                rows = rows.Where(item => item.Date >= from);
            }

            if (query.DateTo is DateOnly to)
            {
                rows = rows.Where(item => item.Date <= to);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(item =>
                    item.CompanyName.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (item.OpenedBy?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (item.ClosedBy?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (item.Notes?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (item.Number?.ToString(CultureInfo.InvariantCulture)
                        .Contains(search, StringComparison.Ordinal) ?? false));
            }

            var ordered = rows
                .OrderByDescending(item => item.OpenedAt)
                .ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult(new ShiftPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<ShiftItem?> GetOpenShiftAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var item = _shifts
                .Where(row => row.CompanyId == companyId && row.Item.ClosedAt is null)
                .OrderByDescending(row => row.Item.OpenedAt)
                .Select(row => row.Item)
                .FirstOrDefault();
            return Task.FromResult(item);
        }
    }

    public Task<ShiftWriteResult> OpenShiftAsync(
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_shifts.Any(row => row.CompanyId == companyId && row.Item.ClosedAt is null))
            {
                return Task.FromResult(new ShiftWriteResult(ShiftWriteOutcome.AlreadyOpen));
            }

            var today = new DateOnly(2026, 12, 28);
            var number = _shifts
                .Where(row => row.CompanyId == companyId && row.Item.Date == today)
                .Select(row => row.Item.Number ?? 0)
                .DefaultIfEmpty(0)
                .Max() + 1;
            var id = Number(_shiftNextId++);
            var item = new ShiftItem(
                id,
                number,
                today,
                new DateTime(2026, 12, 28, 7, 0, 0),
                null,
                "Empresa Teste",
                "tester",
                null,
                null);
            _shifts.Add(new ShiftRow(companyId, item));
            return Task.FromResult(
                new ShiftWriteResult(ShiftWriteOutcome.Success, id, number));
        }
    }

    public Task<ShiftWriteResult> CloseShiftAsync(
        long companyId,
        long userId,
        long shiftId,
        string? observations,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var index = _shifts.FindIndex(row =>
                row.CompanyId == companyId && row.Item.Id == Number(shiftId));
            if (index < 0)
            {
                return Task.FromResult(new ShiftWriteResult(ShiftWriteOutcome.NotFound));
            }

            var item = _shifts[index].Item;
            if (item.ClosedAt is not null)
            {
                return Task.FromResult(new ShiftWriteResult(ShiftWriteOutcome.AlreadyClosed));
            }

            if (OpenCashShiftIds.Contains(item.Id))
            {
                return Task.FromResult(new ShiftWriteResult(ShiftWriteOutcome.HasOpenCash));
            }

            _shifts[index] = new ShiftRow(
                companyId,
                item with
                {
                    ClosedAt = new DateTime(2026, 12, 28, 19, 0, 0),
                    ClosedBy = "tester",
                    Notes = observations
                });
            return Task.FromResult(
                new ShiftWriteResult(ShiftWriteOutcome.Success, item.Id, item.Number));
        }
    }

    public Task<CashCoinCorrectionResult> CorrectCoinAsync(
        long companyId,
        long userId,
        long cashRegisterId,
        long coinId,
        decimal correctedAmount,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var cashOwned = _cashRegisters.Any(row =>
                row.CompanyId == companyId && row.Item.Id == Number(cashRegisterId));
            if (!cashOwned)
            {
                return Task.FromResult(
                    new CashCoinCorrectionResult(CashCoinCorrectionOutcome.CashRegisterNotFound));
            }

            var index = _coins.FindIndex(row =>
                row.CashRegisterId == cashRegisterId && row.Item.Id == Number(coinId));
            if (index < 0)
            {
                return Task.FromResult(
                    new CashCoinCorrectionResult(CashCoinCorrectionOutcome.CoinNotFound));
            }

            var updated = _coins[index].Item with
            {
                CorrectedAmount = correctedAmount,
                CorrectionUserName = "tester",
                CorrectedAt = new DateTime(2026, 12, 28, 10, 30, 0)
            };
            _coins[index] = new CoinRow(cashRegisterId, updated);
            return Task.FromResult(
                new CashCoinCorrectionResult(CashCoinCorrectionOutcome.Success, updated));
        }
    }

    private TPage? BuildSublist<TRow, TPage>(
        long companyId,
        long cashRegisterId,
        IEnumerable<TRow> rows,
        int page,
        int pageSize,
        Func<TRow[], long, TPage> build)
        where TPage : class
    {
        lock (_gate)
        {
            var owns = _cashRegisters.Any(row =>
                row.CompanyId == companyId && row.Item.Id == Number(cashRegisterId));
            if (!owns)
            {
                return null;
            }

            var all = rows.ToArray();
            var items = all
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToArray();
            return build(items, all.LongLength);
        }
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
