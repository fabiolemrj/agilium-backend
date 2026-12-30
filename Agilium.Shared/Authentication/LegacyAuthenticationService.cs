using System.Security.Cryptography;
using System.Text;

namespace Agilium.Shared.Authentication;

public sealed class LegacyAuthenticationService : IAuthenticationService
{
    private readonly ILegacyAuthenticationRepository _repository;

    public LegacyAuthenticationService(
        ILegacyAuthenticationRepository repository)
    {
        _repository = repository;
    }

    public async Task<CompanyListResult> GetCompaniesAsync(
        CancellationToken cancellationToken = default)
    {
        var companies = await _repository.GetCompaniesAsync(cancellationToken);
        return new CompanyListResult(true, companies, null);
    }

    public async Task<LoginResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.UserName))
        {
            return Failure("USERNAME_REQUIRED");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return Failure("PASSWORD_REQUIRED");
        }

        if (!request.CompanyId.HasValue || request.CompanyId.Value <= 0)
        {
            return Failure("COMPANY_REQUIRED");
        }

        var user = await _repository.GetUserAsync(
            request.UserName.Trim(),
            cancellationToken);

        if (user is null)
        {
            return Failure("INVALID_CREDENTIALS");
        }

        if (!user.Active)
        {
            return Failure("USER_INACTIVE");
        }

        if (!PasswordMatches(request.Password, user.PasswordHash))
        {
            return Failure("INVALID_CREDENTIALS");
        }

        if (await _repository.IsUserAuthorizedForCompanyAsync(
                user.Id,
                request.CompanyId.Value,
                cancellationToken) == false)
        {
            return Failure("USER_NOT_AUTHORIZED_FOR_COMPANY");
        }

        var license = await _repository.GetLicenseStatusAsync(
            request.CompanyId.Value,
            request.Application,
            cancellationToken);

        if (!license.HasLicenseRow)
        {
            return Failure("LICENSE_NOT_FOUND");
        }

        if (!license.ValidationEnabled)
        {
            if (license.Result == LegacyLicenseResult.ManagerPeriodicValidationExpired)
            {
                return Failure("LICENSE_ONLINE_VALIDATION_REQUIRED");
            }
            if (license.Result == LegacyLicenseResult.ManagerPeriodicValidationInvalid)
            {
                return Failure("LICENSE_VALIDATION_PENDING");
            }
            return Failure("LICENSE_VALIDATION_PENDING");
        }

        if (!license.Valid)
        {
            return Failure("LICENSE_INVALID", license.Result.ToString());
        }

        var permissions = await _repository.GetPermissionsAsync(
            user.ProfileId,
            cancellationToken);

        var authenticatedUser = new AuthenticatedUser(
            user.Id,
            user.UserName,
            user.DisplayName,
            request.CompanyId.Value,
            new[] { $"PROFILE:{user.ProfileId}" },
            permissions);

        return new LoginResult(
            true,
            authenticatedUser,
            null,
            null,
            request.Password == "123456");
    }

    private static LoginResult Failure(
        string errorCode,
        string? diagnosticCode = null)
    {
        return new LoginResult(false, null, null, errorCode, false, diagnosticCode);
    }

    private static bool PasswordMatches(string password, string storedHash)
    {
        if (storedHash.Length != 32)
        {
            return false;
        }

        byte[] storedHashBytes;
        try
        {
            storedHashBytes = Convert.FromHexString(storedHash);
        }
        catch (FormatException)
        {
            return false;
        }

        var computedHashBytes = MD5.HashData(Encoding.UTF8.GetBytes(password));
        return CryptographicOperations.FixedTimeEquals(
            computedHashBytes,
            storedHashBytes);
    }
}
