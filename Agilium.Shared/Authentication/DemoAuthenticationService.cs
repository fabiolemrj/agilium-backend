namespace Agilium.Shared.Authentication;

public sealed class DemoAuthenticationService : IAuthenticationService
{
    public Task<CompanyListResult> GetCompaniesAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyCollection<CompanyOption> companies =
            new[] { new CompanyOption("1", "Demo company") };
        return Task.FromResult(new CompanyListResult(true, companies, null));
    }

    public Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.UserName))
        {
            return Task.FromResult(new LoginResult(
                false,
                null,
                null,
                "USERNAME_REQUIRED"));
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return Task.FromResult(new LoginResult(
                false,
                null,
                null,
                "PASSWORD_REQUIRED"));
        }

        var companyId = request.CompanyId ?? 1;
        var application = string.IsNullOrWhiteSpace(request.Application)
            ? "UNKNOWN"
            : request.Application;

        var user = new AuthenticatedUser(
            Id: -1,
            UserName: request.UserName,
            DisplayName: request.UserName,
            CompanyId: companyId,
            Roles: new[] { "Demo" },
            Permissions: new[] { "DEMO_ACCESS" });

        return Task.FromResult(new LoginResult(
            true,
            user,
            $"demo-{application.ToUpperInvariant()}-{companyId}",
            null));
    }
}
