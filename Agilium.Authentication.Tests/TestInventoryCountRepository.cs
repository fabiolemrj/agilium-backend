using System.Globalization;
using Agilium.Manager.Application.InventoryCounts;

namespace Agilium.Authentication.Tests;

internal sealed class TestInventoryCountRepository : IInventoryCountRepository
{
    private sealed class CountRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public DateTime? Date { get; set; }

        public int Status { get; set; }

        public int AnalysisType { get; set; }

        public long StockId { get; set; }

        public string StockDescription { get; set; } = string.Empty;

        public string? Observation { get; set; }

        public List<ItemRow> Items { get; } = [];
    }

    private sealed class ItemRow
    {
        public long Id { get; set; }

        public long ProductId { get; set; }

        public string? AnalysisUser { get; set; }

        public DateTime? AnalyzedAt { get; set; }

        public double? AnalyzedQuantity { get; set; }

        public double? StockQuantity { get; set; }

        public double? AverageCost { get; set; }
    }

    private sealed record ProductRow(
        long Id,
        string Code,
        string Name,
        string? Group,
        string Type,
        double StockQuantity);

    private static readonly Dictionary<long, string> Stocks = new()
    {
        [601] = "Estoque Principal",
        [602] = "Almoxarifado"
    };

    private static readonly Dictionary<long, string> Groups = new()
    {
        [1] = "Combustíveis",
        [2] = "Lubrificantes"
    };

    private static readonly ProductRow[] Products =
    [
        new(1001, "000001", "Gasolina Comum", "Combustíveis", "1", 12000.5),
        new(1002, "000002", "Etanol Hidratado", "Combustíveis", "1", 3000),
        new(1003, "000003", "Óleo 5W30", "Lubrificantes", "1", 8),
        new(1004, "000004", "Filtro de Óleo", "Lubrificantes", "1", 0),
        new(1005, "000005", "Kit Revisão", "Lubrificantes", "3", 5)
    ];

    private static readonly Dictionary<long, long[]> StockProducts = new()
    {
        [601] = [1001, 1002, 1003],
        [602] = [1003, 1004]
    };

    private readonly List<CountRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 807;
    private long _nextItemId = 8071;
    private long _nextCode = 4;

    public TestInventoryCountRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _nextId = 807;
            _nextItemId = 8071;
            _nextCode = 4;

            _rows.Add(new CountRow
            {
                Id = 701,
                Code = "000001",
                Description = "Inventário Aberto",
                Date = new DateTime(2026, 12, 1),
                Status = InventoryCountStatus.Open,
                AnalysisType = InventoryCountAnalysisType.Manual,
                StockId = 601,
                StockDescription = "Estoque Principal",
                Observation = "Contagem inicial"
            });

            var running = new CountRow
            {
                Id = 702,
                Code = "000002",
                Description = "Inventário Em Execução",
                Date = new DateTime(2026, 12, 10),
                Status = InventoryCountStatus.InProgress,
                AnalysisType = InventoryCountAnalysisType.Manual,
                StockId = 601,
                StockDescription = "Estoque Principal"
            };
            running.Items.Add(new ItemRow
            {
                Id = 7021,
                ProductId = 1001,
                StockQuantity = 12000.5
            });
            running.Items.Add(new ItemRow
            {
                Id = 7022,
                ProductId = 1002,
                AnalysisUser = "tester",
                AnalyzedAt = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Unspecified),
                AnalyzedQuantity = 2990,
                StockQuantity = 3000,
                AverageCost = 3.9
            });
            _rows.Add(running);

            var finished = new CountRow
            {
                Id = 703,
                Code = "000003",
                Description = "Inventário Concluído",
                Date = new DateTime(2026, 12, 15),
                Status = InventoryCountStatus.Finished,
                AnalysisType = InventoryCountAnalysisType.Manual,
                StockId = 602,
                StockDescription = "Almoxarifado"
            };
            finished.Items.Add(new ItemRow
            {
                Id = 7031,
                ProductId = 1003,
                AnalysisUser = "tester",
                AnalyzedAt = new DateTime(2026, 12, 16, 9, 30, 0, DateTimeKind.Unspecified),
                AnalyzedQuantity = 10,
                StockQuantity = 8,
                AverageCost = 40
            });
            _rows.Add(finished);

            _rows.Add(new CountRow
            {
                Id = 704,
                Code = "000004",
                Description = "Inventário Cancelado",
                Date = new DateTime(2026, 12, 18),
                Status = InventoryCountStatus.Cancelled,
                AnalysisType = InventoryCountAnalysisType.App,
                StockId = 602,
                StockDescription = "Almoxarifado"
            });
        }
    }

    public Task<InventoryCountPage> GetPageAsync(
        long companyId,
        InventoryCountQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var filtered = _rows.Where(row => Matches(row, query));
            var ordered = filtered
                .OrderBy(row => row.Date)
                .ThenBy(row => row.Code, StringComparer.Ordinal)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToList)
                .ToArray();
            return Task.FromResult(
                new InventoryCountPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<InventoryCountDetail?> GetByIdAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<InventoryCountLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken) =>
        Task.FromResult(new InventoryCountLookups(
            [
                new InventoryCountStockOption("602", "Almoxarifado"),
                new InventoryCountStockOption("601", "Estoque Principal")
            ],
            [
                new InventoryCountGroupOption("1", "Combustíveis"),
                new InventoryCountGroupOption("2", "Lubrificantes")
            ]));

    public Task<InventoryCountProductOption[]?> SearchProductsAsync(
        long companyId,
        long countId,
        string? search,
        long? groupId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult<InventoryCountProductOption[]?>(null);
            }

            var existing = row.Items.Select(item => item.ProductId).ToHashSet();
            var groupName = groupId is null ? null : Groups.GetValueOrDefault(groupId.Value);
            var options = Products
                .Where(product => !existing.Contains(product.Id))
                .Where(product => groupName is null || product.Group == groupName)
                .Where(product => string.IsNullOrWhiteSpace(search)
                    || product.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                    || product.Code.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(product => product.Name, StringComparer.Ordinal)
                .Take(200)
                .Select(product => new InventoryCountProductOption(
                    product.Id.ToString(CultureInfo.InvariantCulture),
                    product.Code,
                    product.Name,
                    product.Group))
                .ToArray();
            return Task.FromResult<InventoryCountProductOption[]?>(options);
        }
    }

    public Task<InventoryCountItemPage?> GetItemsAsync(
        long companyId,
        long countId,
        InventoryCountItemQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult<InventoryCountItemPage?>(null);
            }

            var filtered = row.Items.Select(item => (Item: item, Product: FindProduct(item.ProductId)));
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(pair =>
                    pair.Product.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || pair.Product.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = filtered
                .OrderBy(pair => pair.Product.Name, StringComparer.Ordinal)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(pair => ToItem(pair.Item, pair.Product))
                .ToArray();
            return Task.FromResult<InventoryCountItemPage?>(
                new InventoryCountItemPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<InventoryCountWriteResult> CreateAsync(
        long companyId,
        InventoryCountWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!Stocks.TryGetValue(input.StockId, out var stockDescription))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.StockNotFound));
            }

            var row = new CountRow
            {
                Id = _nextId++,
                Code = _nextCode.ToString("D6", CultureInfo.InvariantCulture),
                Description = input.Description,
                Date = input.Date ?? DateTime.Today,
                Status = InventoryCountStatus.Open,
                AnalysisType = input.AnalysisType ?? InventoryCountAnalysisType.Manual,
                StockId = input.StockId,
                StockDescription = stockDescription,
                Observation = input.Observation
            };
            _nextCode++;
            _rows.Add(row);
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryCountWriteResult> UpdateAsync(
        long companyId,
        long countId,
        InventoryCountWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status != InventoryCountStatus.Open)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable));
            }

            if (!Stocks.TryGetValue(input.StockId, out var stockDescription))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.StockNotFound));
            }

            row.Description = input.Description;
            row.StockId = input.StockId;
            row.StockDescription = stockDescription;
            row.Date = input.Date ?? row.Date;
            row.AnalysisType = input.AnalysisType ?? row.AnalysisType;
            row.Observation = input.Observation;
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryCountWriteResult> CancelAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable));
            }

            row.Status = InventoryCountStatus.Cancelled;
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryCountWriteResult> StartAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status != InventoryCountStatus.Open)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotOpen));
            }

            if (row.AnalysisType == InventoryCountAnalysisType.Manual)
            {
                RefreshStock(row);
            }

            row.Status = InventoryCountStatus.InProgress;
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryCountWriteResult> RefreshStockQuantitiesAsync(
        long companyId,
        long countId,
        long userId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            RefreshStock(row);
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryCountWriteResult> FinishAsync(
        long companyId,
        long countId,
        long userId,
        string userName,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status != InventoryCountStatus.InProgress)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotInProgress));
            }

            if (row.Items.Any(item => item.AnalyzedAt is null))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.PendingItems));
            }

            var movements = 0;
            foreach (var item in row.Items)
            {
                var product = FindProduct(item.ProductId);
                item.AverageCost ??= product.StockQuantity;
                var difference = (item.StockQuantity ?? 0) - (item.AnalyzedQuantity ?? 0);
                if (Math.Abs(difference) > 0 && product.Type is "2" or "3")
                {
                    return Task.FromResult(
                        new InventoryCountWriteResult(InventoryCountWriteOutcome.BlockedProduct));
                }

                if (Math.Abs(difference) > 0)
                {
                    movements++;
                }
            }

            row.Status = InventoryCountStatus.Finished;
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                movements));
        }
    }

    public Task<InventoryCountWriteResult> AddItemsAsync(
        long companyId,
        long countId,
        long userId,
        IReadOnlyList<long> productIds,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable));
            }

            if (productIds.Any(id => Products.All(product => product.Id != id)))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.ProductNotFound));
            }

            var existing = row.Items.Select(item => item.ProductId).ToHashSet();
            var inserted = 0;
            foreach (var productId in productIds.Distinct())
            {
                if (!existing.Add(productId))
                {
                    continue;
                }

                row.Items.Add(new ItemRow
                {
                    Id = _nextItemId++,
                    ProductId = productId
                });
                inserted++;
            }

            if (inserted > 0
                && row.Status == InventoryCountStatus.InProgress
                && row.AnalysisType == InventoryCountAnalysisType.Manual)
            {
                RefreshStock(row);
            }

            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                inserted));
        }
    }

    public Task<InventoryCountWriteResult> AddStockItemsAsync(
        long companyId,
        long countId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable));
            }

            var inserted = 0;
            var existing = row.Items.Select(item => item.ProductId).ToHashSet();
            foreach (var productId in StockProducts[row.StockId])
            {
                if (!existing.Add(productId))
                {
                    continue;
                }

                row.Items.Add(new ItemRow
                {
                    Id = _nextItemId++,
                    ProductId = productId
                });
                inserted++;
            }

            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                inserted));
        }
    }

    public Task<InventoryCountWriteResult> UpdateItemAsync(
        long companyId,
        long countId,
        long itemId,
        long userId,
        double quantity,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable));
            }

            var item = row.Items.FirstOrDefault(entry => entry.Id == itemId);
            if (item is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.ItemNotFound));
            }

            item.AnalyzedQuantity = quantity;
            item.AnalyzedAt = DateTime.Now;
            item.AnalysisUser = "tester";
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                item.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<InventoryCountWriteResult> RemoveItemAsync(
        long companyId,
        long countId,
        long itemId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == countId);
            if (row is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotFound));
            }

            if (row.Status is not (InventoryCountStatus.Open or InventoryCountStatus.InProgress))
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.NotEditable));
            }

            var item = row.Items.FirstOrDefault(entry => entry.Id == itemId);
            if (item is null)
            {
                return Task.FromResult(
                    new InventoryCountWriteResult(InventoryCountWriteOutcome.ItemNotFound));
            }

            row.Items.Remove(item);
            return Task.FromResult(new InventoryCountWriteResult(
                InventoryCountWriteOutcome.Success,
                itemId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private static void RefreshStock(CountRow row)
    {
        foreach (var item in row.Items)
        {
            var product = FindProduct(item.ProductId);
            if (!StockProducts[row.StockId].Contains(item.ProductId))
            {
                continue;
            }

            item.StockQuantity = product.StockQuantity;
            item.AnalyzedAt = DateTime.Now;
            item.AnalysisUser = "tester";
        }
    }

    private static bool Matches(CountRow row, InventoryCountQuery query)
    {
        if (query.Status is int status && row.Status != status)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(query.Search))
        {
            return true;
        }

        var search = query.Search;
        return row.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
            || row.Description.Contains(search, StringComparison.OrdinalIgnoreCase)
            || row.StockDescription.Contains(search, StringComparison.OrdinalIgnoreCase)
            || (row.Date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                .Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static InventoryCountListItem ToList(CountRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Description,
            row.Date,
            row.Status,
            row.AnalysisType,
            row.StockId.ToString(CultureInfo.InvariantCulture),
            row.StockDescription,
            row.Items.Count,
            row.Items.Count(item => item.AnalyzedAt is not null));

    private static InventoryCountDetail ToDetail(CountRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Description,
            row.Date,
            row.Status,
            row.AnalysisType,
            row.StockId.ToString(CultureInfo.InvariantCulture),
            row.StockDescription,
            row.Observation,
            row.Items.Count,
            row.Items.Count(item => item.AnalyzedAt is not null));

    private static InventoryCountItem ToItem(ItemRow item, ProductRow product) =>
        new(
            item.Id.ToString(CultureInfo.InvariantCulture),
            item.ProductId.ToString(CultureInfo.InvariantCulture),
            product.Code,
            product.Name,
            product.Group,
            item.AnalysisUser,
            item.AnalyzedAt,
            item.AnalyzedQuantity,
            item.StockQuantity,
            item.AverageCost,
            Math.Round(Math.Abs((item.StockQuantity ?? 0) - (item.AnalyzedQuantity ?? 0)), 3),
            (item.StockQuantity ?? 0) > (item.AnalyzedQuantity ?? 0)
                ? "P"
                : (item.StockQuantity ?? 0) < (item.AnalyzedQuantity ?? 0)
                    ? "S"
                    : string.Empty);

    private static ProductRow FindProduct(long productId) =>
        Products.First(product => product.Id == productId);
}
