using System.Globalization;
using Agilium.Manager.Application.Pdvs;

namespace Agilium.Authentication.Tests;

internal sealed class TestPdvRepository : IPdvRepository
{
    private sealed class PdvRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }

        public string? MachineName { get; set; }

        public long StockId { get; set; }

        public string? CertificatePath { get; set; }

        public string? CertificatePassword { get; set; }

        public string? PrinterName { get; set; }

        public string? PrinterPort { get; set; }

        public int UsesDrawer { get; set; }

        public int ScaleModel { get; set; } = -1;

        public int ScaleHandshake { get; set; } = -1;

        public int ScaleParity { get; set; } = -1;

        public int ScaleStopBits { get; set; } = -1;

        public int ScaleDataBits { get; set; }

        public int ScaleBaudRate { get; set; }

        public string? ScalePort { get; set; }
    }

    private sealed class StockRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    private readonly List<PdvRow> _rows = [];
    private readonly List<StockRow> _stocks = [];
    private readonly Lock _gate = new();
    private long _nextId = 6100;

    public Dictionary<long, long> CashierCounts { get; } = [];

    public TestPdvRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _stocks.Clear();
            CashierCounts.Clear();
            _nextId = 6100;

            _stocks.Add(new StockRow { Id = 501, CompanyId = 1, Name = "Principal" });
            _stocks.Add(new StockRow { Id = 502, CompanyId = 1, Name = "Loja 2" });
            _stocks.Add(new StockRow { Id = 503, CompanyId = 2, Name = "Outra Empresa" });

            _rows.Add(new PdvRow
            {
                Id = 6001, CompanyId = 1, Code = "000001", Name = "PDV001", Status = 1,
                MachineName = "MAQ-A", StockId = 501, CertificatePath = @"C:\cert\pdv001.pfx",
                CertificatePassword = "segredo", PrinterName = "EPSON TM-T20",
                PrinterPort = "USB001", UsesDrawer = 1
            });
            _rows.Add(new PdvRow
            {
                Id = 6002, CompanyId = 1, Code = "000002", Name = "PDV002", Status = 1,
                MachineName = null, StockId = 501
            });
            _rows.Add(new PdvRow
            {
                Id = 6003, CompanyId = 1, Code = "000003", Name = "PDV003", Status = 0,
                MachineName = "MAQ-C", StockId = 502
            });
            _rows.Add(new PdvRow
            {
                Id = 6004, CompanyId = 2, Code = "010001", Name = "Outra Empresa", Status = 1,
                MachineName = "MAQ-X", StockId = 503
            });

            CashierCounts[6001] = 2;
        }
    }

    public string? PasswordOf(long pdvId)
    {
        lock (_gate)
        {
            return _rows.FirstOrDefault(row => row.Id == pdvId)?.CertificatePassword;
        }
    }

    public Task<PdvPage> GetPageAsync(
        long companyId,
        PdvQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _rows.Where(row => row.CompanyId == companyId)
                .Select(ToListItem);
            if (query.Status is not null)
            {
                rows = rows.Where(item => item.Status == query.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(item =>
                    item.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || item.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (item.StockName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var ordered = rows.OrderBy(item => item.Name, StringComparer.Ordinal).ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult(new PdvPage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<PdvDetail?> GetByIdAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == pdvId && item.CompanyId == companyId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<PdvLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var stocks = _stocks.Where(stock => stock.CompanyId == companyId)
                .OrderBy(stock => stock.Name, StringComparer.Ordinal)
                .Select(stock => new PdvStockReference(Number(stock.Id), stock.Name))
                .ToArray();
            return Task.FromResult(new PdvLookups(stocks));
        }
    }

    public Task<PdvWriteResult> CreateAsync(
        long companyId,
        PdvWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!StockBelongsToCompany(companyId, input.StockId))
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.InvalidStock));
            }

            string code;
            if (input.Code is null)
            {
                code = NextCode(companyId);
            }
            else
            {
                if (CodeInUse(companyId, input.Code, 0))
                {
                    return Task.FromResult(new PdvWriteResult(PdvOutcome.CodeInUse));
                }

                code = input.Code;
            }

            var row = new PdvRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = code,
                Name = input.Name,
                Status = input.Status,
                MachineName = null,
                StockId = input.StockId,
                CertificatePath = input.CertificatePath,
                CertificatePassword = string.IsNullOrEmpty(input.CertificatePassword)
                    ? null
                    : input.CertificatePassword,
                PrinterName = input.PrinterName,
                PrinterPort = input.PrinterPort,
                UsesDrawer = input.UsesDrawer,
                ScaleModel = input.ScaleModel,
                ScaleHandshake = input.ScaleHandshake,
                ScaleParity = input.ScaleParity,
                ScaleStopBits = input.ScaleStopBits,
                ScaleDataBits = input.ScaleDataBits,
                ScaleBaudRate = input.ScaleBaudRate,
                ScalePort = input.ScalePort
            };
            _rows.Add(row);
            return Task.FromResult(new PdvWriteResult(PdvOutcome.Success, Number(row.Id)));
        }
    }

    public Task<PdvWriteResult> UpdateAsync(
        long companyId,
        long pdvId,
        PdvWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == pdvId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.NotFound));
            }

            if (!StockBelongsToCompany(companyId, input.StockId))
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.InvalidStock));
            }

            if (input.Code is not null)
            {
                if (CodeInUse(companyId, input.Code, pdvId))
                {
                    return Task.FromResult(new PdvWriteResult(PdvOutcome.CodeInUse));
                }

                row.Code = input.Code;
            }

            row.Name = input.Name;
            row.Status = input.Status;
            row.StockId = input.StockId;
            row.CertificatePath = input.CertificatePath;
            if (input.CertificatePassword is not null)
            {
                row.CertificatePassword = string.IsNullOrEmpty(input.CertificatePassword)
                    ? null
                    : input.CertificatePassword;
            }

            row.PrinterName = input.PrinterName;
            row.PrinterPort = input.PrinterPort;
            row.UsesDrawer = input.UsesDrawer;
            row.ScaleModel = input.ScaleModel;
            row.ScaleHandshake = input.ScaleHandshake;
            row.ScaleParity = input.ScaleParity;
            row.ScaleStopBits = input.ScaleStopBits;
            row.ScaleDataBits = input.ScaleDataBits;
            row.ScaleBaudRate = input.ScaleBaudRate;
            row.ScalePort = input.ScalePort;
            return Task.FromResult(new PdvWriteResult(PdvOutcome.Success, Number(row.Id)));
        }
    }

    public Task<PdvWriteResult> DeleteAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == pdvId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.NotFound));
            }

            if (CashierCounts.TryGetValue(pdvId, out var count) && count > 0)
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new PdvWriteResult(PdvOutcome.Success));
        }
    }

    public Task<PdvWriteResult> DetachMachineAsync(
        long companyId,
        long pdvId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == pdvId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.NotFound));
            }

            if (string.IsNullOrWhiteSpace(row.MachineName))
            {
                return Task.FromResult(new PdvWriteResult(PdvOutcome.MachineNotAssociated));
            }

            row.MachineName = null;
            return Task.FromResult(new PdvWriteResult(PdvOutcome.Success, Number(row.Id)));
        }
    }

    private PdvListItem ToListItem(PdvRow row) =>
        new(
            Number(row.Id),
            row.Code,
            row.Name,
            row.Status,
            row.MachineName,
            Number(row.StockId),
            StockName(row.StockId),
            row.CertificatePath);

    private PdvDetail ToDetail(PdvRow row) =>
        new(
            Number(row.Id),
            row.Code,
            row.Name,
            row.Status,
            Number(row.StockId),
            StockName(row.StockId),
            row.MachineName,
            row.CertificatePath,
            !string.IsNullOrEmpty(row.CertificatePassword),
            row.PrinterName,
            row.PrinterPort,
            row.UsesDrawer,
            row.ScaleModel,
            row.ScaleHandshake,
            row.ScaleParity,
            row.ScaleStopBits,
            row.ScaleDataBits,
            row.ScaleBaudRate,
            row.ScalePort);

    private string? StockName(long stockId) =>
        _stocks.FirstOrDefault(stock => stock.Id == stockId)?.Name;

    private bool StockBelongsToCompany(long companyId, long stockId) =>
        _stocks.Any(stock => stock.Id == stockId && stock.CompanyId == companyId);

    private bool CodeInUse(long companyId, string code, long excludeId) =>
        _rows.Any(row =>
            row.CompanyId == companyId && row.Code == code && row.Id != excludeId);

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
