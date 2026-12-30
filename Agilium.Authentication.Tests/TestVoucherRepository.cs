using System.Globalization;
using Agilium.Manager.Application.Vouchers;

namespace Agilium.Authentication.Tests;

internal sealed class TestVoucherRepository : IVoucherRepository
{
    private sealed class VoucherRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; } = 1;

        public string Code { get; set; } = string.Empty;

        public DateTime? OccurredAt { get; set; }

        public long? ClientId { get; set; }

        public int Type { get; set; }

        public double Value { get; set; }

        public int Status { get; set; }

        public string? Barcode { get; set; }
    }

    private static readonly (long Id, string Code, string Name, string? Document)[] Clients =
    [
        (11, "C0001", "Maria Aparecida", "11122233344"),
        (12, "C0002", "João da Silva", null),
        (13, "C0003", "Ana Paula", null)
    ];

    private readonly List<VoucherRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 605;
    private int _nextBarcode = 1;

    public List<long> UnlinkedReturnVouchers { get; } = [];

    public TestVoucherRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            UnlinkedReturnVouchers.Clear();
            _nextId = 605;
            _nextBarcode = 1;
            _rows.Add(new VoucherRow
            {
                Id = 601,
                Code = "000001",
                OccurredAt = new DateTime(2026, 12, 20, 10, 30, 0),
                ClientId = 11,
                Type = VoucherType.Promotional,
                Value = 10,
                Status = VoucherStatus.Active,
                Barcode = "2612270001"
            });
            _rows.Add(new VoucherRow
            {
                Id = 602,
                Code = "000002",
                OccurredAt = new DateTime(2026, 12, 21, 14, 0, 0),
                ClientId = 12,
                Type = VoucherType.Exchange,
                Value = 21.5,
                Status = VoucherStatus.Active,
                Barcode = "2612270002"
            });
            _rows.Add(new VoucherRow
            {
                Id = 603,
                Code = "000003",
                OccurredAt = new DateTime(2026, 12, 22, 9, 0, 0),
                ClientId = null,
                Type = VoucherType.Promotional,
                Value = 5,
                Status = VoucherStatus.Used,
                Barcode = "2612270003"
            });
            _rows.Add(new VoucherRow
            {
                Id = 604,
                Code = "000004",
                OccurredAt = new DateTime(2026, 12, 23, 16, 0, 0),
                ClientId = 12,
                Type = VoucherType.Gift,
                Value = 0,
                Status = VoucherStatus.Cancelled,
                Barcode = "2612270004"
            });
        }
    }

    public Task<VoucherPage> GetPageAsync(
        long companyId,
        VoucherQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<VoucherRow> filtered = _rows.Where(row => row.CompanyId == companyId);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row =>
                    row.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || (row.Barcode?.Contains(
                        query.Search,
                        StringComparison.OrdinalIgnoreCase) ?? false)
                    || (ClientName(row.ClientId)?.Contains(
                        query.Search,
                        StringComparison.OrdinalIgnoreCase) ?? false));
            }

            if (query.Status is int status)
            {
                filtered = filtered.Where(row => row.Status == status);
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
                new VoucherPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<VoucherDetail?> GetByIdAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == voucherId && item.CompanyId == companyId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<VoucherClientOption[]> SearchClientsAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        var options = Clients
            .Where(client => string.IsNullOrWhiteSpace(search)
                || client.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || client.Code.Contains(search, StringComparison.OrdinalIgnoreCase))
            .Select(client => new VoucherClientOption(
                client.Id.ToString(CultureInfo.InvariantCulture),
                client.Name))
            .ToArray();
        return Task.FromResult(options);
    }

    public Task<VoucherCoupon?> GetCouponAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == voucherId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult<VoucherCoupon?>(null);
            }

            var client = Clients.FirstOrDefault(item => item.Id == row.ClientId);
            return Task.FromResult<VoucherCoupon?>(new VoucherCoupon(
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code,
                row.Type,
                row.Status,
                row.Value,
                row.Barcode,
                row.OccurredAt,
                row.ClientId is null ? null : client.Name,
                row.ClientId is null ? null : client.Document,
                "Empresa Teste",
                "12345678000199"));
        }
    }

    public Task<VoucherWriteResult> CreateAsync(
        long companyId,
        VoucherWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (input.ClientId is long clientId && !ClientExists(clientId))
            {
                return Task.FromResult(new VoucherWriteResult(VoucherWriteOutcome.ClientNotFound));
            }

            string code;
            if (input.Code is null)
            {
                var next = _rows
                    .Where(row => row.CompanyId == companyId)
                    .Select(row => int.Parse(row.Code, CultureInfo.InvariantCulture))
                    .DefaultIfEmpty(0)
                    .Max() + 1;
                code = VoucherRules.FormatCode(next);
            }
            else
            {
                if (CodeInUse(companyId, input.Code, 0))
                {
                    return Task.FromResult(
                        new VoucherWriteResult(VoucherWriteOutcome.CodeInUse));
                }

                code = input.Code;
            }

            var row = new VoucherRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = code,
                OccurredAt = DateTime.Now,
                ClientId = input.ClientId,
                Type = input.Type ?? VoucherRules.DefaultType,
                Value = input.Value,
                Status = VoucherStatus.Active,
                Barcode = $"261230{_nextBarcode++:D4}"
            };
            _rows.Add(row);
            return Task.FromResult(new VoucherWriteResult(
                VoucherWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code,
                row.Barcode));
        }
    }

    public Task<VoucherWriteResult> UpdateAsync(
        long companyId,
        long voucherId,
        VoucherWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == voucherId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new VoucherWriteResult(VoucherWriteOutcome.NotFound));
            }

            if (row.Status != VoucherStatus.Active)
            {
                return Task.FromResult(new VoucherWriteResult(VoucherWriteOutcome.NotActive));
            }

            if (row.Type == VoucherType.Exchange)
            {
                return Task.FromResult(
                    new VoucherWriteResult(VoucherWriteOutcome.ExchangeVoucher));
            }

            if (input.Type is int requestedType && requestedType != row.Type)
            {
                return Task.FromResult(
                    new VoucherWriteResult(VoucherWriteOutcome.TypeNotEditable));
            }

            if (input.ClientId is long clientId && !ClientExists(clientId))
            {
                return Task.FromResult(new VoucherWriteResult(VoucherWriteOutcome.ClientNotFound));
            }

            var code = input.Code ?? row.Code;
            if (!string.Equals(code, row.Code, StringComparison.Ordinal)
                && CodeInUse(companyId, code, voucherId))
            {
                return Task.FromResult(new VoucherWriteResult(VoucherWriteOutcome.CodeInUse));
            }

            row.ClientId = input.ClientId;
            row.Code = code;
            row.Value = input.Value;
            return Task.FromResult(new VoucherWriteResult(
                VoucherWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code,
                row.Barcode));
        }
    }

    public Task<VoucherWriteResult> CancelAsync(
        long companyId,
        long voucherId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == voucherId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new VoucherWriteResult(VoucherWriteOutcome.NotFound));
            }

            if (row.Status == VoucherStatus.Used)
            {
                return Task.FromResult(new VoucherWriteResult(
                    VoucherWriteOutcome.AlreadyUsed,
                    null,
                    row.Code));
            }

            row.Status = VoucherStatus.Cancelled;
            if (row.Type == VoucherType.Exchange)
            {
                UnlinkedReturnVouchers.Add(row.Id);
            }

            return Task.FromResult(new VoucherWriteResult(
                VoucherWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                row.Code,
                row.Barcode));
        }
    }

    private static bool ClientExists(long clientId) => Clients.Any(client => client.Id == clientId);

    private bool CodeInUse(long companyId, string code, long ignoreVoucherId) =>
        _rows.Any(row =>
            row.CompanyId == companyId
            && row.Id != ignoreVoucherId
            && string.Equals(row.Code, code, StringComparison.Ordinal));

    private static string? ClientName(long? clientId)
    {
        if (clientId is null)
        {
            return null;
        }

        return Clients.FirstOrDefault(client => client.Id == clientId).Name;
    }

    private static VoucherListItem ToListItem(VoucherRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.OccurredAt,
            row.ClientId?.ToString(CultureInfo.InvariantCulture),
            ClientName(row.ClientId),
            row.Type,
            row.Value,
            row.Status,
            row.Barcode);

    private static VoucherDetail ToDetail(VoucherRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.OccurredAt,
            row.ClientId?.ToString(CultureInfo.InvariantCulture),
            ClientName(row.ClientId),
            row.Type,
            row.Value,
            row.Status,
            row.Barcode);
}
