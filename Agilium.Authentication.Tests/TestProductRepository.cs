using System.Globalization;
using Agilium.Manager.Application.Products;

namespace Agilium.Authentication.Tests;

internal sealed class TestProductRepository : IProductRepository
{
    private sealed class BarcodeRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;
    }

    private sealed class PhotoRow
    {
        public long Id { get; set; }

        public string? Description { get; set; }

        public DateTime? CreatedAt { get; set; }

        public byte[] Content { get; set; } = [];
    }

    private sealed class StockMovementRow
    {
        public long Id { get; set; }

        public DateTime? MovedAt { get; set; }

        public string? UserName { get; set; }

        public int Type { get; set; }

        public string? Description { get; set; }

        public double Quantity { get; set; }

        public string? StockName { get; set; }
    }

    private sealed class PriceHistoryRow
    {
        public long Id { get; set; }

        public string? UserName { get; set; }

        public double NewPrice { get; set; }

        public double OldPrice { get; set; }

        public DateTime? ChangedAt { get; set; }
    }

    private sealed class ClientPriceRow
    {
        public long Id { get; set; }

        public long ClientId { get; set; }

        public string? ClientName { get; set; }

        public int DifferenceType { get; set; }

        public int ValueType { get; set; }

        public double Value { get; set; }

        public string? UserName { get; set; }

        public DateTime? CreatedAt { get; set; }
    }

    private sealed class ProductRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Classification { get; set; } = "1";

        public int Type { get; set; } = 2;

        public string? PurchaseUnit { get; set; }

        public string? SaleUnit { get; set; }

        public double Relation { get; set; }

        public double Price { get; set; }

        public double MinQuantity { get; set; }

        public string? Ncm { get; set; }

        public string? Cest { get; set; }

        public string? Sefaz { get; set; }

        public string? Anp { get; set; }

        public string? ServiceCode { get; set; }

        public string? Volume { get; set; }

        public int Status { get; set; }

        public int StockReturns { get; set; }

        public int Scale { get; set; }

        public long? GroupId { get; set; }

        public long? SubGroupId { get; set; }

        public long? DepartmentId { get; set; }

        public long? BrandId { get; set; }

        public double IbptFederal { get; set; }

        public double IbptState { get; set; }

        public double IbptMunicipal { get; set; }

        public double IbptImported { get; set; }

        public double LastPurchasePrice { get; set; }

        public double AverageCost { get; set; }

        public List<BarcodeRow> Barcodes { get; set; } = [];

        public List<PhotoRow> Photos { get; set; } = [];

        public List<StockMovementRow> StockMovements { get; set; } = [];

        public List<PriceHistoryRow> PriceHistoryEntries { get; set; } = [];

        public List<ClientPriceRow> ClientPrices { get; set; } = [];

        public string? IcmsCst { get; set; }

        public double IcmsRate { get; set; }

        public double IcmsReduction { get; set; }

        public double IcmsStRate { get; set; }

        public double IcmsStMva { get; set; }

        public double IcmsStReduction { get; set; }

        public string? IpiCst { get; set; }

        public double IpiRate { get; set; }

        public string? PisCst { get; set; }

        public double PisRate { get; set; }

        public string? CofinsCst { get; set; }

        public double CofinsRate { get; set; }

        public int? NuCfop { get; set; }

        public int? StorageOrigin { get; set; }
    }

    private static readonly Dictionary<long, (long CompanyId, string Name)> Groups = new()
    {
        [10] = (1, "Bebidas"),
        [11] = (2, "Outros")
    };

    private static readonly Dictionary<long, (long GroupId, string Name)> SubGroups = new()
    {
        [20] = (10, "Refrigerantes"),
        [21] = (11, "Doces")
    };

    private static readonly Dictionary<long, (long CompanyId, string Name)> Departments = new()
    {
        [30] = (1, "Mercearia"),
        [31] = (2, "Outros")
    };

    private static readonly Dictionary<long, (long CompanyId, string Name)> Brands = new()
    {
        [40] = (1, "Marca A"),
        [41] = (2, "Outra")
    };

    private static readonly (long Id, string? Name)[] ActiveClients =
    [
        (501, "Cliente A"),
        (502, "Cliente B"),
        (503, "Cliente C")
    ];

    private readonly List<ProductRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextId = 103;
    private long _nextBarcodeId = 9002;
    private long _nextPhotoId = 9101;
    private long _nextClientPriceId = 9601;

    public List<(string User, long ProductId, double NewPrice, double OldPrice)> PriceHistory { get; } = [];

    public long? InUseProductId { get; set; }

    public TestProductRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            PriceHistory.Clear();
            InUseProductId = null;
            _nextId = 103;
            _nextBarcodeId = 9002;
            _nextPhotoId = 9101;
            _nextClientPriceId = 9601;
            _rows.Add(new ProductRow
            {
                Id = 101,
                CompanyId = 1,
                Code = "000001",
                Name = "Alpha Product",
                Classification = "1",
                Type = 2,
                PurchaseUnit = "UN",
                SaleUnit = "UN",
                Price = 10.5,
                MinQuantity = 2,
                Status = 1,
                StockReturns = 1,
                Scale = 0,
                GroupId = 10,
                SubGroupId = 20,
                DepartmentId = 30,
                BrandId = 40,
                Ncm = "12345678",
                Cest = "1234567",
                IbptFederal = 5.5,
                LastPurchasePrice = 7.25,
                AverageCost = 6.75,
                Barcodes = [new BarcodeRow { Id = 9001, Code = "7891234567890" }],
                Photos =
                [
                    new PhotoRow
                    {
                        Id = 9100,
                        Description = "Frente",
                        CreatedAt = new DateTime(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc),
                        Content = [0xFF, 0xD8, 0xFF, 0xE0, 0x01]
                    }
                ],
                StockMovements =
                [
                    new StockMovementRow
                    {
                        Id = 7001,
                        MovedAt = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc),
                        UserName = "tester",
                        Type = 1,
                        Description = "Compra 000001",
                        Quantity = 10,
                        StockName = "Almoxarifado"
                    },
                    new StockMovementRow
                    {
                        Id = 7002,
                        MovedAt = new DateTime(2026, 12, 22, 15, 30, 0, DateTimeKind.Utc),
                        UserName = "tester",
                        Type = 2,
                        Description = "Venda 000010",
                        Quantity = 2.5,
                        StockName = "Almoxarifado"
                    }
                ],
                PriceHistoryEntries =
                [
                    new PriceHistoryRow
                    {
                        Id = 8000,
                        UserName = "tester",
                        NewPrice = 9.5,
                        OldPrice = 8,
                        ChangedAt = new DateTime(2026, 12, 18, 11, 0, 0, DateTimeKind.Utc)
                    },
                    new PriceHistoryRow
                    {
                        Id = 8001,
                        UserName = "tester",
                        NewPrice = 10.5,
                        OldPrice = 9.5,
                        ChangedAt = new DateTime(2026, 12, 21, 16, 45, 0, DateTimeKind.Utc)
                    }
                ],
                ClientPrices =
                [
                    new ClientPriceRow
                    {
                        Id = 9501,
                        ClientId = 502,
                        ClientName = "Cliente B",
                        DifferenceType = 1,
                        ValueType = 1,
                        Value = 10,
                        UserName = "tester",
                        CreatedAt = new DateTime(2026, 12, 22, 8, 0, 0, DateTimeKind.Utc)
                    },
                    new ClientPriceRow
                    {
                        Id = 9502,
                        ClientId = 501,
                        ClientName = "Cliente A",
                        DifferenceType = 2,
                        ValueType = 2,
                        Value = 5,
                        UserName = "tester",
                        CreatedAt = new DateTime(2026, 12, 23, 9, 30, 0, DateTimeKind.Utc)
                    }
                ],
                IcmsCst = "00",
                IcmsRate = 18,
                PisCst = "01",
                PisRate = 1.65,
                CofinsCst = "01",
                CofinsRate = 7.6,
                NuCfop = 5102,
                StorageOrigin = 0
            });
            _rows.Add(new ProductRow
            {
                Id = 102,
                CompanyId = 1,
                Code = "000002",
                Name = "Beta Product",
                Classification = "2",
                Type = 2,
                Price = 5,
                Status = 0,
                StockReturns = 0,
                Scale = 1
            });
            _rows.Add(new ProductRow
            {
                Id = 201,
                CompanyId = 2,
                Code = "000003",
                Name = "Other Company Product",
                Status = 1
            });
        }
    }

    public Task<ProductPage> GetPageAsync(
        long companyId,
        ProductQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<ProductRow> filtered = _rows.Where(row => row.CompanyId == companyId);
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row =>
                    row.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || row.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || row.Barcodes.Any(code =>
                        code.Code.Contains(query.Search, StringComparison.OrdinalIgnoreCase)));
            }

            if (query.Status is int status)
            {
                filtered = filtered.Where(row => row.Status == status);
            }

            if (query.GroupId is long groupId)
            {
                filtered = filtered.Where(row => row.GroupId == groupId);
            }

            var ordered = filtered
                .OrderByDescending(row => row.Id)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(new ProductPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<ProductDetail?> GetByIdAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == productId && item.CompanyId == companyId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<ProductLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken) =>
        Task.FromResult(new ProductLookups(
            [
                new ProductUnit("CX", "Caixa"),
                new ProductUnit("KG", "Quilograma"),
                new ProductUnit("UN", "Unidade")
            ],
            3,
            [
                new ProductTaxCode("00", "Tributada integralmente"),
                new ProductTaxCode("01", "Tributada com cobrança de ICMS por ST")
            ],
            [new ProductTaxCode("102", "Tributada sem permissão de crédito")],
            [new ProductReference("30", "Mercearia")],
            [new ProductReference("40", "Marca A")],
            [
                new ProductCfop(5102, "Venda de mercadoria"),
                new ProductCfop(5405, "Venda de mercadoria sujeita a ST")
            ],
            [new ProductReference("10", "Bebidas")],
            [new ProductSubGroupReference("20", "10", "Refrigerantes")]));

    public Task<ProductWriteResult> CreateAsync(
        long companyId,
        string userName,
        ProductWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var invalidField = ValidateReferences(companyId, input);
            if (invalidField is not null)
            {
                return Task.FromResult(
                    new ProductWriteResult(ProductWriteOutcome.InvalidReference, null, invalidField));
            }

            var nextCode = _rows
                .Select(row => int.TryParse(row.Code, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                    ? parsed
                    : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;
            var row = new ProductRow { Id = _nextId++, CompanyId = companyId };
            Apply(row, input, input.Status ?? 1, input.StockReturns ?? 1, input.Scale ?? 0);
            row.Code = nextCode.ToString("D6", CultureInfo.InvariantCulture);
            _rows.Add(row);
            return Task.FromResult(new ProductWriteResult(
                ProductWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProductWriteResult> UpdateAsync(
        long companyId,
        string userName,
        long productId,
        ProductWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == productId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new ProductWriteResult(ProductWriteOutcome.NotFound));
            }

            if (InUseProductId == productId)
            {
                return Task.FromResult(new ProductWriteResult(ProductWriteOutcome.InUse));
            }

            var invalidField = ValidateReferences(companyId, input);
            if (invalidField is not null)
            {
                return Task.FromResult(
                    new ProductWriteResult(ProductWriteOutcome.InvalidReference, null, invalidField));
            }

            var oldPrice = Round(row.Price, 3);
            var newPrice = Round(input.Price, 3);
            Apply(
                row,
                input,
                input.Status ?? row.Status,
                input.StockReturns ?? row.StockReturns,
                input.Scale ?? row.Scale);
            if (oldPrice != newPrice)
            {
                PriceHistory.Add((userName, productId, newPrice, oldPrice));
            }

            return Task.FromResult(new ProductWriteResult(
                ProductWriteOutcome.Success,
                productId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProductWriteResult> DeleteAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item =>
                item.Id == productId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new ProductWriteResult(ProductWriteOutcome.NotFound));
            }

            if (InUseProductId == productId)
            {
                return Task.FromResult(new ProductWriteResult(ProductWriteOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new ProductWriteResult(
                ProductWriteOutcome.Success,
                productId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProductBarcode[]?> GetBarcodesAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            return Task.FromResult(row is null
                ? null
                : row.Barcodes
                    .OrderBy(barcode => barcode.Code, StringComparer.Ordinal)
                    .Select(barcode => new ProductBarcode(
                        barcode.Id.ToString(CultureInfo.InvariantCulture),
                        barcode.Code))
                    .ToArray());
        }
    }

    public Task<ProductAssetResult> AddBarcodeAsync(
        long companyId,
        long productId,
        string code,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(new ProductAssetResult(ProductAssetOutcome.ProductNotFound));
            }

            var inUse = _rows.Any(item =>
                item.Status == 1 && item.Barcodes.Any(barcode => barcode.Code == code));
            if (inUse)
            {
                return Task.FromResult(new ProductAssetResult(ProductAssetOutcome.Conflict));
            }

            var created = new BarcodeRow { Id = _nextBarcodeId++, Code = code };
            row.Barcodes.Add(created);
            return Task.FromResult(new ProductAssetResult(
                ProductAssetOutcome.Success,
                created.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProductAssetOutcome> DeleteBarcodeAsync(
        long companyId,
        long productId,
        long barcodeId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(ProductAssetOutcome.ProductNotFound);
            }

            var barcode = row.Barcodes.FirstOrDefault(item => item.Id == barcodeId);
            if (barcode is null)
            {
                return Task.FromResult(ProductAssetOutcome.AssetNotFound);
            }

            row.Barcodes.Remove(barcode);
            return Task.FromResult(ProductAssetOutcome.Success);
        }
    }

    public Task<ProductPhoto[]?> GetPhotosAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            return Task.FromResult(row is null
                ? null
                : row.Photos
                    .OrderBy(photo => photo.Description ?? string.Empty, StringComparer.Ordinal)
                    .Select(photo => new ProductPhoto(
                        photo.Id.ToString(CultureInfo.InvariantCulture),
                        photo.Description,
                        photo.CreatedAt))
                    .ToArray());
        }
    }

    public Task<ProductPhotoContent> GetPhotoContentAsync(
        long companyId,
        long productId,
        long photoId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(new ProductPhotoContent(ProductAssetOutcome.ProductNotFound));
            }

            var photo = row.Photos.FirstOrDefault(item => item.Id == photoId);
            return Task.FromResult(photo is null || photo.Content.Length == 0
                ? new ProductPhotoContent(ProductAssetOutcome.AssetNotFound)
                : new ProductPhotoContent(ProductAssetOutcome.Success, photo.Content));
        }
    }

    public Task<ProductAssetResult> AddPhotoAsync(
        long companyId,
        long productId,
        string? description,
        byte[] content,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(new ProductAssetResult(ProductAssetOutcome.ProductNotFound));
            }

            var created = new PhotoRow
            {
                Id = _nextPhotoId++,
                Description = description,
                CreatedAt = DateTime.UtcNow,
                Content = content
            };
            row.Photos.Add(created);
            return Task.FromResult(new ProductAssetResult(
                ProductAssetOutcome.Success,
                created.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProductAssetOutcome> UpdatePhotoAsync(
        long companyId,
        long productId,
        long photoId,
        ProductPhotoUpdate update,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(ProductAssetOutcome.ProductNotFound);
            }

            var photo = row.Photos.FirstOrDefault(item => item.Id == photoId);
            if (photo is null)
            {
                return Task.FromResult(ProductAssetOutcome.AssetNotFound);
            }

            if (update.UpdateDescription)
            {
                photo.Description = update.Description;
            }

            if (update.Content is not null)
            {
                photo.Content = update.Content;
            }

            return Task.FromResult(ProductAssetOutcome.Success);
        }
    }

    public Task<ProductAssetOutcome> DeletePhotoAsync(
        long companyId,
        long productId,
        long photoId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(ProductAssetOutcome.ProductNotFound);
            }

            var photo = row.Photos.FirstOrDefault(item => item.Id == photoId);
            if (photo is null)
            {
                return Task.FromResult(ProductAssetOutcome.AssetNotFound);
            }

            row.Photos.Remove(photo);
            return Task.FromResult(ProductAssetOutcome.Success);
        }
    }

    public Task<ProductStockMovement[]?> GetStockMovementsAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            return Task.FromResult(row is null
                ? null
                : row.StockMovements
                    .OrderByDescending(item => item.MovedAt)
                    .Select(item => new ProductStockMovement(
                        item.Id.ToString(CultureInfo.InvariantCulture),
                        item.MovedAt,
                        item.UserName,
                        item.Type,
                        item.Description,
                        item.Quantity,
                        item.StockName))
                    .ToArray());
        }
    }

    public Task<ProductPriceHistoryEntry[]?> GetPriceHistoryAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            return Task.FromResult(row is null
                ? null
                : row.PriceHistoryEntries
                    .OrderByDescending(item => item.ChangedAt)
                    .Select(item => new ProductPriceHistoryEntry(
                        item.Id.ToString(CultureInfo.InvariantCulture),
                        item.UserName,
                        item.NewPrice,
                        item.OldPrice,
                        item.ChangedAt))
                    .ToArray());
        }
    }

    public Task<ProductClientPrice[]?> GetClientPricesAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            return Task.FromResult(row is null
                ? null
                : row.ClientPrices
                    .OrderBy(item => item.ClientName ?? string.Empty, StringComparer.Ordinal)
                    .Select(item => new ProductClientPrice(
                        item.Id.ToString(CultureInfo.InvariantCulture),
                        item.ClientId.ToString(CultureInfo.InvariantCulture),
                        item.ClientName,
                        item.DifferenceType,
                        item.ValueType,
                        item.Value,
                        item.UserName,
                        item.CreatedAt))
                    .ToArray());
        }
    }

    public Task<ProductClientPriceLookup[]?> GetClientPriceLookupsAsync(
        long companyId,
        long productId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            return Task.FromResult(row is null
                ? null
                : ActiveClients
                    .Select(client => new ProductClientPriceLookup(
                        client.Id.ToString(CultureInfo.InvariantCulture),
                        client.Name ?? string.Empty))
                    .ToArray());
        }
    }

    public Task<ProductClientPriceResult> AddClientPriceAsync(
        long companyId,
        long productId,
        string userName,
        ProductClientPriceInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(
                    new ProductClientPriceResult(ProductClientPriceOutcome.ProductNotFound));
            }

            var client = ActiveClients.FirstOrDefault(item => item.Id == input.ClientId);
            if (client.Name is null)
            {
                return Task.FromResult(
                    new ProductClientPriceResult(ProductClientPriceOutcome.InvalidClient));
            }

            if (input.DifferenceType == 1
                && ((input.ValueType == 1 && input.Value >= 100d)
                    || (input.ValueType == 2 && input.Value >= row.Price)))
            {
                return Task.FromResult(
                    new ProductClientPriceResult(ProductClientPriceOutcome.DiscountTooHigh));
            }

            var created = new ClientPriceRow
            {
                Id = _nextClientPriceId++,
                ClientId = input.ClientId,
                ClientName = client.Name,
                DifferenceType = input.DifferenceType,
                ValueType = input.ValueType,
                Value = input.Value,
                UserName = string.IsNullOrWhiteSpace(userName) ? "api" : userName,
                CreatedAt = DateTime.UtcNow
            };
            row.ClientPrices.Add(created);
            return Task.FromResult(new ProductClientPriceResult(
                ProductClientPriceOutcome.Success,
                created.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ProductClientPriceOutcome> DeleteClientPriceAsync(
        long companyId,
        long productId,
        long clientPriceId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = FindProduct(companyId, productId);
            if (row is null)
            {
                return Task.FromResult(ProductClientPriceOutcome.ProductNotFound);
            }

            var price = row.ClientPrices.FirstOrDefault(item => item.Id == clientPriceId);
            if (price is null)
            {
                return Task.FromResult(ProductClientPriceOutcome.AssetNotFound);
            }

            row.ClientPrices.Remove(price);
            return Task.FromResult(ProductClientPriceOutcome.Success);
        }
    }

    private ProductRow? FindProduct(long companyId, long productId) =>
        _rows.FirstOrDefault(item => item.Id == productId && item.CompanyId == companyId);

    private static void Apply(
        ProductRow row,
        ProductWriteInput input,
        int status,
        int stockReturns,
        int scale)
    {
        row.Name = input.Name;
        row.Classification = input.Classification;
        row.Type = input.Type;
        row.PurchaseUnit = input.PurchaseUnit;
        row.SaleUnit = input.SaleUnit;
        row.Relation = input.Relation;
        row.Price = Round(input.Price, 3);
        row.MinQuantity = input.MinQuantity;
        row.Ncm = input.Ncm;
        row.Cest = input.Cest;
        row.Sefaz = input.Sefaz;
        row.Anp = input.Anp;
        row.ServiceCode = input.ServiceCode;
        row.Volume = input.Volume;
        row.Status = status;
        row.StockReturns = stockReturns;
        row.Scale = scale;
        row.GroupId = input.GroupId;
        row.SubGroupId = input.SubGroupId;
        row.DepartmentId = input.DepartmentId;
        row.BrandId = input.BrandId;
        row.IbptFederal = Round(input.IbptFederal, 2);
        row.IbptState = Round(input.IbptState, 2);
        row.IbptMunicipal = Round(input.IbptMunicipal, 2);
        row.IbptImported = Round(input.IbptImported, 2);
        row.IcmsCst = input.IcmsCst;
        row.IcmsRate = Round(input.IcmsRate, 2);
        row.IcmsReduction = Round(input.IcmsReduction, 2);
        row.IcmsStRate = Round(input.IcmsStRate, 2);
        row.IcmsStMva = Round(input.IcmsStMva, 2);
        row.IcmsStReduction = Round(input.IcmsStReduction, 2);
        row.IpiCst = input.IpiCst;
        row.IpiRate = Round(input.IpiRate, 2);
        row.PisCst = input.PisCst;
        row.PisRate = Round(input.PisRate, 2);
        row.CofinsCst = input.CofinsCst;
        row.CofinsRate = Round(input.CofinsRate, 2);
        row.AverageCost = input.AverageCost;
        row.NuCfop = input.NuCfop;
        row.StorageOrigin = input.StorageOrigin;
    }

    private static string? ValidateReferences(long companyId, ProductWriteInput input)
    {
        if (input.GroupId is long groupId
            && (!Groups.TryGetValue(groupId, out var group) || group.CompanyId != companyId))
        {
            return "groupId";
        }

        if (input.SubGroupId is long subGroupId)
        {
            if (!SubGroups.TryGetValue(subGroupId, out var subGroup)
                || !Groups.TryGetValue(subGroup.GroupId, out var owner)
                || owner.CompanyId != companyId)
            {
                return "subGroupId";
            }
        }

        if (input.DepartmentId is long departmentId
            && (!Departments.TryGetValue(departmentId, out var department)
                || department.CompanyId != companyId))
        {
            return "departmentId";
        }

        if (input.BrandId is long brandId
            && (!Brands.TryGetValue(brandId, out var brand) || brand.CompanyId != companyId))
        {
            return "brandId";
        }

        return null;
    }

    private static ProductListItem ToListItem(ProductRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Name,
            row.Classification,
            row.Type,
            row.PurchaseUnit,
            row.SaleUnit,
            row.Price,
            row.MinQuantity,
            row.Status,
            row.Ncm,
            row.Cest,
            row.GroupId is long groupId && Groups.TryGetValue(groupId, out var group)
                ? group.Name
                : null,
            row.SubGroupId is long subGroupId && SubGroups.TryGetValue(subGroupId, out var subGroup)
                ? subGroup.Name
                : null,
            row.DepartmentId is long departmentId
                && Departments.TryGetValue(departmentId, out var department)
                ? department.Name
                : null,
            row.BrandId is long brandId && Brands.TryGetValue(brandId, out var brand)
                ? brand.Name
                : null,
            row.Volume);

    private static ProductDetail ToDetail(ProductRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Name,
            row.Classification,
            row.Type,
            row.PurchaseUnit,
            row.SaleUnit,
            row.Relation,
            row.Price,
            row.MinQuantity,
            row.Ncm,
            row.Cest,
            row.Sefaz,
            row.Anp,
            row.ServiceCode,
            row.Volume,
            row.Status,
            row.StockReturns,
            row.Scale,
            row.GroupId?.ToString(CultureInfo.InvariantCulture),
            row.SubGroupId?.ToString(CultureInfo.InvariantCulture),
            row.DepartmentId?.ToString(CultureInfo.InvariantCulture),
            row.BrandId?.ToString(CultureInfo.InvariantCulture),
            row.GroupId is long groupId && Groups.TryGetValue(groupId, out var group)
                ? group.Name
                : null,
            row.SubGroupId is long subGroupId && SubGroups.TryGetValue(subGroupId, out var subGroup)
                ? subGroup.Name
                : null,
            row.DepartmentId is long departmentId
                && Departments.TryGetValue(departmentId, out var department)
                ? department.Name
                : null,
            row.BrandId is long brandId && Brands.TryGetValue(brandId, out var brand)
                ? brand.Name
                : null,
            row.IbptFederal,
            row.IbptState,
            row.IbptMunicipal,
            row.IbptImported,
            row.LastPurchasePrice,
            row.AverageCost,
            row.Barcodes
                .OrderBy(barcode => barcode.Code, StringComparer.Ordinal)
                .Select(barcode => barcode.Code)
                .ToArray(),
            row.IcmsCst,
            row.IcmsRate,
            row.IcmsReduction,
            row.IcmsStRate,
            row.IcmsStMva,
            row.IcmsStReduction,
            row.IpiCst,
            row.IpiRate,
            row.PisCst,
            row.PisRate,
            row.CofinsCst,
            row.CofinsRate,
            row.NuCfop,
            row.StorageOrigin);

    private static double Round(double value, int digits) =>
        Math.Round(value, digits, MidpointRounding.AwayFromZero);
}
