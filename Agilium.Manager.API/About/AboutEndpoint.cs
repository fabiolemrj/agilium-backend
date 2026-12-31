using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Claims;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.About;
using MySqlConnector;

namespace Agilium.Manager.API.About;

public static class AboutEndpoint
{
    public static IEndpointRouteBuilder MapAboutEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/about", GetAsync)
            .WithName("GetAboutInfo")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetAsync(
        HttpContext httpContext,
        IAboutRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadCompanyId(httpContext.User, out var companyId))
        {
            return Results.Json(
                new { error = "ACTOR_NOT_IDENTIFIED" },
                statusCode: StatusCodes.Status403Forbidden);
        }

        AboutRepositoryData data;
        try
        {
            data = await repository.GetAsync(companyId, cancellationToken);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("About").LogError(
                "About query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "ABOUT_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var assembly = typeof(AboutEndpoint).Assembly;
        var info = new AboutInfo(
            AboutRules.ApplicationName,
            AboutRules.ApplicationName,
            ResolveVersion(assembly),
            RuntimeInformation.FrameworkDescription,
            ResolveBuildDate(assembly),
            AboutRules.SupportEmail,
            AboutRules.Website,
            AboutRules.Developers,
            new AboutLicenseInfo(data.LicenseRegistered, data.RegisteredPdvCount),
            data.CompanyName);

        return Results.Ok(info);
    }

    private static string ResolveVersion(Assembly assembly)
    {
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var length = informational.IndexOf('+', StringComparison.Ordinal);
            return length > 0 ? informational[..length] : informational;
        }

        return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    }

    private static DateTimeOffset? ResolveBuildDate(Assembly assembly)
    {
        try
        {
            var location = assembly.Location;
            if (string.IsNullOrEmpty(location))
            {
                return null;
            }

            return new DateTimeOffset(File.GetLastWriteTimeUtc(location), TimeSpan.Zero);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static bool TryReadCompanyId(ClaimsPrincipal principal, out long companyId)
    {
        companyId = 0;
        var claim = principal.FindFirst("company_id");
        return long.TryParse(
                claim?.Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out companyId)
            && companyId > 0;
    }
}
