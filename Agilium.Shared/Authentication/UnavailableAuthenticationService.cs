namespace Agilium.Shared.Authentication;

public sealed class UnavailableAuthenticationService : IAuthenticationService
{
    private readonly string _errorCode;

    public UnavailableAuthenticationService(
        string errorCode = "AUTHENTICATION_NOT_CONFIGURED")
    {
        _errorCode = errorCode;
    }

    public Task<CompanyListResult> GetCompaniesAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new CompanyListResult(
            false,
            Array.Empty<CompanyOption>(),
            _errorCode));
    }

    public Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new LoginResult(
            false,
            null,
            null,
            _errorCode));
    }
}
