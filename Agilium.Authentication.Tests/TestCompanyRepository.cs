using System.Globalization;
using Agilium.Manager.Application.Companies;

namespace Agilium.Authentication.Tests;

internal sealed class TestCompanyRepository : ICompanyRepository
{
    private sealed class CompanyRow
    {
        public long CompanyId { get; set; }

        public string? Code { get; set; }

        public string CorporateName { get; set; } = string.Empty;

        public string FantasyName { get; set; } = string.Empty;

        public string Cnpj { get; set; } = string.Empty;

        public string? StateRegistration { get; set; }

        public string? StateRegistrationLinked { get; set; }

        public string? MunicipalRegistration { get; set; }

        public string? DistributorName { get; set; }

        public string? JuntaRegistration { get; set; }

        public decimal? StorageCapacity { get; set; }

        public int IsMicroCompany { get; set; }

        public int IsPresumedProfit { get; set; }

        public int CompanyType { get; set; }

        public int Crt { get; set; }

        public string? CscId { get; set; }

        public string? Csc { get; set; }

        public string? Cnae { get; set; }

        public string? CscHomologId { get; set; }

        public string? CscHomolog { get; set; }

        public string? SiteMercadoStoreId { get; set; }

        public string? SiteMercadoClientId { get; set; }

        public string? SiteMercadoClientSecret { get; set; }

        public CompanyAddress? Address { get; set; }

        public List<CompanyContact> Contacts { get; set; } = [];
    }

    private readonly List<CompanyRow> _rows = [];
    private readonly Lock _gate = new();
    private long _nextCompanyId = 900000000000000001;
    private long _nextContactId = 9000;

    public TestCompanyRepository()
    {
        Reset();
    }

    public HashSet<long> InUseCompanyIds { get; } = [];

    public void Reset()
    {
        lock (_gate)
        {
            _rows.Clear();
            InUseCompanyIds.Clear();
            _nextCompanyId = 900000000000000001;
            _nextContactId = 9000;

            _rows.Add(new CompanyRow
            {
                CompanyId = 1,
                Code = "000001",
                CorporateName = "MAIN COMPANY LTDA",
                FantasyName = "Main Company",
                Cnpj = "12.345.678/0001-90",
                StateRegistration = "123456",
                StorageCapacity = 1000.500m,
                CompanyType = 2,
                Crt = 1,
                CscId = "1",
                Csc = "segredo",
                CscHomologId = "2",
                CscHomolog = "segredo-homol",
                SiteMercadoStoreId = "LOJA1",
                SiteMercadoClientId = "client-1",
                SiteMercadoClientSecret = "segredo-site",
                Address = new CompanyAddress(
                    "7001",
                    "Rua Principal",
                    "100",
                    "Sala 1",
                    "Centro",
                    "01000000",
                    "Sao Paulo",
                    "SP",
                    "Brasil",
                    3550308,
                    "Perto da praca"),
                Contacts =
                [
                    new CompanyContact("8001", 2, "11 3000-0000", null),
                    new CompanyContact("8002", 6, "contato@main.example", null)
                ]
            });
            _rows.Add(new CompanyRow
            {
                CompanyId = 2,
                Code = "000002",
                CorporateName = "OTHER COMPANY LTDA",
                FantasyName = "Other Company",
                Cnpj = "98.765.432/0001-10",
                CompanyType = 2,
                Crt = 3,
                Address = new CompanyAddress(
                    "7002",
                    "Avenida Secundaria",
                    null,
                    null,
                    "Centro",
                    null,
                    "Campinas",
                    "SP",
                    "Brasil",
                    null,
                    null)
            });
            InUseCompanyIds.Add(1);
        }
    }

