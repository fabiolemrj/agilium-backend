namespace Agilium.Manager.Application.About;

public static class AboutRules
{
    public const string ApplicationName = "Agilium Manager";
    public const string ApiApplicationName = "Agilium.Manager.API";
    public const string SupportEmail = "suporte@agilium.com.br";
    public const string Website = "http://www.agilium.com.br";

    public static readonly string[] Developers = ["Fábio Leite", "Thiago Hesketh"];
}

public sealed record AboutLicenseInfo(bool Registered, int RegisteredPdvCount);

public sealed record AboutInfo(
    string ApplicationName,
    string ProductName,
    string ApiVersion,
    string Framework,
    DateTimeOffset? BuildDateUtc,
    string SupportEmail,
    string Website,
    IReadOnlyList<string> Developers,
    AboutLicenseInfo License,
    string? CompanyName);

public sealed record AboutRepositoryData(
    bool LicenseRegistered,
    int RegisteredPdvCount,
    string? CompanyName);

public interface IAboutRepository
{
    Task<AboutRepositoryData> GetAsync(long companyId, CancellationToken cancellationToken);
}
