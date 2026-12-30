using System.Globalization;
using Agilium.Manager.Application.Reports;

namespace Agilium.Authentication.Tests;

internal sealed class TestStockPositionRepository : IStockPositionRepository
{
    private sealed record Row(
        long StockId,
        long ProductId,
        string Code,
        string Name,
        string GroupName,
        long GroupId,
        double Quantity,
        double Cost,
        double Minimum);

    private sealed record Stock(long StockId, long CompanyId, string Description, int Type);

    private readonly List<Stock> _stocks = [];
    private readonly List<Row> _rows = [];
    private readonly Lock _gate = new();

    public TestStockPositionRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _stocks.Clear();
            _rows.Clear();
            _stocks.Add(new Stock(301, 1, "Principal", 2));
            _stocks.Add(new Stock(302, 1, "Depósito", 1));
            _stocks.Add(new Stock(303, 2, "Outra Empresa", 2));
            _rows.Add(new Row(301, 401, "000001", "Café Torrado", "Alimentos", 11, 5, 10, 2));
            _rows.Add(new Row(301, 402, "000002", "Açúcar", "Alimentos", 11, 1.5, 4.2, 5));
            _rows.Add(new Row(301, 403, "000003", "Detergente", "Limpeza", 12, 0, 0, 0));
            _rows.Add(new Row(302, 402, "000002", "Açúcar", "Alimentos", 11, 8, 4.2, 5));
            _rows.Add(new Row(303, 401, "000001", "Café Torrado", "Alimentos", 11, 7, 10, 2));
        }
    }

    public Task<StockPositionResult?> GetAsync(
        long companyId,
        StockPositionQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var stock = _stocks.FirstOrDefault(item =>
                item.StockId == query.StockId && item.CompanyId == companyId);
            if (stock is null)
            {
                return Task.FromResult<StockPositionResult?>(null);
            }

            var filtered = _rows
                .Where(row => row.StockId == query.StockId)
                .Where(row => query.GroupId is null || row.GroupId == query.GroupId)
                .Where(row => !query.OnlyBelowMinimum || row.Quantity < row.Minimum)
                .OrderBy(row => row.Name, StringComparer.Ordinal)
                .ThenBy(row => row.ProductId)
                .ToArray();

            var summary = new StockPositionSummary(
                filtered.LongLength,
                Math.Round(filtered.Sum(row => row.Quantity), 3),
                Math.Round(filtered.Sum(row => row.Quantity * row.Cost), 2));

            var items = filtered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(row => new StockPositionItem(
                    row.ProductId.ToString(CultureInfo.InvariantCulture),
                    row.Code,
                    row.Name,
                    row.GroupName,
                    row.Quantity,
                    row.Cost,
                    Math.Round(row.Quantity * row.Cost, 2),
                    row.Minimum,
                    row.Quantity < row.Minimum,
                    StockPositionRules.Situation(row.Quantity, row.Minimum)))
                .ToArray();

            return Task.FromResult<StockPositionResult?>(new StockPositionResult(
                stock.StockId.ToString(CultureInfo.InvariantCulture),
                stock.Description,
                stock.Type,
                "Empresa Teste",
                summary,
                items,
                query.Page,
                query.PageSize,
                summary.ProductCount));
        }
    }

    public Task<StockPositionLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var stocks = _stocks
                .Where(stock => stock.CompanyId == companyId)
                .OrderBy(stock => stock.Description, StringComparer.Ordinal)
                .Select(stock => new StockPositionStockOption(
                    stock.StockId.ToString(CultureInfo.InvariantCulture),
                    stock.Description,
                    stock.Type))
                .ToArray();
            var groups = _rows
                .Select(row => (Id: row.GroupId, Name: row.GroupName))
                .Distinct()
                .OrderBy(group => group.Name, StringComparer.Ordinal)
                .Select(group => new StockPositionGroupOption(
                    group.Id.ToString(CultureInfo.InvariantCulture),
                    group.Name))
                .ToArray();
            return Task.FromResult(new StockPositionLookups(stocks, groups));
        }
    }
}
