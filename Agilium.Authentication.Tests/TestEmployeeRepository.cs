using System.Globalization;
using Agilium.Manager.Application.Employees;

namespace Agilium.Authentication.Tests;

internal sealed class TestEmployeeRepository : IEmployeeRepository
{
    private sealed class EmployeeRow
    {
        public long Id { get; set; }

        public long CompanyId { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Status { get; set; }

        public int Shift { get; set; } = 1;

        public int NightShift { get; set; }

        public int Role { get; set; } = 1;

        public string? Cpf { get; set; }

        public string? Rg { get; set; }

        public DateOnly? HiredAt { get; set; }

        public DateOnly? DismissedAt { get; set; }

        public string? RfidCode { get; set; }

        public long? UserId { get; set; }

        public long? AddressId { get; set; }
    }

    private sealed class UserRow
    {
        public long Id { get; set; }

        public string UserName { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string ProfileName { get; set; } = string.Empty;
    }

    private readonly List<EmployeeRow> _rows = [];
    private readonly List<UserRow> _users = [];
    private readonly Dictionary<long, EmployeeAddress> _addresses = [];
    private readonly Lock _gate = new();
    private long _nextId = 6300;

    public Dictionary<long, long> CashierCounts { get; } = [];

    public TestEmployeeRepository()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            _users.Clear();
            _addresses.Clear();
            CashierCounts.Clear();
            _nextId = 6300;

            _users.Add(new UserRow { Id = 901, UserName = "ana", Name = "Ana Paula", ProfileName = "Operador" });
            _users.Add(new UserRow { Id = 903, UserName = "carla", Name = "Carla", ProfileName = "Gerente" });
            _users.Add(new UserRow { Id = 904, UserName = "diego", Name = "Diego", ProfileName = "Operador" });

            _rows.Add(new EmployeeRow
            {
                Id = 6201, CompanyId = 1, Code = "000001", Name = "Ana", Status = 1, Shift = 1,
                NightShift = 0, Role = 1, Cpf = "12345678901", Rg = "RG1",
                HiredAt = new DateOnly(2024, 1, 10), UserId = 901, AddressId = 701
            });
            _rows.Add(new EmployeeRow
            {
                Id = 6202, CompanyId = 1, Code = "000002", Name = "Bruno", Status = 0, Shift = 2,
                NightShift = 1, Role = 2, DismissedAt = new DateOnly(2024, 5, 1), RfidCode = "RFID-2"
            });
            _rows.Add(new EmployeeRow
            {
                Id = 6203, CompanyId = 2, Code = "010001", Name = "Outra Empresa", Status = 1,
                UserId = 904
            });

            _addresses[701] = new EmployeeAddress(
                701.ToString(CultureInfo.InvariantCulture),
                "Rua A",
                "10",
                null,
                "Centro",
                "01001000",
                "São Paulo",
                "SP",
                "Brasil",
                null,
                null);

            CashierCounts[6201] = 5;
        }
    }

    public bool HasAddress(long addressId)
    {
        lock (_gate)
        {
            return _addresses.ContainsKey(addressId);
        }
    }

