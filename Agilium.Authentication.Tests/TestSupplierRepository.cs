using System.Globalization;
using Agilium.Manager.Application.Suppliers;

namespace Agilium.Authentication.Tests;

internal sealed class TestSupplierRepository : ISupplierRepository
{
    private sealed class AddressRow
    {
        public long Id { get; set; }

        public string Street { get; set; } = string.Empty;

        public string? Number { get; set; }

        public string? Complement { get; set; }

        public string? District { get; set; }

        public string? ZipCode { get; set; }

        public string? City { get; set; }

        public string? State { get; set; }

        public string? Country { get; set; }

        public int? Ibge { get; set; }

        public string? Reference { get; set; }
    }

    private sealed class ContactRow
    {
        public long Id { get; set; }

        public int Type { get; set; }

        public string? Description1 { get; set; }

        public string? Description2 { get; set; }
    }

    private sealed class SupplierRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string CorporateName { get; set; } = string.Empty;

        public string? TradeName { get; set; }

        public string Type { get; set; } = "J";

        public string? Document { get; set; }

        public string? StateRegistration { get; set; }

        public int TaxType { get; set; }

        public int Status { get; set; }

        public long? AddressId { get; set; }

        public List<ContactRow> Contacts { get; } = [];
    }

    private readonly List<SupplierRow> _rows = [];
    private readonly Dictionary<long, AddressRow> _addresses = [];
    private readonly Lock _gate = new();
    private long _nextSupplierId = 501;
    private long _nextAddressId = 9501;
    private long _nextContactId = 8501;

    public long? InUseSupplierId { get; set; }

    public TestSupplierRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _addresses.Clear();
            InUseSupplierId = null;
            _nextSupplierId = 501;
            _nextAddressId = 9501;
            _nextContactId = 8501;

            _addresses[7501] = new AddressRow
            {
                Id = 7501,
                Street = "Rodovia A",
                Number = "10",
                District = "Distrito Industrial",
                City = "Contagem",
                State = "MG",
                Country = "Brasil"
            };
            _addresses[7502] = new AddressRow
            {
                Id = 7502,
                Street = "Rua B",
                Number = "20",
                City = "Curitiba",
                State = "PR"
            };

            var alpha = new SupplierRow
            {
                Id = 401,
                Code = "000001",
                CorporateName = "Alpha Distribuidora LTDA",
                TradeName = "Alpha Dist",
                Type = "J",
                Document = "11.222.333/0001-44",
                StateRegistration = "IS555",
                TaxType = 1,
                Status = 1,
                AddressId = 7501
            };
            alpha.Contacts.Add(new ContactRow
            {
                Id = 8501,
                Type = 2,
                Description1 = "(31) 3333-4444"
            });
            _rows.Add(alpha);

            _rows.Add(new SupplierRow
            {
                Id = 402,
                Code = "000002",
                CorporateName = "Beta Pecas",
                Type = "F",
                Document = "123.456.789-01",
                TaxType = 3,
                Status = 0,
                AddressId = 7502
            });

            _rows.Add(new SupplierRow
            {
                Id = 403,
                Code = "000003",
                CorporateName = "Gama Suprimentos",
                Type = "J",
                Document = "55.666.777/0001-88",
                TaxType = 2,
                Status = 1
            });
        }
    }

    public Task<SupplierPage> GetPageAsync(SupplierQuery query, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<SupplierRow> filtered = _rows;
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                filtered = filtered.Where(row => Matches(row, query.Search));
            }

            if (query.Status is int status)
            {
                filtered = filtered.Where(row => row.Status == status);
            }

            if (query.Type is not null)
            {
                filtered = filtered.Where(row =>
                    string.Equals(row.Type, query.Type, StringComparison.Ordinal));
            }

            var ordered = filtered
                .OrderBy(row => row.Code, StringComparer.Ordinal)
                .ThenBy(row => row.Id)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(
                new SupplierPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<SupplierDetail?> GetByIdAsync(long supplierId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == supplierId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<SupplierWriteResult> CreateAsync(
        SupplierWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var nextCode = _rows
                .Select(row => int.TryParse(
                    row.Code,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsed)
                    ? parsed
                    : 0)
                .DefaultIfEmpty(0)
                .Max() + 1;
            var row = new SupplierRow
            {
                Id = _nextSupplierId++,
                Code = nextCode.ToString("D6", CultureInfo.InvariantCulture),
                CorporateName = input.CorporateName,
                TradeName = input.TradeName,
                Type = input.Type,
                Document = input.Document,
                StateRegistration = input.StateRegistration,
                TaxType = input.TaxType ?? 1,
                Status = input.Status ?? 1,
                AddressId = SaveAddress(null, input.Address)
            };
            if (input.Contacts is not null)
            {
                AddContacts(row, input.Contacts);
            }

            _rows.Add(row);
            return Task.FromResult(new SupplierWriteResult(
                SupplierWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<SupplierWriteResult> UpdateAsync(
        long supplierId,
        SupplierWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == supplierId);
            if (row is null)
            {
                return Task.FromResult(new SupplierWriteResult(SupplierWriteOutcome.NotFound, null));
            }

            row.CorporateName = input.CorporateName;
            row.TradeName = input.TradeName;
            row.Type = input.Type;
            row.Document = input.Document;
            row.StateRegistration = input.StateRegistration;
            row.TaxType = input.TaxType ?? row.TaxType;
            row.Status = input.Status ?? row.Status;
            row.AddressId = SaveAddress(row.AddressId, input.Address);
            if (input.Contacts is not null)
            {
                row.Contacts.Clear();
                AddContacts(row, input.Contacts);
            }

            return Task.FromResult(new SupplierWriteResult(
                SupplierWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<SupplierWriteResult> DeleteAsync(
        long supplierId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == supplierId);
            if (row is null)
            {
                return Task.FromResult(new SupplierWriteResult(SupplierWriteOutcome.NotFound, null));
            }

            if (InUseSupplierId == supplierId)
            {
                return Task.FromResult(new SupplierWriteResult(SupplierWriteOutcome.InUse, null));
            }

            _rows.Remove(row);
            return Task.FromResult(new SupplierWriteResult(
                SupplierWriteOutcome.Success,
                supplierId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private bool Matches(SupplierRow row, string search)
    {
        if (row.CorporateName.Contains(search, StringComparison.OrdinalIgnoreCase)
            || row.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
            || (row.TradeName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return true;
        }

        var address = row.AddressId is long id && _addresses.TryGetValue(id, out var found)
            ? found
            : null;
        return address is not null
            && ((address.Street?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (address.District?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (address.City?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
    }

    private long? SaveAddress(long? existingId, SupplierAddressInput? input)
    {
        if (input is null)
        {
            return existingId;
        }

        var id = existingId ?? _nextAddressId++;
        var row = existingId is long existing && _addresses.TryGetValue(existing, out var found)
            ? found
            : new AddressRow { Id = id };
        row.Street = input.Street;
        row.Number = input.Number;
        row.Complement = input.Complement;
        row.District = input.District;
        row.ZipCode = input.ZipCode;
        row.City = input.City;
        row.State = input.State;
        row.Country = input.Country;
        row.Ibge = input.Ibge;
        row.Reference = input.Reference;
        _addresses[id] = row;
        return id;
    }

    private void AddContacts(SupplierRow row, SupplierContactInput[] contacts)
    {
        foreach (var contact in contacts)
        {
            row.Contacts.Add(new ContactRow
            {
                Id = _nextContactId++,
                Type = contact.Type,
                Description1 = contact.Description1,
                Description2 = contact.Description2
            });
        }
    }

    private SupplierListItem ToListItem(SupplierRow row)
    {
        var address = row.AddressId is long id && _addresses.TryGetValue(id, out var found)
            ? found
            : null;
        return new SupplierListItem(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.CorporateName,
            row.TradeName,
            row.Type,
            row.Document,
            address?.City,
            address?.State,
            row.Status,
            row.TaxType);
    }

    private SupplierDetail ToDetail(SupplierRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.CorporateName,
            row.TradeName,
            row.Type,
            row.Document,
            row.StateRegistration,
            row.TaxType,
            row.Status,
            ToAddress(row.AddressId),
            row.Contacts
                .Select(contact => new SupplierContact(
                    contact.Id.ToString(CultureInfo.InvariantCulture),
                    contact.Type,
                    contact.Description1,
                    contact.Description2))
                .ToArray());

    private SupplierAddress? ToAddress(long? addressId)
    {
        if (addressId is not long id || !_addresses.TryGetValue(id, out var row))
        {
            return null;
        }

        return new SupplierAddress(
            id.ToString(CultureInfo.InvariantCulture),
            row.Street,
            row.Number,
            row.Complement,
            row.District,
            row.ZipCode,
            row.City,
            row.State,
            row.Country,
            row.Ibge,
            row.Reference);
    }
}