    public Task<CompanyDetail?> GetDetailAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.CompanyId == companyId);
            return Task.FromResult(row is null ? null : ToDetail(row));
        }
    }

    public Task<CompanyWriteResult> CreateAsync(
        CompanyWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var code = string.IsNullOrWhiteSpace(input.Code)
                ? NextCode()
                : input.Code;
            if (_rows.Any(item => string.Equals(item.Code, code, StringComparison.Ordinal)))
            {
                return Task.FromResult(new CompanyWriteResult(CompanyWriteOutcome.DuplicateCode));
            }

            var row = new CompanyRow
            {
                CompanyId = _nextCompanyId++,
                Code = code,
                CorporateName = input.CorporateName,
                FantasyName = input.FantasyName,
                Cnpj = input.Cnpj,
                StateRegistration = input.StateRegistration,
                StateRegistrationLinked = input.StateRegistrationLinked,
                MunicipalRegistration = input.MunicipalRegistration,
                DistributorName = input.DistributorName,
                JuntaRegistration = input.JuntaRegistration,
                StorageCapacity = input.StorageCapacity,
                IsMicroCompany = input.IsMicroCompany,
                IsPresumedProfit = input.IsPresumedProfit,
                CompanyType = input.CompanyType,
                Crt = input.Crt,
                CscId = input.CscId,
                Csc = string.IsNullOrEmpty(input.Csc) ? null : input.Csc,
                Cnae = input.Cnae,
                CscHomologId = input.CscHomologId,
                CscHomolog = string.IsNullOrEmpty(input.CscHomolog) ? null : input.CscHomolog,
                SiteMercadoStoreId = input.SiteMercadoStoreId,
                SiteMercadoClientId = input.SiteMercadoClientId,
                SiteMercadoClientSecret = string.IsNullOrEmpty(input.SiteMercadoClientSecret)
                    ? null
                    : input.SiteMercadoClientSecret,
                Address = ToAddress(input.Address),
                Contacts = ToContacts(input.Contacts)
            };
            _rows.Add(row);
            return Task.FromResult(
                new CompanyWriteResult(
                    CompanyWriteOutcome.Success,
                    Number(row.CompanyId),
                    row.Code));
        }
    }

    public Task<CompanyWriteResult> UpdateAsync(
        long companyId,
        CompanyWriteInput input,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new CompanyWriteResult(CompanyWriteOutcome.NotFound));
            }

            var code = string.IsNullOrWhiteSpace(input.Code) ? row.Code : input.Code;
            if (_rows.Any(item =>
                    item.CompanyId != companyId
                    && string.Equals(item.Code, code, StringComparison.Ordinal)))
            {
                return Task.FromResult(new CompanyWriteResult(CompanyWriteOutcome.DuplicateCode));
            }

            row.Code = code;
            row.CorporateName = input.CorporateName;
            row.FantasyName = input.FantasyName;
            row.Cnpj = input.Cnpj;
            row.StateRegistration = input.StateRegistration;
            row.StateRegistrationLinked = input.StateRegistrationLinked;
            row.MunicipalRegistration = input.MunicipalRegistration;
            row.DistributorName = input.DistributorName;
            row.JuntaRegistration = input.JuntaRegistration;
            row.StorageCapacity = input.StorageCapacity;
            row.IsMicroCompany = input.IsMicroCompany;
            row.IsPresumedProfit = input.IsPresumedProfit;
            row.CompanyType = input.CompanyType;
            row.Crt = input.Crt;
            row.CscId = input.CscId;
            if (input.Csc is not null)
            {
                row.Csc = string.IsNullOrEmpty(input.Csc) ? null : input.Csc;
            }

            row.Cnae = input.Cnae;
            row.CscHomologId = input.CscHomologId;
            if (input.CscHomolog is not null)
            {
                row.CscHomolog = string.IsNullOrEmpty(input.CscHomolog) ? null : input.CscHomolog;
            }

            row.SiteMercadoStoreId = input.SiteMercadoStoreId;
            row.SiteMercadoClientId = input.SiteMercadoClientId;
            if (input.SiteMercadoClientSecret is not null)
            {
                row.SiteMercadoClientSecret = string.IsNullOrEmpty(input.SiteMercadoClientSecret)
                    ? null
                    : input.SiteMercadoClientSecret;
            }

            if (input.Address is not null)
            {
                var address = ToAddress(input.Address)!;
                row.Address = address with
                {
                    AddressId = row.Address?.AddressId ?? "7000"
                };
            }

            if (input.Contacts is not null)
            {
                row.Contacts = ToContacts(input.Contacts);
            }

            return Task.FromResult(
                new CompanyWriteResult(
                    CompanyWriteOutcome.Success,
                    Number(row.CompanyId),
                    row.Code));
        }
    }

    public Task<CompanyWriteResult> DeleteAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.CompanyId == companyId);
            if (row is null)
            {
                return Task.FromResult(new CompanyWriteResult(CompanyWriteOutcome.NotFound));
            }

            if (InUseCompanyIds.Contains(companyId))
            {
                return Task.FromResult(new CompanyWriteResult(CompanyWriteOutcome.InUse));
            }

            _rows.Remove(row);
            return Task.FromResult(new CompanyWriteResult(CompanyWriteOutcome.Success));
        }
    }

    public string? StoredSecret(long companyId, bool homolog = false)
    {
        lock (_gate)
        {
            var row = _rows.FirstOrDefault(item => item.CompanyId == companyId);
            if (row is null)
            {
                return null;
            }

            return homolog ? row.CscHomolog : row.Csc;
        }
    }

    private string NextCode()
    {
        var max = _rows
            .Select(item => long.TryParse(item.Code, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0)
            .DefaultIfEmpty(0)
            .Max();
        return (max + 1).ToString("D6", CultureInfo.InvariantCulture);
    }

    private List<CompanyContact> ToContacts(CompanyContactInput[]? contacts)
    {
        if (contacts is null)
        {
            return [];
        }

        return contacts
            .Select(contact => new CompanyContact(
                Number(_nextContactId++),
                contact.Type,
                contact.Description1,
                contact.Description2))
            .ToList();
    }

    private static CompanyAddress? ToAddress(CompanyAddressInput? input) =>
        input is null
            ? null
            : new CompanyAddress(
                "7000",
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

    private static CompanyDetail ToDetail(CompanyRow row) =>
        new(
            Number(row.CompanyId),
            row.Code,
            row.CorporateName,
            row.FantasyName,
            row.Cnpj,
            row.StateRegistration,
            row.StateRegistrationLinked,
            row.MunicipalRegistration,
            row.DistributorName,
            row.JuntaRegistration,
            row.StorageCapacity,
            row.IsMicroCompany,
            row.IsPresumedProfit,
            row.CompanyType,
            row.Crt,
            row.CscId,
            !string.IsNullOrEmpty(row.Csc),
            row.Cnae,
            row.CscHomologId,
            !string.IsNullOrEmpty(row.CscHomolog),
            row.SiteMercadoStoreId,
            row.SiteMercadoClientId,
            !string.IsNullOrEmpty(row.SiteMercadoClientSecret),
            row.Address,
            [.. row.Contacts]);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
