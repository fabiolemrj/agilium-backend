using System.Globalization;
using Agilium.Manager.Application.Currencies;

namespace Agilium.Authentication.Tests;

internal sealed class TestCurrencyRepository : ICurrencyRepository
{
    private sealed class CurrencyRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }

        public int DocumentType { get; set; } = 1;

        public int Type { get; set; } = 1;

        public double? Rate { get; set; }

        public int ChangeStatus { get; set; } = 1;

        public string? ShortcutKey { get; set; }

        public string ButtonColor { get; set; } = "#f0f0f0";

        public string FontColor { get; set; } = "#000000";
    }

    private readonly List<CurrencyRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 5100;

    public Dictionary<long, long> CashierCounts { get; } = [];

    public TestCurrencyRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            CashierCounts.Clear();
            _nextId = 5100;

            _rows.Add(new CurrencyRow
            {
                Id = 5001, CompanyId = 1, Code = "000001", Name = "DINHEIRO", Status = 1,
                DocumentType = 1, Type = 1, Rate = null, ChangeStatus = 1, ShortcutKey = "F3",
                ButtonColor = "#008000", FontColor = "#ffffff"
            });
            _rows.Add(new CurrencyRow
            {
                Id = 5002, CompanyId = 1, Code = "000002", Name = "DEBITO", Status = 0,
                DocumentType = 1, Type = 4, Rate = 2.5, ChangeStatus = 0, ShortcutKey = "F4",
                ButtonColor = "#000080", FontColor = "#ffffff"
            });
            _rows.Add(new CurrencyRow
            {
                Id = 5003, CompanyId = 1, Code = "000003", Name = "PIX", Status = 1,
                DocumentType = 1, Type = 4, Rate = null, ChangeStatus = 0, ShortcutKey = null,
                ButtonColor = "#ffff00", FontColor = "#ff0000"
            });
            _rows.Add(new CurrencyRow
            {
                Id = 5004, CompanyId = 2, Code = "010001", Name = "OUTRA EMPRESA", Status = 1
            });

            CashierCounts[5001] = 3;
        }
    }

    public Task<CurrencyPage> GetPageAsync(
        long companyId,
        CurrencyQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _rows.Where(row => row.CompanyId == companyId).Select(ToItem);
            if (query.Status is not null)
            {
                rows = rows.Where(item => item.Status == query.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(item =>
                    item.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || item.Code.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = rows.OrderBy(item => item.Name, StringComparer.Ordinal).ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult(new CurrencyPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<CurrencyItem?> GetByIdAsync(
        long companyId,
        long currencyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == currencyId && item.CompanyId == companyId);
            return Task.FromResult(row is null ? null : ToItem(row));
        }
    }

    public Task<CurrencyWriteResult> CreateAsync(
        long companyId,
        CurrencyWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            string code;
            if (input.Code is null)
            {
                code = NextCode(companyId);
            }
            else
            {
                if (CodeInUse(companyId, input.Code, 0))
                {
                    return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.CodeInUse));
                }

                code = input.Code;
            }

            if (input.ShortcutKey is not null)
            {
                var owner = ShortcutOwner(companyId, input.ShortcutKey, 0);
                if (owner is not null)
                {
                    return Task.FromResult(
                        new CurrencyWriteResult(CurrencyOutcome.ShortcutInUse, ConflictName: owner));
                }
            }

            var row = new CurrencyRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = code,
                Name = input.Name,
                Status = input.Status,
                DocumentType = input.DocumentType,
                Type = input.Type,
                Rate = input.Rate,
                ChangeStatus = input.ChangeStatus,
                ShortcutKey = input.ShortcutKey,
                ButtonColor = input.ButtonColor,
                FontColor = input.FontColor
            };
            _rows.Add(row);
            return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.Success, Number(row.Id)));
        }
    }

    public Task<CurrencyWriteResult> UpdateAsync(
        long companyId,
        long currencyId,
        CurrencyWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == currencyId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.NotFound));
            }

            if (input.Code is not null)
            {
                if (CodeInUse(companyId, input.Code, currencyId))
                {
                    return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.CodeInUse));
                }

                row.Code = input.Code;
            }

            if (input.ShortcutKey is not null)
            {
                var owner = ShortcutOwner(companyId, input.ShortcutKey, currencyId);
                if (owner is not null)
                {
                    return Task.FromResult(
                        new CurrencyWriteResult(CurrencyOutcome.ShortcutInUse, ConflictName: owner));
                }
            }

            row.Name = input.Name;
            row.Status = input.Status;
            row.DocumentType = input.DocumentType;
            row.Type = input.Type;
            row.Rate = input.Rate;
            row.ChangeStatus = input.ChangeStatus;
            row.ShortcutKey = input.ShortcutKey;
            row.ButtonColor = input.ButtonColor;
            row.FontColor = input.FontColor;
            return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.Success, Number(row.Id)));
        }
    }

    public Task<CurrencyWriteResult> DeleteAsync(
        long companyId,
        long currencyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == currencyId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.NotFound));
            }

            if (CashierCounts.TryGetValue(currencyId, out var count) && count > 0)
            {
                return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new CurrencyWriteResult(CurrencyOutcome.Success));
        }
    }

    private CurrencyItem ToItem(CurrencyRow row) =>
        new(
            Number(row.Id),
            row.Code,
            row.Name,
            row.Status,
            row.DocumentType,
            row.Type,
            row.Rate,
            row.ChangeStatus,
            row.ShortcutKey,
            row.ButtonColor,
            row.FontColor);

    private bool CodeInUse(long companyId, string code, long excludeId) =>
        _rows.Any(row => row.CompanyId == companyId && row.Code == code && row.Id != excludeId);

    private string? ShortcutOwner(long companyId, string shortcut, long excludeId) =>
        _rows.FirstOrDefault(row =>
            row.CompanyId == companyId && row.ShortcutKey == shortcut && row.Id != excludeId)?.Name;

    private string NextCode(long companyId)
    {
        var current = _rows.Where(row => row.CompanyId == companyId)
            .Select(row => long.TryParse(row.Code, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0)
            .DefaultIfEmpty(0)
            .Max();
        return (current + 1).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
