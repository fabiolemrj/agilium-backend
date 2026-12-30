using System.Globalization;
using Agilium.Manager.Application.Inventory;

namespace Agilium.Authentication.Tests;

internal sealed class TestInventoryRepository : IInventoryRepository
{
    private sealed class StockRow
    {
        public long Id { get; set; }

        public string Description { get; set; } = string.Empty;

        public int Type { get; set; }

        public double Capacity { get; set; }

        public int Status { get; set; }

        public List<InventoryProduct> Products { get; } = [];

        public List<InventoryMovement> Movements { get; } = [];

        public List<InventoryComposition> Composition { get; } = [];
    }

    private readonly List<StockRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 605;

    public long? InUseStockId { get; set; }

    public TestInventoryRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            InUseStockId = null;
            _nextId = 605;

            var tank = new StockRow
            {
                Id = 601,
                Description = "Tanque 01",
                Type = 1,
                Capacity = 15000,
                Status = 1
            };
            tank.Products.Add(new InventoryProduct("1001", "000001", "Gasolina Comum", 12000.5, 5.1, 5));
            tank.Products.Add(new InventoryProduct("1002", "000002", "Etanol Hidratado", 3000, 3.9, 3.95));
            tank.Movements.Add(new InventoryMovement(
                "701",
                new DateTime(2026, 12, 20, 8, 30, 0, DateTimeKind.Unspecified),
                "000001",
                "Gasolina Comum",
                1,
                1000,
                "tester",
                "Compra inicial"));
            tank.Movements.Add(new InventoryMovement(
                "702",
                new DateTime(2026, 12, 21, 19, 10, 0, DateTimeKind.Unspecified),
                "000002",
                "Etanol Hidratado",
                2,
                150.25,
                "tester",
                "Venda PDV"));
            tank.Composition.Add(new InventoryComposition(
                "801",
                "000010",
                "Kit Revisão",
                "000011",
                "Óleo 5W30",
                2,
                45.5));
            _rows.Add(tank);

            _rows.Add(new StockRow
            {
                Id = 602,
                Description = "Almoxarifado Central",
                Type = 2,
                Capacity = 0,
                Status = 1
            });
            _rows.Add(new StockRow
            {
                Id = 603,
                Description = "Estoque Inativo",
                Type = 2,
                Capacity = 0,
                Status = 0
            });
        }
    }

    public Task<InventoryPage> GetPageAsync(
        long companyId,
        InventoryQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<StockRow> filtered = _rows;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row => row.Description.Contains(
                    query.Search,
                    StringComparison.OrdinalIgnoreCase));
            }

            if (query.Status is int status)
            {
                filtered = filtered.Where(row => row.Status == status);
            }

            if (query.Type is int type)
            {
                filtered = filtered.Where(row => row.Type == type);
            }

            var ordered = filtered
                .OrderBy(row => row.Description, StringComparer.Ordinal)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(
                new InventoryPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<InventoryDetail?> GetByIdAsync(
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == stockId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<InventoryWriteResult> CreateAsync(
        long companyId,
        InventoryWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = new StockRow
            {
                Id = _nextId++,
                Description = input.Description,
                Type = input.Type ?? 1,
                Capacity = input.Capacity ?? 0,
                Status = input.Status ?? 1
            };
            _rows.Add(row);
            return Task.FromResult(new InventoryWriteResult(
                InventoryWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryWriteResult> UpdateAsync(
        long companyId,
        long stockId,
        InventoryWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == stockId);
            if (row is null)
            {
                return Task.FromResult(new InventoryWriteResult(InventoryWriteOutcome.NotFound));
            }

            row.Description = input.Description;
            row.Type = input.Type ?? row.Type;
            row.Capacity = input.Capacity ?? row.Capacity;
            row.Status = input.Status ?? row.Status;
            return Task.FromResult(new InventoryWriteResult(
                InventoryWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryWriteResult> DeleteAsync(
        long companyId,
        long stockId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == stockId);
            if (row is null)
            {
                return Task.FromResult(new InventoryWriteResult(InventoryWriteOutcome.NotFound));
            }

            if (InUseStockId == stockId)
            {
                return Task.FromResult(new InventoryWriteResult(InventoryWriteOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new InventoryWriteResult(
                InventoryWriteOutcome.Success,
                stockId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryProductPage?> GetProductsAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == stockId);
            if (row is null)
            {
                return Task.FromResult<InventoryProductPage?>(null);
            }

            IEnumerable<InventoryProduct> filtered = row.Products;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(product =>
                    product.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || product.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = filtered.ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult<InventoryProductPage?>(
                new InventoryProductPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<InventoryMovementPage?> GetMovementsAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == stockId);
            if (row is null)
            {
                return Task.FromResult<InventoryMovementPage?>(null);
            }

            var ordered = row.Movements.ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult<InventoryMovementPage?>(
                new InventoryMovementPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<InventoryCompositionPage?> GetCompositionAsync(
        long companyId,
        long stockId,
        InventoryRecordQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == stockId);
            if (row is null)
            {
                return Task.FromResult<InventoryCompositionPage?>(null);
            }

            var ordered = row.Composition.ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult<InventoryCompositionPage?>(
                new InventoryCompositionPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    private static InventoryListItem ToListItem(StockRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Description,
            row.Type,
            row.Capacity,
            row.Status,
            row.Products.Count);

    private static InventoryDetail ToDetail(StockRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Description,
            row.Type,
            row.Capacity,
            row.Status,
            row.Products.Count);
}
