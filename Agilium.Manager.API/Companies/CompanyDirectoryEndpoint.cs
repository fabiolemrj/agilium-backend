using System.Globalization;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Companies;
using MySqlConnector;

namespace Agilium.Manager.API.Companies;

public static class CompanyDirectoryEndpoint
{
    public static IEndpointRouteBuilder MapCompanyDirectoryEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/companies", GetCompaniesAsync)
            .WithName("GetCompanies")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet(
                "/api/v1/companies/{companyId}/users",
                GetCompanyUsersAsync)
            .WithName("GetCompanyUsers")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetCompaniesAsync(
        ICompanyDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var companies = await repository.ListAsync(cancellationToken);
            return Results.Ok(companies);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("CompanyDirectory").LogError(
                "Read-only company directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "COMPANY_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetCompanyUsersAsync(
        string companyId,
        ICompanyDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(
                companyId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedCompanyId)
            || parsedCompanyId <= 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["companyId"] = ["Company id must be a positive integer."]
            });
        }

        try
        {
            var company = await repository.GetUsersAsync(parsedCompanyId, cancellationToken);
            return company is null
                ? Results.NotFound(new { error = "COMPANY_NOT_FOUND" })
                : Results.Ok(company);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("CompanyDirectory").LogError(
                "Read-only company users query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "COMPANY_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
