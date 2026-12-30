namespace Agilium.Manager.Application.Users;

public sealed record CompanyAccessEntry(
    string CompanyId,
    string DisplayName,
    bool Authorized);

public sealed record UserCompanyAccess(
    string UserId,
    string DisplayName,
    IReadOnlyList<CompanyAccessEntry> Companies);

public enum UserCompanyWriteOutcome
{
    Success,
    NotFound,
    InvalidCompanies
}

public sealed record UserCompanyWriteResult(
    UserCompanyWriteOutcome Outcome,
    string? UserId = null,
    int? AuthorizedCount = null,
    bool? AllCompaniesAuthorized = null);

public interface IUserCompanyAccessRepository
{
    Task<UserCompanyAccess?> GetAsync(
        long userId,
        CancellationToken cancellationToken);

    Task<UserCompanyWriteResult> ReplaceCompaniesAsync(
        long userId,
        IReadOnlyCollection<long> companyIds,
        CancellationToken cancellationToken);
}
