using System.Globalization;
using Agilium.Manager.Application.Returns;

namespace Agilium.Authentication.Tests;

internal sealed class TestReturnReasonRepository : IReturnReasonRepository
{
    private sealed class ReasonRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }
    }

    private readonly List<ReasonRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 4900;

    public Dictionary<long, long> ReturnCounts { get; } = [];

    public TestReturnReasonRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            ReturnCounts.Clear();
            _nextId = 4900;

            _rows.Add(new ReasonRow { Id = 4701, CompanyId = 1, Name = "DESISTÊNCIA", Status = 1 });
            _rows.Add(new ReasonRow
            {
                Id = 4702, CompanyId = 1, Name = "PRODUTO VENCIDO", Status = 1
            });
            _rows.Add(new ReasonRow { Id = 4703, CompanyId = 1, Name = "INATIVO", Status = 0 });
            _rows.Add(new ReasonRow
            {
                Id = 4704, CompanyId = 2, Name = "OUTRA EMPRESA", Status = 1
            });

            ReturnCounts[4701] = 3;
        }
    }

    public Task<ReturnReasonPage> GetPageAsync(
        long companyId,
        ReturnReasonQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _rows.Where(row => row.CompanyId == companyId)
                .Select(row => new ReturnReasonItem(
                    Number(row.Id),
                    row.Name,
                    row.Status,
                    Count(ReturnCounts, row.Id)));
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
                new ReturnReasonPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<ReturnReasonItem?> GetByIdAsync(
        long companyId,
        long reasonId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == reasonId && item.CompanyId == companyId);
            return Task.FromResult(
                row is null
                    ? null
                    : new ReturnReasonItem(
                        Number(row.Id),
                        row.Name,
                        row.Status,
                        Count(ReturnCounts, row.Id)));
        }
    }

    public Task<ReturnReasonWriteResult> CreateAsync(
        long companyId,
        ReturnReasonWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = new ReasonRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Name = input.Name,
                Status = input.Status ?? 1
            };
            _rows.Add(row);
            return Task.FromResult(
                new ReturnReasonWriteResult(ReturnReasonOutcome.Success, Number(row.Id)));
        }
    }

    public Task<ReturnReasonWriteResult> UpdateAsync(
        long companyId,
        long reasonId,
        ReturnReasonWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == reasonId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(
                    new ReturnReasonWriteResult(ReturnReasonOutcome.NotFound));
            }

            row.Name = input.Name;
            row.Status = input.Status ?? row.Status;
            return Task.FromResult(
                new ReturnReasonWriteResult(ReturnReasonOutcome.Success, Number(row.Id)));
        }
    }

    public Task<ReturnReasonWriteResult> DeleteAsync(
        long companyId,
        long reasonId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == reasonId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(
                    new ReturnReasonWriteResult(ReturnReasonOutcome.NotFound));
            }

            if (Count(ReturnCounts, reasonId) > 0)
            {
                return Task.FromResult(new ReturnReasonWriteResult(ReturnReasonOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new ReturnReasonWriteResult(ReturnReasonOutcome.Success));
        }
    }

    private static long Count(Dictionary<long, long> counts, long id) =>
        counts.TryGetValue(id, out var value) ? value : 0;

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
