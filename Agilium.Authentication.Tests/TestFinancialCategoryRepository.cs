using System.Globalization;
using Agilium.Manager.Application.Finance;

namespace Agilium.Authentication.Tests;

internal sealed class TestFinancialCategoryRepository : IFinancialCategoryRepository
{
    private sealed class CategoryRow
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }
    }

    private readonly List<CategoryRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 4200;

    public Dictionary<long, long> PayableCounts { get; } = [];

    public Dictionary<long, long> ReceivableCounts { get; } = [];

    public TestFinancialCategoryRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            PayableCounts.Clear();
            ReceivableCounts.Clear();
            _nextId = 4200;

            _rows.Add(new CategoryRow { Id = 3101, Name = "CLIENTE", Status = 1 });
            _rows.Add(new CategoryRow { Id = 3102, Name = "FORNECEDOR", Status = 1 });
            _rows.Add(new CategoryRow { Id = 3103, Name = "INATIVA", Status = 0 });

            PayableCounts[3102] = 5;
            ReceivableCounts[3101] = 3;
        }
    }

    public Task<FinancialCategoryPage> GetPageAsync(
        FinancialCategoryQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _rows.Select(row => new FinancialCategoryItem(
                Number(row.Id),
                row.Name,
                row.Status));
            if (query.Status is not null)
            {
                rows = rows.Where(row => row.Status == query.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(row =>
                    row.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = rows.OrderBy(row => row.Name, StringComparer.Ordinal).ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult(
                new FinancialCategoryPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<FinancialCategoryItem?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == categoryId);
            return Task.FromResult(
                row is null
                    ? null
                    : new FinancialCategoryItem(Number(row.Id), row.Name, row.Status));
        }
    }

    public Task<FinancialCategoryWriteResult> CreateAsync(
        FinancialCategoryWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = new CategoryRow
            {
                Id = _nextId++,
                Name = input.Name,
                Status = input.Status ?? 1
            };
            _rows.Add(row);
            return Task.FromResult(
                new FinancialCategoryWriteResult(FinancialCategoryOutcome.Success, Number(row.Id)));
        }
    }

    public Task<FinancialCategoryWriteResult> UpdateAsync(
        long categoryId,
        FinancialCategoryWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == categoryId);
            if (row is null)
            {
                return Task.FromResult(
                    new FinancialCategoryWriteResult(FinancialCategoryOutcome.NotFound));
            }

            row.Name = input.Name;
            row.Status = input.Status ?? row.Status;
            return Task.FromResult(
                new FinancialCategoryWriteResult(FinancialCategoryOutcome.Success, Number(row.Id)));
        }
    }

    public Task<FinancialCategoryWriteResult> DeleteAsync(
        long categoryId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == categoryId);
            if (row is null)
            {
                return Task.FromResult(
                    new FinancialCategoryWriteResult(FinancialCategoryOutcome.NotFound));
            }

            if (Count(PayableCounts, categoryId) + Count(ReceivableCounts, categoryId) > 0)
            {
                return Task.FromResult(
                    new FinancialCategoryWriteResult(FinancialCategoryOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(
                new FinancialCategoryWriteResult(FinancialCategoryOutcome.Success));
        }
    }

    private static long Count(Dictionary<long, long> counts, long id) =>
        counts.TryGetValue(id, out var value) ? value : 0;

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
