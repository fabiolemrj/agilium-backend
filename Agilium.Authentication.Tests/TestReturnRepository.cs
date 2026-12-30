using System.Globalization;
using Agilium.Manager.Application.Returns;

namespace Agilium.Authentication.Tests;

internal sealed class TestReturnRepository : IReturnRepository
{
    private sealed class SaleItemRow
    {
        public long Id { get; set; }

        public int Sequence { get; set; }

        public string ProductCode { get; set; } = string.Empty;

        public string ProductName { get; set; } = string.Empty;

        public double SoldQuantity { get; set; }

        public double SoldTotal { get; set; }

        public int Status { get; set; }
    }

    private sealed class SaleRow
    {
        public long Id { get; set; }

        public string Number { get; set; } = string.Empty;

        public string CashierNumber { get; set; } = string.Empty;

        public DateTime OccurredAt { get; set; }

        public double Total { get; set; }

        public long? ClientId { get; set; }

        public string? ClientName { get; set; }

        public List<SaleItemRow> Items { get; } = [];
    }

    private sealed class ReturnRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public int Status { get; set; }

        public DateTime CreatedAt { get; set; }

        public double Total { get; set; }

        public string? Observation { get; set; }

        public long SaleId { get; set; }

        public long ReasonId { get; set; }

        public long? VoucherId { get; set; }

