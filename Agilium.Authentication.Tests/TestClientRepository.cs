using System.Globalization;
using Agilium.Manager.Application.Clients;

namespace Agilium.Authentication.Tests;

internal sealed class TestClientRepository : IClientRepository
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

    private sealed class ClientRow
    {
        public long Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Type { get; set; } = "F";

        public int Status { get; set; }

        public int PublicEmail { get; set; }

        public int PublicSms { get; set; }

        public DateTime? CreatedAt { get; set; }

        public string? Cpf { get; set; }

        public string? Rg { get; set; }

        public DateOnly? BirthDate { get; set; }

        public string? CorporateName { get; set; }

        public string? Cnpj { get; set; }

        public string? StateRegistration { get; set; }

        public long? AddressId { get; set; }

        public long? BillingAddressId { get; set; }

        public long? InvoiceAddressId { get; set; }

        public long? DeliveryAddressId { get; set; }

        public List<ContactRow> Contacts { get; } = [];
    }

    private readonly List<ClientRow> _rows = [];
    private readonly Dictionary<long, AddressRow> _addresses = [];
    private readonly Lock _gate = new();
    private long _nextClientId = 301;
    private long _nextAddressId = 9001;
    private long _nextContactId = 8001;

    public long? InUseClientId { get; set; }

    public long? LastSavedAddressId { get; private set; }

    public TestClientRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _addresses.Clear();
            InUseClientId = null;
            LastSavedAddressId = null;
            _nextClientId = 301;
            _nextAddressId = 9001;
            _nextContactId = 8001;

            _addresses[7001] = new AddressRow
            {
                Id = 7001,
                Street = "Rua A",
                Number = "100",
                District = "Centro",
                ZipCode = "30100000",
                City = "Belo Horizonte",
                State = "MG",
                Country = "Brasil",
                Ibge = 3106200
            };
            _addresses[7002] = new AddressRow
            {
                Id = 7002,
                Street = "Av B",
                Number = "200",
                City = "Sao Paulo",
                State = "SP"
            };

            var alpha = new ClientRow
            {
                Id = 101,
                Code = "000001",
                Name = "Alpha Cliente",
                Type = "F",
                Status = 1,
                PublicEmail = 0,
                PublicSms = 0,
                CreatedAt = new DateTime(2026, 1, 10, 8, 30, 0, DateTimeKind.Unspecified),
                Cpf = "12345678901",
                Rg = "MG123",
                BirthDate = new DateOnly(1990, 5, 10),
                AddressId = 7001,
                BillingAddressId = 7002
            };
            alpha.Contacts.Add(new ContactRow
            {
                Id = 8001,
                Type = 6,
                Description1 = "alpha@example.com"
            });
            alpha.Contacts.Add(new ContactRow
            {
                Id = 8002,
                Type = 9,
                Description1 = "31999990000"
            });
            _rows.Add(alpha);

            _rows.Add(new ClientRow
            {
                Id = 102,
                Code = "000002",
                Name = "Beta Comercio",
                Type = "J",
                Status = 0,
                PublicEmail = 1,
                PublicSms = 1,
                CreatedAt = new DateTime(2026, 1, 11, 9, 0, 0, DateTimeKind.Unspecified),
                CorporateName = "Beta LTDA",
                Cnpj = "12345678000199",
                StateRegistration = "IS123",
                AddressId = 7002
            });

            _rows.Add(new ClientRow
            {
                Id = 103,
                Code = "000003",
                Name = "Gama Cliente",
                Type = "F",
                Status = 1,
                CreatedAt = new DateTime(2026, 1, 12, 10, 0, 0, DateTimeKind.Unspecified)
            });
        }
    }

    public Task<ClientPage> GetPageAsync(ClientQuery query, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            IEnumerable<ClientRow> filtered = _rows;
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
                .OrderBy(row => row.Name, StringComparer.Ordinal)
                .ThenBy(row => row.Id)
                .ToArray();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .Select(ToListItem)
                .ToArray();
            return Task.FromResult(new ClientPage(items, query.Page, query.PageSize, ordered.LongLength));
        }
    }

    public Task<ClientDetail?> GetByIdAsync(long clientId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == clientId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<ClientWriteResult> CreateAsync(
        ClientWriteInput input,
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
            var row = new ClientRow
            {
                Id = _nextClientId++,
                Code = nextCode.ToString("D6", CultureInfo.InvariantCulture),
                CreatedAt = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Unspecified)
            };
            Apply(row, input, 1, 0, 0);
            row.AddressId = SaveAddress(null, input.Address);
            row.BillingAddressId = SaveAddress(null, input.BillingAddress);
            row.InvoiceAddressId = SaveAddress(null, input.InvoiceAddress);
            row.DeliveryAddressId = SaveAddress(null, input.DeliveryAddress);
            if (input.Contacts is not null)
            {
                AddContacts(row, input.Contacts);
            }

            _rows.Add(row);
            return Task.FromResult(new ClientWriteResult(
                ClientWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ClientWriteResult> UpdateAsync(
        long clientId,
        ClientWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == clientId);
            if (row is null)
            {
                return Task.FromResult(new ClientWriteResult(ClientWriteOutcome.NotFound, null));
            }

            Apply(row, input, row.Status, row.PublicEmail, row.PublicSms);
            row.AddressId = SaveAddress(row.AddressId, input.Address);
            row.BillingAddressId = SaveAddress(row.BillingAddressId, input.BillingAddress);
            row.InvoiceAddressId = SaveAddress(row.InvoiceAddressId, input.InvoiceAddress);
            row.DeliveryAddressId = SaveAddress(row.DeliveryAddressId, input.DeliveryAddress);
            if (input.Contacts is not null)
            {
                row.Contacts.Clear();
                AddContacts(row, input.Contacts);
            }

            return Task.FromResult(new ClientWriteResult(
                ClientWriteOutcome.Success,
                row.Id.ToString(CultureInfo.InvariantCulture)));
        }
    }

    public Task<ClientWriteResult> DeleteAsync(long clientId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == clientId);
            if (row is null)
            {
                return Task.FromResult(new ClientWriteResult(ClientWriteOutcome.NotFound, null));
            }

            if (InUseClientId == clientId)
            {
                return Task.FromResult(new ClientWriteResult(ClientWriteOutcome.InUse, null));
            }

            _rows.Remove(row);
            return Task.FromResult(new ClientWriteResult(
                ClientWriteOutcome.Success,
                clientId.ToString(CultureInfo.InvariantCulture)));
        }
    }

    private bool Matches(ClientRow row, string search)
    {
        if (row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || row.Code.Contains(search, StringComparison.OrdinalIgnoreCase))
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

    private long? SaveAddress(long? existingId, ClientAddressInput? input)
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
        LastSavedAddressId = id;
        return id;
    }

    private void AddContacts(ClientRow row, ClientContactInput[] contacts)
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

    private static void Apply(
        ClientRow row,
        ClientWriteInput input,
        int status,
        int publicEmail,
        int publicSms)
    {
        row.Name = input.Name;
        row.Type = input.Type;
        row.Status = input.Status ?? status;
        row.PublicEmail = input.PublicEmail ?? publicEmail;
        row.PublicSms = input.PublicSms ?? publicSms;
        if (input.Type == "J")
        {
            row.CorporateName = input.CorporateName;
            row.Cnpj = input.Cnpj;
            row.StateRegistration = input.StateRegistration;
            row.Cpf = null;
            row.Rg = null;
            row.BirthDate = null;
        }
        else
        {
            row.Cpf = input.Cpf;
            row.Rg = input.Rg;
            row.BirthDate = input.BirthDate;
            row.CorporateName = null;
            row.Cnpj = null;
            row.StateRegistration = null;
        }
    }

    private ClientListItem ToListItem(ClientRow row)
    {
        var address = row.AddressId is long id && _addresses.TryGetValue(id, out var found)
            ? found
            : null;
        return new ClientListItem(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Name,
            row.Type,
            row.Status,
            row.Cpf ?? row.Cnpj,
            address?.City,
            address?.State,
            row.PublicEmail,
            row.PublicSms,
            row.CreatedAt);
    }

    private ClientDetail ToDetail(ClientRow row) =>
        new(
            row.Id.ToString(CultureInfo.InvariantCulture),
            row.Code,
            row.Name,
            row.Type,
            row.Status,
            row.PublicEmail,
            row.PublicSms,
            row.CreatedAt,
            row.Cpf,
            row.Rg,
            row.BirthDate,
            row.CorporateName,
            row.Cnpj,
            row.StateRegistration,
            ToAddress(row.AddressId),
            ToAddress(row.BillingAddressId),
            ToAddress(row.InvoiceAddressId),
            ToAddress(row.DeliveryAddressId),
            row.Contacts
                .Select(contact => new ClientContact(
                    contact.Id.ToString(CultureInfo.InvariantCulture),
                    contact.Type,
                    contact.Description1,
                    contact.Description2))
                .ToArray());

    private ClientAddress? ToAddress(long? addressId)
    {
        if (addressId is not long id || !_addresses.TryGetValue(id, out var row))
        {
            return null;
        }

        return new ClientAddress(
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
