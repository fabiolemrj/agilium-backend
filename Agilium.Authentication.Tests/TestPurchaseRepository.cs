using System.Globalization;
using Agilium.Manager.Application.Purchases;

namespace Agilium.Authentication.Tests;

internal sealed class TestPurchaseRepository : IPurchaseRepository
{
    private sealed class SupplierRow
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Document { get; set; } = string.Empty;
    }

    private sealed class ShiftRow
    {
        public long Id { get; set; }

        public DateTime Date { get; set; }

        public int Number { get; set; }
    }

    private sealed class StockRow
    {
        public long Id { get; set; }

        public string Description { get; set; } = string.Empty;
    }

    private sealed class ProductRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public double Relation { get; set; }

        public double Price { get; set; }

        public int Status { get; set; }

        public string Classification { get; set; } = "1";

        public List<string> Barcodes { get; } = [];
    }

    private sealed class ItemRow
    {
        public long Id { get; set; }

        public long? ProductId { get; set; }

        public long? StockId { get; set; }

        public string Description { get; set; } = string.Empty;

        public string Unit { get; set; } = "UN";

        public double Quantity { get; set; }

        public double Relation { get; set; }

        public double UnitPrice { get; set; }

        public double Total { get; set; }

        public int Cfop { get; set; } = 1102;

        public string? Ean { get; set; }

        public string? Ncm { get; set; }

        public string? Cest { get; set; }

        public DateTime? Validity { get; set; }

        public double NewSalePrice { get; set; }

        public string? SupplierCode { get; set; }

        public string? IcmsCst { get; set; }

        public double IcmsValue { get; set; }

        public string? PisCst { get; set; }

        public string? CofinsCst { get; set; }
    }

    private sealed class PurchaseRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public int Status { get; set; }

        public DateTime? PurchasedAt { get; set; }

        public DateTime? CreatedAt { get; set; }

        public long? SupplierId { get; set; }

        public long? ShiftId { get; set; }

        public int DocumentType { get; set; }

        public DateTime? InvoiceDate { get; set; }

        public string? InvoiceNumber { get; set; }

        public string? InvoiceSerie { get; set; }

        public string? InvoiceKey { get; set; }

        public int Cfop { get; set; }

        public double IcmsWithheld { get; set; }

        public double Icms { get; set; }

        public double Ipi { get; set; }

        public double Freight { get; set; }

        public double Insurance { get; set; }

        public double Others { get; set; }

        public double Discount { get; set; }

        public double Exemption { get; set; }

        public double TotalProducts { get; set; }

        public double Total { get; set; }

        public string? Observation { get; set; }

        public bool Imported { get; set; }

        public int ManifestStatus { get; set; }

        public bool HasXml { get; set; }

        public string? Xml { get; set; }

        public List<ItemRow> Items { get; } = [];
    }

    private readonly List<SupplierRow> _suppliers = [];
    private readonly List<ShiftRow> _shifts = [];
    private readonly List<StockRow> _stocks = [];
    private readonly List<(string Sigla, string Description)> _units = [];
    private readonly List<ProductRow> _products = [];
    private readonly List<PurchaseRow> _purchases = [];
    private readonly Lock _gate = new();
    private long _nextPurchaseId = 9500;
    private long _nextItemId = 9600;
    private long _nextProductId = 8800;
    private long _nextSupplierId = 9900;
    private int _nextCode = 110;

    public const string CompanyDocument = "50488395000191";

    public long? AccountingLinkedPurchaseId { get; set; }

    public List<string> RealizeUserNames { get; } = [];

    public List<string> CreatedSuppliers { get; } = [];

    public List<string> CreatedSupplierContacts { get; } = [];

    public List<NFeXmlDocument> ImportedDocuments { get; } = [];

    public TestPurchaseRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _suppliers.Clear();
            _shifts.Clear();
            _stocks.Clear();
            _units.Clear();
            _products.Clear();
            _purchases.Clear();
            RealizeUserNames.Clear();
            CreatedSuppliers.Clear();
            CreatedSupplierContacts.Clear();
            ImportedDocuments.Clear();
            _nextPurchaseId = 9500;
            _nextItemId = 9600;
            _nextProductId = 8800;
            _nextSupplierId = 9900;
            _nextCode = 110;
            AccountingLinkedPurchaseId = null;

            _suppliers.Add(new SupplierRow
            {
                Id = 501, Name = "Distribuidora Alfa", Document = "11.222.333/0001-81"
            });
            _suppliers.Add(new SupplierRow
            {
                Id = 502, Name = "Atacado Beta", Document = "22.333.444/0001-90"
            });

            _shifts.Add(new ShiftRow { Id = 601, Date = new DateTime(2024, 4, 1), Number = 12 });
            _shifts.Add(new ShiftRow { Id = 602, Date = new DateTime(2024, 4, 2), Number = 13 });

            _stocks.Add(new StockRow { Id = 701, Description = "Principal" });

            _units.Add(("UN", "Unidade"));
            _units.Add(("CX", "Caixa"));

            var gasolina = new ProductRow
            {
                Id = 801, Code = "000001", Name = "Gasolina Comum", Relation = 1, Price = 5.5, Status = 1
            };
            gasolina.Barcodes.Add("7890000000011");
            _products.Add(gasolina);
            _products.Add(new ProductRow
            {
                Id = 802, Code = "000002", Name = "Óleo Lubrificante", Relation = 12, Price = 30, Status = 1
            });
            _products.Add(new ProductRow
            {
                Id = 803, Code = "000003", Name = "Produto Inativo", Relation = 1, Price = 9, Status = 0
            });
            _products.Add(new ProductRow
            {
                Id = 804, Code = "000004", Name = "Combo Promocional", Relation = 1, Price = 20,
                Status = 1, Classification = "3"
            });

            var realized = new PurchaseRow
            {
                Id = 9001,
                Code = "000106",
                Status = 2,
                PurchasedAt = new DateTime(2024, 3, 5),
                CreatedAt = new DateTime(2024, 3, 5, 10, 0, 0),
                SupplierId = 501,
                ShiftId = 601,
                DocumentType = 1,
                InvoiceDate = new DateTime(2024, 3, 5),
                InvoiceNumber = "13691",
                InvoiceSerie = "1",
                InvoiceKey = "35240300000000000000550010000136911234567890",
                Cfop = 1102,
                TotalProducts = 95,
                Total = 95,
                Imported = true,
                ManifestStatus = 1,
                HasXml = true
            };
            realized.Items.Add(new ItemRow
            {
                Id = 9101, ProductId = 801, StockId = 701, Description = "GASOLINA",
                Unit = "UN", Quantity = 2, Relation = 1, UnitPrice = 10, Total = 20,
                Ean = "7890000000011", Ncm = "27101259", Cest = "0600100",
                Validity = new DateTime(2024, 12, 31), NewSalePrice = 6, SupplierCode = "GAS"
            });
            realized.Items.Add(new ItemRow
            {
                Id = 9102, ProductId = 802, StockId = 701, Description = "OLEO",
                Unit = "CX", Quantity = 1, Relation = 12, UnitPrice = 60, Total = 60
            });
            realized.Items.Add(new ItemRow
            {
                Id = 9103, ProductId = null, StockId = 701, Description = "PRODUTO NOVO",
                Unit = "UN", Quantity = 3, Relation = 1, UnitPrice = 5, Total = 15
            });
            _purchases.Add(realized);

            var open = new PurchaseRow
            {
                Id = 9002,
                Code = "000107",
                Status = 1,
                PurchasedAt = new DateTime(2024, 4, 1),
                CreatedAt = new DateTime(2024, 4, 1, 9, 0, 0),
                SupplierId = 502,
                ShiftId = 602,
                DocumentType = 4,
                InvoiceDate = new DateTime(2024, 4, 1),
                InvoiceNumber = "6603888",
                InvoiceSerie = "1",
                Cfop = 1102,
                TotalProducts = 9,
                Total = 9,
                Imported = false,
                ManifestStatus = 0,
                HasXml = false
            };
            open.Items.Add(new ItemRow
            {
                Id = 9201, ProductId = 801, StockId = 701, Description = "GASOLINA",
                Unit = "UN", Quantity = 1, Relation = 1, UnitPrice = 9, Total = 9
            });
            _purchases.Add(open);

            var cancelled = new PurchaseRow
            {
                Id = 9003,
                Code = "000108",
                Status = 3,
                PurchasedAt = new DateTime(2024, 4, 2),
                CreatedAt = new DateTime(2024, 4, 2, 11, 0, 0),
                SupplierId = 501,
                ShiftId = 601,
                DocumentType = 1,
                InvoiceNumber = "75264",
                InvoiceSerie = "2",
                Cfop = 1102,
                TotalProducts = 10,
                Total = 10,
                Imported = true,
                ManifestStatus = 0,
                HasXml = false
            };
            cancelled.Items.Add(new ItemRow
            {
                Id = 9301, ProductId = 801, StockId = 701, Description = "GASOLINA",
                Unit = "UN", Quantity = 1, Relation = 1, UnitPrice = 10, Total = 10
            });
            _purchases.Add(cancelled);

            var importedOpen = new PurchaseRow
            {
                Id = 9004,
                Code = "000109",
                Status = 1,
                PurchasedAt = new DateTime(2024, 4, 3),
                CreatedAt = new DateTime(2024, 4, 3, 8, 0, 0),
                SupplierId = 502,
                ShiftId = 602,
                DocumentType = 1,
                InvoiceNumber = "15921",
                InvoiceSerie = "1",
                Cfop = 1102,
                TotalProducts = 20,
                Total = 20,
                Imported = true,
                ManifestStatus = 0,
                HasXml = true
            };
            importedOpen.Items.Add(new ItemRow
            {
                Id = 9401, ProductId = 803, StockId = 701, Description = "INATIVO",
                Unit = "UN", Quantity = 1, Relation = 1, UnitPrice = 20, Total = 20
            });
            _purchases.Add(importedOpen);
        }
    }

    public Task<PurchasePage> GetPageAsync(
        long companyId,
        PurchaseQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<PurchaseRow> rows = _purchases;
            if (query.Status is not null)
            {
                rows = rows.Where(row => row.Status == query.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(row =>
                    row.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (row.InvoiceNumber?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || SupplierName(row.SupplierId).Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (row.PurchasedAt?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                        .Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var ordered = rows.OrderByDescending(row => row.Code, StringComparer.Ordinal).ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToList();
            return Task.FromResult(new PurchasePage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<PurchaseDetail?> GetByIdAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<PurchaseItemDetail[]?> GetItemsAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            return Task.FromResult(row is null ? null : ToItemDetails(row));
        }
    }

    public Task<PurchaseFiscalInfo?> GetFiscalAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            return Task.FromResult(
                row is null
                    ? null
                    : new PurchaseFiscalInfo(
                        row.Id.ToString(CultureInfo.InvariantCulture),
                        row.ManifestStatus,
                        row.HasXml,
                        row.InvoiceKey,
                        row.InvoiceNumber,
                        row.InvoiceSerie,
                        row.InvoiceDate));
        }
    }

    public Task<PurchaseLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var lookups = new PurchaseLookups(
                [.. _suppliers
                    .OrderBy(supplier => supplier.Name, StringComparer.Ordinal)
                    .Select(supplier => new PurchaseSupplierOption(
                        supplier.Id.ToString(CultureInfo.InvariantCulture),
                        supplier.Name))],
                [.. _shifts
                    .OrderByDescending(shift => shift.Date)
                    .ThenByDescending(shift => shift.Number)
                    .Select(shift => new PurchaseShiftOption(
                        shift.Id.ToString(CultureInfo.InvariantCulture),
                        shift.Date,
                        shift.Number.ToString(CultureInfo.InvariantCulture),
                        $"{shift.Date:dd/MM/yyyy} - Nº {shift.Number}"))],
                [.. _stocks
                    .OrderBy(stock => stock.Description, StringComparer.Ordinal)
                    .Select(stock => new PurchaseStockOption(
                        stock.Id.ToString(CultureInfo.InvariantCulture),
                        stock.Description))],
                [.. _units
                    .OrderBy(unit => unit.Description, StringComparer.Ordinal)
                    .Select(unit => new PurchaseUnitOption(unit.Sigla, unit.Description))]);
            return Task.FromResult(lookups);
        }
    }

    public Task<PurchaseProductOption[]> SearchProductsAsync(
        long companyId,
        string? search,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<ProductRow> rows = _products.Where(product =>
                product.Status == 1 && product.Classification is "1" or "4");
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                rows = rows.Where(product =>
                    product.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || product.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            return Task.FromResult(
                rows.OrderBy(product => product.Name, StringComparer.OrdinalIgnoreCase)
                    .Take(50)
                    .Select(product => new PurchaseProductOption(
                        product.Id.ToString(CultureInfo.InvariantCulture),
                        product.Code,
                        product.Name,
                        product.Relation,
                        product.Price))
                    .ToArray());
        }
    }

    public Task<PurchaseWriteResult> CreateAsync(
        long companyId,
        PurchaseWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var error = Validate(input, currentPurchaseId: null);
            if (error is not null)
            {
                return Task.FromResult(error);
            }

            var row = new PurchaseRow
            {
                Id = _nextPurchaseId++,
                Code = (_nextCode++).ToString("D6", CultureInfo.InvariantCulture),
                Status = 1,
                CreatedAt = DateTime.Now,
                Imported = false
            };
            Apply(row, input);
            _purchases.Add(row);
            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<PurchaseWriteResult> UpdateAsync(
        long companyId,
        long purchaseId,
        PurchaseWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            if (row is null)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotFound));
            }

            if (row.Status != 1)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotOpen));
            }

            if (row.Imported)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.Imported));
            }

            var error = Validate(input, purchaseId);
            if (error is not null)
            {
                return Task.FromResult(error);
            }

            Apply(row, input);
            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<PurchaseWriteResult> CancelAsync(
        long companyId,
        string userName,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            if (row is null)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotFound));
            }

            if (row.Status == 3)
            {
                return Task.FromResult(
                    new PurchaseWriteResult(PurchaseWriteOutcome.NotCancellable));
            }

            if (row.Status == 2 && AccountingLinkedPurchaseId == purchaseId)
            {
                return Task.FromResult(
                    new PurchaseWriteResult(PurchaseWriteOutcome.AccountingLinked));
            }

            row.Status = 3;
            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<PurchaseWriteResult> RealizeAsync(
        long companyId,
        string userName,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            if (row is null)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotFound));
            }

            if (row.Status != 1)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotOpen));
            }

            if (row.Items.Count == 0)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.WithoutItems));
            }

            if (row.Items.Any(item => item.StockId is null || item.StockId <= 0))
            {
                return Task.FromResult(new PurchaseWriteResult(
                    PurchaseWriteOutcome.InvalidStock,
                    Field: "items"));
            }

            if (row.Items.Any(item => item.ProductId is null || item.ProductId <= 0))
            {
                return Task.FromResult(new PurchaseWriteResult(
                    PurchaseWriteOutcome.ItemWithoutProduct,
                    Field: "items"));
            }

            var products = row.Items
                .Select(item => _products.FirstOrDefault(product => product.Id == item.ProductId))
                .ToList();
            if (products.Any(product => product is null || product.Status != 1))
            {
                return Task.FromResult(new PurchaseWriteResult(
                    PurchaseWriteOutcome.ProductNotActive,
                    Field: "items"));
            }

            if (products.Any(product => product!.Classification is "2" or "3"))
            {
                return Task.FromResult(new PurchaseWriteResult(
                    PurchaseWriteOutcome.InvalidProduct,
                    Field: "items"));
            }

            row.Status = 2;
            RealizeUserNames.Add(userName);
            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<PurchaseWriteResult> RegisterPendingProductsAsync(
        long companyId,
        long purchaseId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            if (row is null)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotFound));
            }

            if (row.Status != 1)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotOpen));
            }

            var linked = 0;
            foreach (var item in row.Items.Where(item => item.ProductId is null))
            {
                var product = new ProductRow
                {
                    Id = _nextProductId++,
                    Code = _products.Count.ToString("D6", CultureInfo.InvariantCulture),
                    Name = item.Description,
                    Relation = item.Relation,
                    Price = item.NewSalePrice,
                    Status = 2
                };
                _products.Add(product);
                item.ProductId = product.Id;
                linked++;
            }

            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture),
                LinkedItems: linked));
        }
    }

    public Task<NFeImportPreview> PreviewNFeAsync(
        long companyId,
        NFeXmlDocument document,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var supplier = _suppliers.FirstOrDefault(candidate =>
                DocumentsEqual(candidate.Document, document.Supplier.Document));
            var duplicate = _purchases.FirstOrDefault(purchase =>
                purchase.Status != 3
                && string.Equals(purchase.InvoiceKey, document.AccessKey, StringComparison.Ordinal));

            var items = new List<NFeImportPreviewItem>(document.Items.Count);
            var matched = 0;
            foreach (var item in document.Items)
            {
                var match = MatchProduct(item, supplier?.Id);
                var product = match?.Product;
                if (product is not null)
                {
                    matched++;
                }

                var relation = product is not null && product.Relation > 0 ? product.Relation : 1;
                items.Add(new NFeImportPreviewItem(
                    item.Number,
                    item.SupplierCode,
                    item.Description,
                    item.Unit,
                    item.Ean,
                    item.Quantity,
                    item.UnitPrice,
                    item.Total,
                    product?.Id.ToString(CultureInfo.InvariantCulture),
                    product?.Code,
                    product?.Name,
                    match?.MatchedBy,
                    relation,
                    Math.Round(item.UnitPrice / relation, 3)));
            }

            return Task.FromResult(new NFeImportPreview(
                document.AccessKey,
                document.Number,
                document.Series,
                document.Model,
                document.IssuedAt,
                document.Supplier.Document,
                document.Supplier.Name,
                document.Supplier.TradeName,
                supplier is null
                    ? null
                    : new NFeImportPreviewSupplier(
                        supplier.Id.ToString(CultureInfo.InvariantCulture),
                        supplier.Name,
                        document.Supplier.Document),
                document.RecipientDocument,
                document.RecipientName,
                CompanyMatches(document.RecipientDocument),
                duplicate?.Id.ToString(CultureInfo.InvariantCulture),
                duplicate?.Code,
                document.Products,
                document.Total,
                items.Count,
                matched,
                items.Count - matched,
                [.. items]));
        }
    }

    public Task<PurchaseWriteResult> ImportNFeAsync(
        long companyId,
        string userName,
        NFeXmlDocument document,
        string xml,
        NFeImportOptions options,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_purchases.Any(purchase =>
                    purchase.Status != 3
                    && string.Equals(purchase.InvoiceKey, document.AccessKey, StringComparison.Ordinal)))
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.InvoiceKeyInUse));
            }

            if (!CompanyMatches(document.RecipientDocument) && !options.AcceptForeignCompany)
            {
                return Task.FromResult(
                    new PurchaseWriteResult(PurchaseWriteOutcome.ForeignCompanyNotAccepted));
            }

            if (document.Items.Any(item => item.Quantity <= 0 || item.UnitPrice <= 0 || item.Cfop <= 0))
            {
                return Task.FromResult(
                    new PurchaseWriteResult(PurchaseWriteOutcome.InvalidItem, Field: "items"));
            }

            var supplier = _suppliers.FirstOrDefault(candidate =>
                DocumentsEqual(candidate.Document, document.Supplier.Document));
            long supplierId;
            if (supplier is null)
            {
                if (!options.CreateSupplier)
                {
                    return Task.FromResult(
                        new PurchaseWriteResult(PurchaseWriteOutcome.SupplierNotFound));
                }

                supplierId = _nextSupplierId++;
                _suppliers.Add(new SupplierRow
                {
                    Id = supplierId,
                    Name = document.Supplier.Name,
                    Document = document.Supplier.Document
                });
                CreatedSuppliers.Add(document.Supplier.Name);
                if (!string.IsNullOrWhiteSpace(document.Supplier.Phone))
                {
                    CreatedSupplierContacts.Add($"2:{document.Supplier.Phone}");
                }

                if (!string.IsNullOrWhiteSpace(document.Supplier.Email))
                {
                    CreatedSupplierContacts.Add($"6:{document.Supplier.Email}");
                }
            }
            else
            {
                supplierId = supplier.Id;
            }

            var row = new PurchaseRow
            {
                Id = _nextPurchaseId++,
                Code = (_nextCode++).ToString("D6", CultureInfo.InvariantCulture),
                Status = 1,
                PurchasedAt = DateTime.Today,
                CreatedAt = DateTime.Now,
                SupplierId = supplierId,
                DocumentType = 1,
                InvoiceDate = document.IssuedAt ?? DateTime.Today,
                InvoiceNumber = document.Number,
                InvoiceSerie = document.Series,
                InvoiceKey = document.AccessKey,
                Cfop = 1102,
                IcmsWithheld = document.IcmsExemption,
                Icms = document.Icms,
                Ipi = document.Ipi,
                Freight = document.Freight,
                Insurance = document.Insurance,
                Others = document.Others,
                Discount = document.Discount,
                Exemption = 0,
                TotalProducts = document.Products,
                Total = document.Total,
                Observation = document.Observation,
                Imported = true,
                ManifestStatus = 0,
                HasXml = true,
                Xml = xml
            };

            foreach (var item in document.Items)
            {
                var product = MatchProduct(item, supplierId)?.Product;
                var relation = product is not null && product.Relation > 0 ? product.Relation : 1;
                row.Items.Add(new ItemRow
                {
                    Id = _nextItemId++,
                    ProductId = product?.Id,
                    StockId = _stocks.FirstOrDefault()?.Id,
                    Description = item.Description,
                    Unit = item.Unit,
                    Quantity = item.Quantity,
                    Relation = relation,
                    UnitPrice = item.UnitPrice,
                    Total = item.Total,
                    Cfop = item.Cfop,
                    Ean = item.Ean,
                    Ncm = item.Ncm,
                    Cest = item.Cest,
                    NewSalePrice = product is not null && product.Price > 0
                        ? Math.Round(product.Price, 3)
                        : 0,
                    SupplierCode = item.SupplierCode,
                    IcmsCst = item.IcmsCst,
                    IcmsValue = item.IcmsValue,
                    PisCst = item.PisCst,
                    CofinsCst = item.CofinsCst
                });
            }

            _purchases.Add(row);
            ImportedDocuments.Add(document);
            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<PurchaseWriteResult> ManifestAsync(
        long companyId,
        long purchaseId,
        int manifestStatus,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (manifestStatus is not (1 or 2))
            {
                return Task.FromResult(
                    new PurchaseWriteResult(PurchaseWriteOutcome.InvalidManifest, Field: "status"));
            }

            var row = _purchases.FirstOrDefault(purchase => purchase.Id == purchaseId);
            if (row is null)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.NotFound));
            }

            if (row.Status == 3)
            {
                return Task.FromResult(
                    new PurchaseWriteResult(PurchaseWriteOutcome.NotManifestable));
            }

            if (!row.HasXml)
            {
                return Task.FromResult(new PurchaseWriteResult(PurchaseWriteOutcome.WithoutFiscal));
            }

            row.ManifestStatus = manifestStatus;
            return Task.FromResult(new PurchaseWriteResult(
                PurchaseWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private (ProductRow Product, string MatchedBy)? MatchProduct(NFeXmlItem item, long? supplierId)
    {
        if (!string.IsNullOrWhiteSpace(item.Ean) && Digits(item.Ean).Length > 0)
        {
            var byBarcode = _products.FirstOrDefault(product =>
                product.Barcodes.Contains(item.Ean));
            if (byBarcode is not null)
            {
                return (byBarcode, "ean");
            }
        }

        if (supplierId is null || string.IsNullOrWhiteSpace(item.SupplierCode))
        {
            return null;
        }

        var previous = _purchases
            .Where(purchase => purchase.SupplierId == supplierId.Value)
            .SelectMany(purchase => purchase.Items)
            .FirstOrDefault(row =>
                row.ProductId is not null
                && string.Equals(row.SupplierCode, item.SupplierCode, StringComparison.Ordinal));
        var product = previous?.ProductId is null
            ? null
            : _products.FirstOrDefault(candidate => candidate.Id == previous.ProductId.Value);
        return product is null ? null : (product, "supplierCode");
    }

    private static string Digits(string? value) =>
        new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

    private static bool DocumentsEqual(string? left, string? right)
    {
        var leftDigits = Digits(left);
        return leftDigits.Length > 0
            && string.Equals(leftDigits, Digits(right), StringComparison.Ordinal);
    }

    private static bool CompanyMatches(string? recipientDocument) =>
        string.Equals(
            Digits(CompanyDocument),
            Digits(recipientDocument),
            StringComparison.Ordinal);

    private PurchaseWriteResult? Validate(PurchaseWriteInput input, long? currentPurchaseId)
    {
        if (_suppliers.All(supplier => supplier.Id != input.SupplierId))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidSupplier, Field: "supplierId");
        }

        if (input.ShiftId is not null && _shifts.All(shift => shift.Id != input.ShiftId.Value))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidShift, Field: "shiftId");
        }

        if (input.InvoiceKey is not null
            && _purchases.Any(purchase =>
                purchase.Id != currentPurchaseId
                && purchase.Status != 3
                && purchase.InvoiceKey == input.InvoiceKey))
        {
            return new PurchaseWriteResult(PurchaseWriteOutcome.DuplicateKey, Field: "invoiceKey");
        }

        foreach (var item in input.Items)
        {
            if (item.ProductId is not null
                && _products.All(product => product.Id != item.ProductId.Value))
            {
                return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidProduct, Field: "items");
            }

            if (item.StockId is not null
                && _stocks.All(stock => stock.Id != item.StockId.Value))
            {
                return new PurchaseWriteResult(PurchaseWriteOutcome.InvalidStock, Field: "items");
            }
        }

        return null;
    }

    private void Apply(PurchaseRow row, PurchaseWriteInput input)
    {
        var defaultStock = _stocks.FirstOrDefault()?.Id;
        row.PurchasedAt = input.PurchasedAt;
        row.SupplierId = input.SupplierId;
        row.ShiftId = input.ShiftId;
        row.DocumentType = input.DocumentType;
        row.InvoiceDate = input.InvoiceDate;
        row.InvoiceNumber = input.InvoiceNumber;
        row.InvoiceSerie = input.InvoiceSerie;
        row.InvoiceKey = input.InvoiceKey;
        row.Cfop = input.Cfop;
        row.IcmsWithheld = input.IcmsWithheld;
        row.Icms = input.Icms;
        row.Ipi = input.Ipi;
        row.Freight = input.Freight;
        row.Insurance = input.Insurance;
        row.Others = input.Others;
        row.Discount = input.Discount;
        row.Exemption = input.Exemption;
        row.Observation = input.Observation;
        row.Items.Clear();
        foreach (var item in input.Items)
        {
            var productRelation = item.ProductId is null
                ? 0
                : _products.First(product => product.Id == item.ProductId.Value).Relation;
            var relation = item.Relation.GetValueOrDefault();
            if (relation <= 0 && productRelation > 0)
            {
                relation = productRelation;
            }
            row.Items.Add(new ItemRow
            {
                Id = _nextItemId++,
                ProductId = item.ProductId,
                StockId = item.StockId ?? defaultStock,
                Description = item.Description,
                Unit = item.Unit.ToUpperInvariant(),
                Quantity = item.Quantity,
                Relation = relation,
                UnitPrice = item.UnitPrice,
                Total = item.Quantity * item.UnitPrice,
                Cfop = item.Cfop ?? input.Cfop,
                Ean = item.Ean,
                Ncm = item.Ncm,
                Cest = item.Cest,
                NewSalePrice = item.NewSalePrice ?? 0
            });
        }

        row.TotalProducts = row.Items.Sum(item => item.Total);
        row.Total = row.TotalProducts + input.Icms + input.Ipi + input.Freight + input.Insurance
            + input.Others - (input.Exemption + input.Discount + input.IcmsWithheld);
    }

    private string SupplierName(long? supplierId) =>
        supplierId is null
            ? string.Empty
            : _suppliers.FirstOrDefault(supplier => supplier.Id == supplierId.Value)?.Name
                ?? string.Empty;

    private string? StockName(long? stockId) =>
        stockId is null
            ? null
            : _stocks.FirstOrDefault(stock => stock.Id == stockId.Value)?.Description;

    private PurchaseListItem ToListItem(PurchaseRow row)
    {
        var shift = row.ShiftId is null
            ? null
            : _shifts.FirstOrDefault(candidate => candidate.Id == row.ShiftId.Value);
        return new PurchaseListItem(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Status,
            row.PurchasedAt,
            row.CreatedAt,
            row.SupplierId?.ToString(CultureInfo.InvariantCulture),
            row.SupplierId is null ? null : SupplierName(row.SupplierId),
            shift?.Date,
            shift?.Number.ToString(CultureInfo.InvariantCulture),
            row.InvoiceNumber,
            row.InvoiceSerie,
            row.DocumentType,
            row.TotalProducts,
            row.Total,
            row.Imported,
            row.Items.Count,
            row.Items.Count(item => item.ProductId is null));
    }

    private PurchaseDetail ToDetail(PurchaseRow row)
    {
        var shift = row.ShiftId is null
            ? null
            : _shifts.FirstOrDefault(candidate => candidate.Id == row.ShiftId.Value);
        return new PurchaseDetail(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Status,
            row.PurchasedAt,
            row.CreatedAt,
            row.SupplierId?.ToString(CultureInfo.InvariantCulture),
            row.SupplierId is null ? null : SupplierName(row.SupplierId),
            row.ShiftId?.ToString(CultureInfo.InvariantCulture),
            shift?.Date,
            shift?.Number.ToString(CultureInfo.InvariantCulture),
            row.DocumentType,
            row.InvoiceDate,
            row.InvoiceNumber,
            row.InvoiceSerie,
            row.InvoiceKey,
            row.Cfop,
            row.IcmsWithheld,
            row.Icms,
            row.Ipi,
            row.Freight,
            row.Insurance,
            row.Others,
            row.Discount,
            row.Exemption,
            row.TotalProducts,
            row.Total,
            row.Observation,
            row.Imported,
            row.ManifestStatus,
            row.HasXml,
            ToItemDetails(row));
    }

    private PurchaseItemDetail[] ToItemDetails(PurchaseRow row) =>
        [.. row.Items
            .Select(item => new
            {
                Item = item,
                Product = item.ProductId is null
                    ? null
                    : _products.FirstOrDefault(product => product.Id == item.ProductId.Value)
            })
            .OrderBy(entry => entry.Product is null ? 1 : 0)
            .ThenBy(entry => entry.Product?.Name, StringComparer.Ordinal)
            .ThenBy(entry => entry.Item.Id)
            .Select(entry =>
            {
                var relation = entry.Item.Relation > 0
                    ? entry.Item.Relation
                    : entry.Product?.Relation ?? 0;
                return new PurchaseItemDetail(
                    entry.Item.Id.ToString(CultureInfo.InvariantCulture),
                    entry.Item.ProductId?.ToString(CultureInfo.InvariantCulture),
                    entry.Product?.Code,
                    entry.Product?.Name,
                    entry.Item.Description,
                    entry.Item.Unit,
                    entry.Item.Quantity,
                    relation,
                    entry.Item.UnitPrice,
                    entry.Item.Total,
                    relation > 0 ? entry.Item.UnitPrice / relation : entry.Item.UnitPrice,
                    entry.Item.StockId?.ToString(CultureInfo.InvariantCulture),
                    StockName(entry.Item.StockId),
                    entry.Item.Cfop,
                    entry.Item.Ean,
                    entry.Item.Ncm,
                    entry.Item.Cest,
                    entry.Item.Validity,
                    entry.Item.NewSalePrice,
                    entry.Product?.Status);
            })];
}
