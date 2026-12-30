using System.Globalization;
using Agilium.Manager.Application.Units;

namespace Agilium.Authentication.Tests;

internal sealed class TestUnitRepository : IUnitRepository
{
    private sealed class UnitRow
    {
        public long Id { get; set; }

        public string Sigla { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public int Status { get; set; }
    }

    private readonly List<UnitRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 305;

    public long? InUseUnitId { get; set; }

    public TestUnitRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            InUseUnitId = null;
            _nextId = 305;
            _rows.Add(new UnitRow { Id = 301, Sigla = "CX", Description = "Caixa", Status = 1 });
            _rows.Add(new UnitRow
            {
                Id = 302,
                Sigla = "KG",
                Description = "Quilograma",
                Status = 0
            });
            _rows.Add(new UnitRow { Id = 303, Sigla = "UN", Description = "Unidade", Status = 1 });
        }
    }

    public Task<UnitPage> GetPageAsync(UnitQuery query, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<UnitRow> filtered = _rows;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row =>
                    row.Sigla.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || row.Description.Contains(query.Search, StringComparison.OrdinalIgnoreCase));
            }

            if (query.Status is int status)
            {
                filtered = filtered.Where(row => row.Status == status);
            }

            var ordered = filtered
                .OrderBy(row => row.Sigla, StringComparer.Ordinal)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(
                new UnitPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<UnitDetail?> GetByIdAsync(long unitId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == unitId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<UnitWriteResult> CreateAsync(
        UnitWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (SiglaExists(input.Sigla, 0))
            {
                return Task.FromResult(new UnitWriteResult(UnitWriteOutcome.SiglaInUse));
            }

            var row = new UnitRow
            {
                Id = _nextId++,
                Sigla = input.Sigla,
                Description = input.Description,
                Status = input.Status ?? 1
            };
            _rows.Add(row);
            return Task.FromResult(new UnitWriteResult(
                UnitWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<UnitWriteResult> UpdateAsync(
        long unitId,
        UnitWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == unitId);
            if (row is null)
            {
                return Task.FromResult(new UnitWriteResult(UnitWriteOutcome.NotFound));
            }

            if (SiglaExists(input.Sigla, unitId))
            {
                return Task.FromResult(new UnitWriteResult(UnitWriteOutcome.SiglaInUse));
            }

            row.Sigla = input.Sigla;
            row.Description = input.Description;
            row.Status = input.Status ?? row.Status;
            return Task.FromResult(new UnitWriteResult(
                UnitWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<UnitWriteResult> DeleteAsync(long unitId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == unitId);
            if (row is null)
            {
                return Task.FromResult(new UnitWriteResult(UnitWriteOutcome.NotFound));
            }

            if (InUseUnitId == unitId)
            {
                return Task.FromResult(new UnitWriteResult(UnitWriteOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new UnitWriteResult(
                UnitWriteOutcome.Success,
                unitId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private bool SiglaExists(string sigla, long ignoreUnitId) =>
        _rows.Any(row =>
            row.Id != ignoreUnitId
            && string.Equals(row.Sigla, sigla, StringComparison.OrdinalIgnoreCase));

    private static UnitListItem ToListItem(UnitRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Sigla,
            row.Description,
            row.Status);

    private static UnitDetail ToDetail(UnitRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Sigla,
            row.Description,
            row.Status);
}