        public List<(long SaleItemId, double Quantity, double Value)> Items { get; } = [];
    }

    private sealed class VoucherRow
    {
        public long Id { get; set; }

        public long ReturnId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Barcode { get; set; } = string.Empty;

        public double Value { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    private readonly List<SaleRow> _sales = [];
    private readonly List<ReturnRow> _returns = [];
    private readonly List<VoucherRow> _vouchers = [];
    private readonly Dictionary<long, string> _reasons = [];
    private readonly Lock _gate = new();
    private long _nextReturnId = 705;

    public long? WithoutStockReturnId { get; set; }

    public TestReturnRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _sales.Clear();
            _returns.Clear();
            _vouchers.Clear();
            _reasons.Clear();
            _nextReturnId = 705;
            WithoutStockReturnId = null;

            _reasons[801] = "DESISTÊNCIA";
            _reasons[802] = "PRODUTO DANIFICADO";

            var sale901 = new SaleRow
            {
                Id = 901,
                Number = "12",
                CashierNumber = "1959",
                OccurredAt = new DateTime(2024, 4, 1, 14, 0, 0),
                Total = 100,
                ClientId = 501,
                ClientName = "Maria Cliente"
            };
            sale901.Items.Add(new SaleItemRow
            {
                Id = 9101,
                Sequence = 1,
                ProductCode = "000001",
                ProductName = "Gasolina Comum",
                SoldQuantity = 10,
                SoldTotal = 50,
                Status = 1
            });
            sale901.Items.Add(new SaleItemRow
            {
                Id = 9102,
                Sequence = 2,
                ProductCode = "000002",
                ProductName = "Etanol Hidratado",
                SoldQuantity = 5,
                SoldTotal = 50,
                Status = 2
            });
            _sales.Add(sale901);

            var sale902 = new SaleRow
            {
                Id = 902,
                Number = "13",
                CashierNumber = "1959",
                OccurredAt = new DateTime(2024, 4, 2, 10, 0, 0),
                Total = 30
            };
            sale902.Items.Add(new SaleItemRow
            {
                Id = 9201,
                Sequence = 1,
                ProductCode = "000003",
                ProductName = "Diesel S10",
                SoldQuantity = 3,
                SoldTotal = 30,
                Status = 1
            });
            _sales.Add(sale902);

            var realized = new ReturnRow
            {
                Id = 701,
                Code = "000072",
                Status = 2,
                CreatedAt = new DateTime(2024, 4, 1, 15, 47, 43),
                Total = 21.5,
                Observation = "Cliente desistiu",
                SaleId = 901,
                ReasonId = 801,
                VoucherId = 951
            };
            realized.Items.Add((9102, 2, 21.5));
            _returns.Add(realized);

            var open = new ReturnRow
            {
                Id = 702,
                Code = "000071",
                Status = 1,
                CreatedAt = new DateTime(2024, 4, 2, 9, 0, 0),
                Total = 30,
                SaleId = 902,
                ReasonId = 802
            };
            open.Items.Add((9201, 3, 30));
            _returns.Add(open);

            var cancelled = new ReturnRow
            {
                Id = 703,
                Code = "000070",
                Status = 0,
                CreatedAt = new DateTime(2024, 4, 3, 10, 0, 0),
                Total = 10,
                SaleId = 901,
                ReasonId = 801
            };
            cancelled.Items.Add((9101, 1, 10));
            _returns.Add(cancelled);

            _vouchers.Add(new VoucherRow
            {
                Id = 951,
                ReturnId = 701,
                Code = "000005",
                Barcode = "2404011234",
                Value = 21.5,
                CreatedAt = new DateTime(2024, 4, 1, 16, 0, 0)
            });
        }
    }

    public Task<ReturnPage> GetPageAsync(
        long companyId,
        ReturnQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<ReturnRow> filtered = _returns;
            if (query.Status is int status)
            {
                filtered = filtered.Where(row => row.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row =>
                    row.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || (SaleOf(row)?.ClientName?.Contains(
                        query.Search,
                        StringComparison.OrdinalIgnoreCase) ?? false)
                    || ReasonName(row).Contains(query.Search, StringComparison.OrdinalIgnoreCase));
            }

            var ordered = filtered.OrderByDescending(row => row.CreatedAt).ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(
                new ReturnPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<ReturnDetail?> GetByIdAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<ReturnLookups> GetLookupsAsync(
        long companyId,
        DateTime? date,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var reasons = _reasons
                .Select(pair => new ReturnReason(
                    pair.Key.ToString(CultureInfo.InvariantCulture),
                    pair.Value))
                .OrderBy(item => item.Name, StringComparer.Ordinal)
                .ToArray();
            var sales = _sales
                .Where(sale => date is null || sale.OccurredAt.Date == date.Value.Date)
                .OrderByDescending(sale => sale.CashierNumber, StringComparer.Ordinal)
                .ThenByDescending(sale => sale.Number, StringComparer.Ordinal)
                .Select(ToSaleOption)
                .ToArray();
            return Task.FromResult(new ReturnLookups(reasons, sales));
        }
    }

    public Task<ReturnSaleItems?> GetSaleItemsAsync(
        long companyId,
        long saleId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var sale = _sales.FirstOrDefault(item => item.Id == saleId);
            if (sale is null)
            {
                return Task.FromResult<ReturnSaleItems?>(null);
            }

            var items = sale.Items
                .Where(item => item.Status == 1)
                .Select(item => new ReturnSaleItem(
                    item.Id.ToString(CultureInfo.InvariantCulture),
                    item.Sequence,
                    item.ProductCode,
                    item.ProductName,
                    item.SoldQuantity,
                    item.SoldTotal,
                    item.Status,
                    0,
                    0,
                    false))
                .ToArray();
            return Task.FromResult<ReturnSaleItems?>(new ReturnSaleItems(ToSaleOption(sale), items));
        }
    }

    public Task<ReturnItem[]?> GetItemsAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            return Task.FromResult(row is null ? null : ToItems(row));
        }
    }

    public Task<ReturnSaleItem[]?> GetReturnSaleItemsAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            return Task.FromResult(row is null ? null : ToSaleItems(row));
        }
    }

    public Task<ReturnVoucherInfo?> GetVoucherAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            if (row is null)
            {
                return Task.FromResult<ReturnVoucherInfo?>(null);
            }

            var voucher = row.VoucherId is long voucherId
                ? _vouchers.FirstOrDefault(item => item.Id == voucherId)
                : null;
            return Task.FromResult<ReturnVoucherInfo?>(
                new ReturnVoucherInfo(
                    voucher is not null,
                    voucher is null
                        ? null
                        : new ReturnVoucher(
                            voucher.Id.ToString(CultureInfo.InvariantCulture),
                            voucher.Code,
                            voucher.Barcode,
                            1,
                            1,
                            voucher.Value,
                            voucher.CreatedAt)));
        }
    }

    public Task<ReturnWriteResult> CreateAsync(
        long companyId,
        ReturnWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var invalid = Validate(input);
            if (invalid is not null)
            {
                return Task.FromResult(invalid);
            }

            var row = new ReturnRow
            {
                Id = _nextReturnId++,
                Code = (_returns.Count + 70).ToString("D6", CultureInfo.InvariantCulture),
                Status = 1,
                CreatedAt = new DateTime(2024, 4, 4, 12, 0, 0),
                Total = input.Items.Sum(item => item.Value),
                Observation = input.Observation,
                SaleId = input.SaleId,
                ReasonId = input.ReasonId
            };
            row.Items.AddRange(input.Items.Select(item => (item.SaleItemId, item.Quantity, item.Value)));
            _returns.Add(row);
            return Task.FromResult(new ReturnWriteResult(
                ReturnWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ReturnWriteResult> UpdateAsync(
        long companyId,
        long returnId,
        ReturnWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            if (row is null)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotFound));
            }

            if (row.Status != 1)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotOpen));
            }

            var invalid = Validate(input);
            if (invalid is not null)
            {
                return Task.FromResult(invalid);
            }

            row.Observation = input.Observation;
            row.SaleId = input.SaleId;
            row.ReasonId = input.ReasonId;
            row.Total = input.Items.Sum(item => item.Value);
            row.Items.Clear();
            row.Items.AddRange(
                input.Items.Select(item => (item.SaleItemId, item.Quantity, item.Value)));
            return Task.FromResult(new ReturnWriteResult(
                ReturnWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ReturnWriteResult> CancelAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            if (row is null)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotFound));
            }

            if (row.Status != 1)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotOpen));
            }

            row.Status = 0;
            return Task.FromResult(new ReturnWriteResult(
                ReturnWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ReturnWriteResult> RealizeAsync(
        long companyId,
        string userName,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            if (row is null)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotFound));
            }

            if (row.Status != 1)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotOpen));
            }

            if (row.Items.Count == 0)
            {
                return Task.FromResult(new ReturnWriteResult(
                    ReturnWriteOutcome.InvalidItem,
                    Field: "items"));
            }

            if (WithoutStockReturnId == returnId)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.WithoutStock));
            }

            foreach (var item in row.Items)
            {
                var saleItem = _sales
                    .SelectMany(sale => sale.Items)
                    .FirstOrDefault(candidate => candidate.Id == item.SaleItemId);
                if (saleItem is null || saleItem.Status != 1)
                {
                    return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.ItemNotActive));
                }
            }

            foreach (var item in row.Items)
            {
                var saleItem = _sales
                    .SelectMany(sale => sale.Items)
                    .First(candidate => candidate.Id == item.SaleItemId);
                saleItem.Status = 2;
            }

            row.Status = 2;
            return Task.FromResult(new ReturnWriteResult(
                ReturnWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ReturnWriteResult> GenerateVoucherAsync(
        long companyId,
        long returnId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _returns.FirstOrDefault(item => item.Id == returnId);
            if (row is null)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotFound));
            }

            if (row.Status != 2)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.NotRealized));
            }

            if (row.VoucherId is not null)
            {
                return Task.FromResult(new ReturnWriteResult(ReturnWriteOutcome.VoucherExists));
            }

            var voucher = new VoucherRow
            {
                Id = 960 + _vouchers.Count,
                ReturnId = row.Id,
                Code = "000006",
                Barcode = "2404015678",
                Value = row.Total,
                CreatedAt = new DateTime(2024, 4, 4, 13, 0, 0)
            };
            _vouchers.Add(voucher);
            row.VoucherId = voucher.Id;
            return Task.FromResult(new ReturnWriteResult(
                ReturnWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                voucher.Code,
                voucher.Barcode,
                voucher.Value));
        }
    }

    private ReturnWriteResult? Validate(ReturnWriteInput input)
    {
        var sale = _sales.FirstOrDefault(item => item.Id == input.SaleId);
        if (sale is null)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidSale, Field: "saleId");
        }

        if (!_reasons.ContainsKey(input.ReasonId))
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidReason, Field: "reasonId");
        }

        if (input.Items.Count == 0)
        {
            return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
        }

        var seen = new HashSet<long>();
        foreach (var item in input.Items)
        {
            if (!seen.Add(item.SaleItemId) || item.Quantity <= 0 || item.Value < 0)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }

            var saleItem = sale.Items.FirstOrDefault(candidate => candidate.Id == item.SaleItemId);
            if (saleItem is null || item.Quantity > saleItem.SoldQuantity)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.InvalidItem, Field: "items");
            }

            if (saleItem.Status != 1)
            {
                return new ReturnWriteResult(ReturnWriteOutcome.ItemNotActive, Field: "items");
            }
        }

        return null;
    }

    private SaleRow? SaleOf(ReturnRow row) => _sales.FirstOrDefault(sale => sale.Id == row.SaleId);

    private string ReasonName(ReturnRow row) =>
        _reasons.TryGetValue(row.ReasonId, out var name) ? name : string.Empty;

    private ReturnListItem ToListItem(ReturnRow row)
    {
        var sale = SaleOf(row);
        var voucher = row.VoucherId is long voucherId
            ? _vouchers.FirstOrDefault(item => item.Id == voucherId)
            : null;
        return new ReturnListItem(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Status,
            row.CreatedAt,
            row.Total,
            row.Observation,
            row.SaleId.ToString(CultureInfo.InvariantCulture),
            sale?.Number,
            sale?.OccurredAt,
            sale?.CashierNumber,
            sale?.ClientName,
            ReasonName(row),
            voucher?.Id.ToString(CultureInfo.InvariantCulture),
            voucher?.Code);
    }

    private ReturnDetail ToDetail(ReturnRow row)
    {
        var sale = SaleOf(row);
        var voucher = row.VoucherId is long voucherId
            ? _vouchers.FirstOrDefault(item => item.Id == voucherId)
            : null;
        return new ReturnDetail(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Status,
            row.CreatedAt,
            row.Total,
            row.Observation,
            row.SaleId.ToString(CultureInfo.InvariantCulture),
            sale?.Number,
            sale?.OccurredAt,
            sale?.CashierNumber,
            sale?.ClientId?.ToString(CultureInfo.InvariantCulture),
            sale?.ClientName,
            row.ReasonId.ToString(CultureInfo.InvariantCulture),
            ReasonName(row),
            voucher?.Id.ToString(CultureInfo.InvariantCulture),
            voucher?.Code,
            ToItems(row),
            ToSaleItems(row));
    }

    private ReturnItem[] ToItems(ReturnRow row) =>
        row.Items
            .Select(item =>
            {
                var saleItem = _sales
                    .SelectMany(sale => sale.Items)
                    .First(candidate => candidate.Id == item.SaleItemId);
                return new ReturnItem(
                    item.SaleItemId.ToString(CultureInfo.InvariantCulture),
                    item.SaleItemId.ToString(CultureInfo.InvariantCulture),
                    saleItem.Sequence,
                    saleItem.ProductCode,
                    saleItem.ProductName,
                    item.Quantity,
                    item.Value);
            })
            .ToArray();

    private ReturnSaleItem[] ToSaleItems(ReturnRow row)
    {
        var sale = SaleOf(row);
        if (sale is null)
        {
            return [];
        }

        return sale.Items
            .Select(saleItem =>
            {
                var returned = row.Items.FirstOrDefault(item => item.SaleItemId == saleItem.Id);
                var selected = row.Items.Any(item => item.SaleItemId == saleItem.Id);
                return new ReturnSaleItem(
                    saleItem.Id.ToString(CultureInfo.InvariantCulture),
                    saleItem.Sequence,
                    saleItem.ProductCode,
                    saleItem.ProductName,
                    saleItem.SoldQuantity,
                    saleItem.SoldTotal,
                    saleItem.Status,
                    selected ? returned.Quantity : 0,
                    selected ? returned.Value : 0,
                    selected);
            })
            .ToArray();
    }

    private static ReturnSaleOption ToSaleOption(SaleRow sale) =>
        new(
            sale.Id.ToString(CultureInfo.InvariantCulture),
            sale.Number,
            sale.CashierNumber,
            sale.OccurredAt,
            sale.Total,
            sale.ClientId?.ToString(CultureInfo.InvariantCulture),
            sale.ClientName);
}
