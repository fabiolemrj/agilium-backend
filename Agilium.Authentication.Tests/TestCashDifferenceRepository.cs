using System.Globalization;
using Agilium.Manager.Application.Reports;

namespace Agilium.Authentication.Tests;

internal sealed class TestCashDifferenceRepository : ICashDifferenceRepository
{
    private sealed class Row
    {
        public long CashRegisterId { get; set; }

        public long CompanyId { get; set; } = 1;

        public int RegisterNumber { get; set; }

        public long OperatorId { get; set; }

        public string OperatorName { get; set; } = string.Empty;

        public double OpeningAmount { get; set; }

        public double ClosingAmount { get; set; }

        public DateTime OpenedAt { get; set; }

        public DateTime ClosedAt { get; set; }
    }

    private readonly List<Row> _rows = [];
    private readonly Lock _gate = new();

    public TestCashDifferenceRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _rows.Add(new Row
            {
                CashRegisterId = 2388,
                RegisterNumber = 2388,
                OperatorId = 11,
                OperatorName = "Gilberto",
                OpeningAmount = 67.17,
                ClosingAmount = 105,
                OpenedAt = new DateTime(2026, 12, 20, 9, 2, 0),
                ClosedAt = new DateTime(2026, 12, 20, 19, 47, 24)
            });
            _rows.Add(new Row
            {
                CashRegisterId = 2389,
                RegisterNumber = 2389,
                OperatorId = 12,
                OperatorName = "Aline",
                OpeningAmount = 533.12,
                ClosingAmount = -527.61,
                OpenedAt = new DateTime(2026, 12, 20, 10, 51, 55),
                ClosedAt = new DateTime(2026, 12, 20, 19, 33, 32)
            });
            _rows.Add(new Row
            {
                CashRegisterId = 2386,
                RegisterNumber = 2386,
                OperatorId = 11,
                OperatorName = "Gilberto",
                OpeningAmount = 78.08,
                ClosingAmount = 0,
                OpenedAt = new DateTime(2026, 12, 21, 9, 13, 11),
                ClosedAt = new DateTime(2026, 12, 21, 19, 14, 57)
            });
            _rows.Add(new Row
            {
                CashRegisterId = 2384,
                RegisterNumber = 2384,
                OperatorId = 11,
                OperatorName = "Gilberto",
                OpeningAmount = 67.39,
                ClosingAmount = -78.08,
                OpenedAt = new DateTime(2026, 12, 22, 9, 1, 23),
                ClosedAt = new DateTime(2026, 12, 22, 19, 9, 11)
            });
            _rows.Add(new Row
            {
                CashRegisterId = 2399,
                CompanyId = 2,
                RegisterNumber = 2399,
                OperatorId = 11,
                OperatorName = "Gilberto",
                OpeningAmount = 10,
                ClosingAmount = 99,
                OpenedAt = new DateTime(2026, 12, 20, 9, 0, 0),
                ClosedAt = new DateTime(2026, 12, 20, 19, 0, 0)
            });
        }
    }

    public Task<CashDifferenceResult> GetAsync(
        long companyId,
        CashDifferenceQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var exclusiveEnd = query.DateTo.AddDays(1);
            var filtered = _rows
                .Where(row => row.CompanyId == companyId)
                .Where(row => row.ClosingAmount != 0)
                .Where(row => row.ClosedAt >= query.DateFrom && row.ClosedAt < exclusiveEnd)
                .Where(row => query.EmployeeId is null || row.OperatorId == query.EmployeeId)
                .OrderByDescending(row => row.ClosedAt)
                .ThenByDescending(row => row.CashRegisterId)
                .ToArray();

            var summary = new CashDifferenceSummary(
                filtered.LongLength,
                filtered.LongCount(row => row.ClosingAmount > 0),
                filtered.LongCount(row => row.ClosingAmount < 0),
                Math.Round(filtered.Where(row => row.ClosingAmount > 0).Sum(row => row.ClosingAmount), 2),
                Math.Round(filtered.Where(row => row.ClosingAmount < 0).Sum(row => -row.ClosingAmount), 2));

            var items = filtered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(row =>
                {
                    var type = CashDifferenceRules.DifferenceType(row.ClosingAmount);
                    return new CashDifferenceItem(
                        row.CashRegisterId.ToString(CultureInfo.InvariantCulture),
                        row.RegisterNumber,
                        row.OperatorId.ToString(CultureInfo.InvariantCulture),
                        row.OperatorName,
                        row.OpeningAmount,
                        row.ClosingAmount,
                        CashDifferenceRules.SignedDifference(row.ClosingAmount),
                        type,
                        CashDifferenceRules.TypeLabel(type),
                        row.OpenedAt,
                        row.ClosedAt);
                })
                .ToArray();

            return Task.FromResult(new CashDifferenceResult(
                DateOnly.FromDateTime(query.DateFrom),
                DateOnly.FromDateTime(query.DateTo),
                "Empresa Teste",
                summary,
                items,
                query.Page,
                query.PageSize,
                summary.RegisterCount));
        }
    }

    public Task<CashDifferenceLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(new CashDifferenceLookups(
        [
            new CashDifferenceEmployeeOption("12", "Aline"),
            new CashDifferenceEmployeeOption("11", "Gilberto")
        ]));
    }
}
