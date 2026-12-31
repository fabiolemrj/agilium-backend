using Agilium.Manager.Application.About;

namespace Agilium.Authentication.Tests;

internal sealed class TestAboutRepository : IAboutRepository
{
    public long? LastCompanyId { get; private set; }

    public bool LicenseRegistered { get; set; } = true;

    public int RegisteredPdvCount { get; set; } = 5;

    public string? CompanyName { get; set; } = "EMPRESA TESTE";

    public void Reset()
    {
        LastCompanyId = null;
        LicenseRegistered = true;
        RegisteredPdvCount = 5;
        CompanyName = "EMPRESA TESTE";
    }

    public Task<AboutRepositoryData> GetAsync(long companyId, CancellationToken cancellationToken)
    {
        LastCompanyId = companyId;
        return Task.FromResult(new AboutRepositoryData(
            LicenseRegistered,
            RegisteredPdvCount,
            CompanyName));
    }
}
