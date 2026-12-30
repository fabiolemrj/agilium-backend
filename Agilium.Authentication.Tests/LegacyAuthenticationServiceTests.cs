using System.Security.Cryptography;
using System.Text;
using Agilium.Shared.Authentication;

namespace Agilium.Authentication.Tests;

public sealed class LegacyAuthenticationServiceTests
{
    [Fact]
    public async Task ValidUserReturnsPasswordChangeRequiredForDefaultPassword()
    {
        var repository = new FakeRepository(
            new LegacyUser(
                10,
                "demo",
                "Demo User",
                Md5("123456"),
                true,
                2),
            authorizedForCompany: true,
            permissions: new[] { "TAG:1001" },
            licenseStatus: new LegacyLicenseStatus(true, true, true));

        var service = new LegacyAuthenticationService(repository);
        var result = await service.LoginAsync(
            new LoginRequest("MANAGER", "demo", "123456", 1));

        Assert.True(result.RequiresPasswordChange);
        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Contains("TAG:1001", result.User!.Permissions);
    }

    [Fact]
    public async Task UppercaseStoredMd5HashIsAccepted()
    {
        var repository = new FakeRepository(
            new LegacyUser(
                10,
                "demo",
                "Demo User",
                Md5("secret").ToUpperInvariant(),
                true,
                2),
            authorizedForCompany: true,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, true, true));

        var result = await new LegacyAuthenticationService(repository).LoginAsync(
            new LoginRequest("MANAGER", "demo", "secret", 1));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task MalformedStoredPasswordHashIsRejected()
    {
        var repository = new FakeRepository(
            new LegacyUser(10, "demo", "Demo User", "not-a-md5-hash", true, 2),
            authorizedForCompany: true,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, true, true));

        var result = await new LegacyAuthenticationService(repository).LoginAsync(
            new LoginRequest("MANAGER", "demo", "secret", 1));

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_CREDENTIALS", result.ErrorCode);
    }

    [Fact]
    public async Task ActiveUserWithWrongPasswordIsRejected()
    {
        var repository = new FakeRepository(
            new LegacyUser(
                10,
                "demo",
                "Demo User",
                Md5("other"),
                true,
                2),
            authorizedForCompany: true,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, true, true));

        var service = new LegacyAuthenticationService(repository);
        var result = await service.LoginAsync(
            new LoginRequest("PDV", "demo", "wrong", 1));

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_CREDENTIALS", result.ErrorCode);
    }

    [Fact]
    public async Task InactiveUserIsRejected()
    {
        var repository = new FakeRepository(
            new LegacyUser(
                10,
                "demo",
                "Demo User",
                Md5("secret"),
                false,
                2),
            authorizedForCompany: true,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, true, true));

        var service = new LegacyAuthenticationService(repository);
        var result = await service.LoginAsync(
            new LoginRequest("MANAGER", "demo", "secret", 1));

        Assert.False(result.Succeeded);
        Assert.Equal("USER_INACTIVE", result.ErrorCode);
    }

    [Fact]
    public async Task UnauthorizedCompanyIsRejectedBeforePermissions()
    {
        var repository = new FakeRepository(
            new LegacyUser(
                10,
                "demo",
                "Demo User",
                Md5("secret"),
                true,
                2),
            authorizedForCompany: false,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, true, true));

        var service = new LegacyAuthenticationService(repository);
        var result = await service.LoginAsync(
            new LoginRequest("MANAGER", "demo", "secret", 1));

        Assert.False(result.Succeeded);
        Assert.Equal("USER_NOT_AUTHORIZED_FOR_COMPANY", result.ErrorCode);
    }

    [Fact]
    public async Task LicenseValidationPendingDoesNotReturnSuccess()
    {
        var repository = new FakeRepository(
            new LegacyUser(
                10,
                "demo",
                "Demo User",
                Md5("secret"),
                true,
                2),
            authorizedForCompany: true,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, false, false));

        var service = new LegacyAuthenticationService(repository);
        var result = await service.LoginAsync(
            new LoginRequest("PDV", "demo", "secret", 1));

        Assert.False(result.Succeeded);
        Assert.Equal("LICENSE_VALIDATION_PENDING", result.ErrorCode);
    }

    [Fact]
    public async Task CompanyOptionsAreReturnedFromRepository()
    {
        var expected = new[]
        {
            new CompanyOption("42", "Example company")
        };
        var repository = new FakeRepository(
            new LegacyUser(10, "demo", "Demo User", Md5("secret"), true, 2),
            authorizedForCompany: true,
            permissions: Array.Empty<string>(),
            licenseStatus: new LegacyLicenseStatus(true, true, true),
            companies: expected);

        var result = await new LegacyAuthenticationService(repository).GetCompaniesAsync();

        Assert.True(result.Succeeded);
        Assert.Null(result.ErrorCode);
        Assert.Equal(expected, result.Companies);
    }

    private static string Md5(string value)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private sealed class FakeRepository : ILegacyAuthenticationRepository
    {
        private readonly LegacyUser? _user;
        private readonly bool _authorizedForCompany;
        private readonly IReadOnlyCollection<string> _permissions;
        private readonly LegacyLicenseStatus _licenseStatus;
        private readonly IReadOnlyCollection<CompanyOption> _companies;

        public FakeRepository(
            LegacyUser? user,
            bool authorizedForCompany,
            IReadOnlyCollection<string> permissions,
            LegacyLicenseStatus licenseStatus,
            IReadOnlyCollection<CompanyOption>? companies = null)
        {
            _user = user;
            _authorizedForCompany = authorizedForCompany;
            _permissions = permissions;
            _licenseStatus = licenseStatus;
            _companies = companies ?? Array.Empty<CompanyOption>();
        }

        public Task<IReadOnlyCollection<CompanyOption>> GetCompaniesAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_companies);
        }

        public Task<LegacyUser?> GetUserAsync(
            string userName,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_user);
        }

        public Task<bool> IsUserAuthorizedForCompanyAsync(
            long userId,
            long companyId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_authorizedForCompany);
        }

        public Task<IReadOnlyCollection<string>> GetPermissionsAsync(
            int profileId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_permissions);
        }

        public Task<LegacyLicenseStatus> GetLicenseStatusAsync(
            long companyId,
            string application,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_licenseStatus);
        }
    }
}
