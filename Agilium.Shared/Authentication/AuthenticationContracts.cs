namespace Agilium.Shared.Authentication;

public sealed record LoginRequest(
    string Application,
    string UserName,
    string Password,
    long? CompanyId);

public sealed record AuthenticatedUser(
    long Id,
    string UserName,
    string DisplayName,
    long CompanyId,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions);

public sealed record LoginResult(
    bool Succeeded,
    AuthenticatedUser? User,
    string? AccessToken,
    string? ErrorCode,
    bool RequiresPasswordChange = false,
    string? DiagnosticCode = null);

public sealed record CompanyListResult(
    bool Succeeded,
    IReadOnlyCollection<CompanyOption> Companies,
    string? ErrorCode);

public interface IAuthenticationService
{
    Task<CompanyListResult> GetCompaniesAsync(
        CancellationToken cancellationToken = default);

    Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);
}