    public Task<EmployeePage> GetPageAsync(
        long companyId,
        EmployeeQuery query,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var rows = _rows.Where(row => row.CompanyId == companyId).Select(ToListItem);
            if (query.Status is not null)
            {
                rows = rows.Where(item => item.Status == query.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                rows = rows.Where(item =>
                    item.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || item.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (item.Document?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (item.RfidCode?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var ordered = rows.OrderBy(item => item.Code, StringComparer.Ordinal).ToList();
            var items = ordered
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToArray();
            return Task.FromResult(new EmployeePage(items, query.Page, query.PageSize, ordered.Count));
        }
    }

    public Task<EmployeeDetail?> GetByIdAsync(
        long companyId,
        long employeeId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == employeeId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult<EmployeeDetail?>(null);
            }

            var user = row.UserId is null
                ? null
                : _users.FirstOrDefault(item => item.Id == row.UserId.Value);
            var address = row.AddressId is null ? null : _addresses.GetValueOrDefault(row.AddressId.Value);
            return Task.FromResult<EmployeeDetail?>(
                new EmployeeDetail(
                    Number(row.Id),
                    row.Code,
                    row.Name,
                    row.Status,
                    row.Shift,
                    row.NightShift,
                    row.Role,
                    row.Cpf,
                    row.Rg,
                    row.HiredAt,
                    row.DismissedAt,
                    row.RfidCode,
                    row.UserId is null ? null : Number(row.UserId.Value),
                    user?.UserName,
                    user?.ProfileName,
                    address));
        }
    }

    public Task<EmployeeLookups> GetLookupsAsync(
        long companyId,
        long? employeeId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var users = _users
                .Where(user => !_rows.Any(row =>
                    row.CompanyId == companyId
                    && row.UserId == user.Id
                    && row.Id != (employeeId ?? 0)))
                .OrderBy(user => user.UserName, StringComparer.Ordinal)
                .Select(user => new EmployeeUserReference(Number(user.Id), user.UserName, user.Name))
                .ToArray();
            return Task.FromResult(new EmployeeLookups(users));
        }
    }

    public Task<EmployeeWriteResult> CreateAsync(
        long companyId,
        EmployeeWriteInput input,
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
                    return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.CodeInUse));
                }

                code = input.Code;
            }

            if (input.UserId is long userId)
            {
                var outcome = ValidateUser(companyId, userId, 0);
                if (outcome is not null)
                {
                    return Task.FromResult(new EmployeeWriteResult(outcome.Value));
                }
            }

            var row = new EmployeeRow
            {
                Id = _nextId++,
                CompanyId = companyId,
                Code = code,
                Name = input.Name,
                Status = input.Status,
                Shift = input.Shift,
                NightShift = input.NightShift,
                Role = input.Role,
                Cpf = input.Cpf,
                Rg = input.Rg,
                HiredAt = input.HiredAt,
                DismissedAt = input.DismissedAt,
                RfidCode = input.RfidCode,
                UserId = input.UserId,
                AddressId = SaveAddress(null, input.Address)
            };
            _rows.Add(row);
            return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.Success, Number(row.Id)));
        }
    }

    public Task<EmployeeWriteResult> UpdateAsync(
        long companyId,
        long employeeId,
        EmployeeWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == employeeId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.NotFound));
            }

            if (input.Code is not null)
            {
                if (CodeInUse(companyId, input.Code, employeeId))
                {
                    return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.CodeInUse));
                }

                row.Code = input.Code;
            }

            if (input.UserId is long userId)
            {
                var outcome = ValidateUser(companyId, userId, employeeId);
                if (outcome is not null)
                {
                    return Task.FromResult(new EmployeeWriteResult(outcome.Value));
                }
            }

            row.Name = input.Name;
            row.Status = input.Status;
            row.Shift = input.Shift;
            row.NightShift = input.NightShift;
            row.Role = input.Role;
            row.Cpf = input.Cpf;
            row.Rg = input.Rg;
            row.HiredAt = input.HiredAt;
            row.DismissedAt = input.DismissedAt;
            row.RfidCode = input.RfidCode;
            row.UserId = input.UserId;
            if (input.Address is not null)
            {
                row.AddressId = SaveAddress(row.AddressId, input.Address);
            }

            return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.Success, Number(row.Id)));
        }
    }

    public Task<EmployeeWriteResult> DeleteAsync(
        long companyId,
        long employeeId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.Id == employeeId && item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.NotFound));
            }

            if (CashierCounts.TryGetValue(employeeId, out var count) && count > 0)
            {
                return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.InUse));
            }

            _rows.Remove(row);
            if (row.AddressId is long addressId
                && !_rows.Any(item => item.AddressId == addressId))
            {
                _addresses.Remove(addressId);
            }

            return Task.FromResult(new EmployeeWriteResult(EmployeeOutcome.Success));
        }
    }

    private EmployeeOutcome? ValidateUser(long companyId, long userId, long excludeId)
    {
        if (_users.All(user => user.Id != userId))
        {
            return EmployeeOutcome.InvalidUser;
        }

        return _rows.Any(row =>
            row.CompanyId == companyId && row.UserId == userId && row.Id != excludeId)
            ? EmployeeOutcome.UserInUse
            : null;
    }

    private long? SaveAddress(long? existingAddressId, EmployeeAddressInput? input)
    {
        if (input is null)
        {
            return existingAddressId;
        }

        var addressId = existingAddressId ?? _nextId++;
        _addresses[addressId] = new EmployeeAddress(
            Number(addressId),
            input.Street,
            input.Number,
            input.Complement,
            input.District,
            input.ZipCode,
            input.City,
            input.State,
            input.Country,
            input.Ibge,
            input.Reference);
        return addressId;
    }

    private EmployeeListItem ToListItem(EmployeeRow row)
    {
        var user = row.UserId is null
            ? null
            : _users.FirstOrDefault(item => item.Id == row.UserId.Value);
        return new EmployeeListItem(
            Number(row.Id),
            row.Code,
            row.Name,
            row.Status,
            row.Shift,
            row.Cpf,
            row.RfidCode,
            user?.UserName,
            user?.ProfileName,
            row.CompanyId == 1 ? "Empresa Teste" : "Outra Empresa");
    }

    private bool CodeInUse(long companyId, string code, long excludeId) =>
        _rows.Any(row => row.CompanyId == companyId && row.Code == code && row.Id != excludeId);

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
