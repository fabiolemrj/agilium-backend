namespace Agilium.Manager.Application.Companies;

public sealed record CompanySummary(
    string CompanyId,
    string DisplayName,
    long AuthorizedUserCount);

public sealed record CompanyUserEntry(
    string UserId,
    string DisplayName,
    string UserName,
    bool Active);

public sealed record CompanyUsers(
    string CompanyId,
    string DisplayName,
    IReadOnlyList<CompanyUserEntry> Users);

public interface ICompanyDirectoryRepository
{
    Task<IReadOnlyList<CompanySummary>> ListAsync(
        CancellationToken cancellationToken);

    Task<CompanyUsers?> GetUsersAsync(
        long companyId,
        CancellationToken cancellationToken);
}
