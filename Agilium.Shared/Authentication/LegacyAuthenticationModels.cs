namespace Agilium.Shared.Authentication;

public sealed record LegacyUser(
    long Id,
    string UserName,
    string DisplayName,
    string PasswordHash,
    bool Active,
    int ProfileId);

public sealed record LegacyCompanyAuthorization(
    long CompanyId,
    long UserId);

public sealed record CompanyOption(
    string CompanyId,
    string DisplayName);

public sealed record LegacyLicenseData(
    long Id,
    long CompanyId,
    string CompanyTaxId,
    string K1,
    string K2,
    string K3,
    string K4,
    string K5,
    string K6,
    string K7,
    DateTime ServerDate,
    string? PeriodicValidationDate);

public enum LegacyLicenseResult
{
    Valid,
    GracePeriod,
    Missing,
    Expired,
    Inconsistent,
    MalformedLicenseData,
    MissingK1,
    MissingK2,
    MissingK3,
    MissingK4,
    MissingK5,
    MissingK6,
    MissingK7,
    InvalidSerialAuthorization,
    CompanyTaxIdMismatch,
    AuthorizedPdvMismatch,
    LicenseExpiryMismatch,
    ChecksumMismatch,
    ManagerPeriodicValidationExpired,
    ManagerPeriodicValidationInvalid
}

public sealed record LegacyLicenseStatus(
    bool HasLicenseRow,
    bool ValidationEnabled,
    bool Valid,
    LegacyLicenseResult Result)
{
    public LegacyLicenseStatus(
        bool hasLicenseRow,
        bool validationEnabled,
        bool valid)
        : this(
            hasLicenseRow,
            validationEnabled,
            valid,
            valid
                ? LegacyLicenseResult.Valid
                : hasLicenseRow
                    ? LegacyLicenseResult.Inconsistent
                    : LegacyLicenseResult.Missing)
    {
    }
}

public interface ILegacyAuthenticationRepository
{
    Task<IReadOnlyCollection<CompanyOption>> GetCompaniesAsync(
        CancellationToken cancellationToken = default);

    Task<LegacyUser?> GetUserAsync(
        string userName,
        CancellationToken cancellationToken = default);

    Task<bool> IsUserAuthorizedForCompanyAsync(
        long userId,
        long companyId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<string>> GetPermissionsAsync(
        int profileId,
        CancellationToken cancellationToken = default);

    Task<LegacyLicenseStatus> GetLicenseStatusAsync(
        long companyId,
        string application,
        CancellationToken cancellationToken = default);
}
