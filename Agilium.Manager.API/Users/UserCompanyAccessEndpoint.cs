using System.Globalization;
using Agilium.Manager.Application.Users;
using MySqlConnector;

namespace Agilium.Manager.API.Users;

public sealed record UserCompaniesRequest(IReadOnlyList<string?>? CompanyIds);

public static class UserCompanyAccessEndpoint
{
    public const string AuthorizeCompaniesPolicy = "CanAuthorizeCompanies";
    public const string AuthorizeCompaniesTag = "TAG:2043";
    public const int MaximumCompanyCount = 5000;

    public static IEndpointRouteBuilder MapUserCompanyAccessEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/users/{userId}/companies", GetUserCompaniesAsync)
            .WithName("GetUserCompanies")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPut("/api/v1/users/{userId}/companies", ReplaceUserCompaniesAsync)
            .WithName("ReplaceUserCompanies")
            .RequireAuthorization(AuthorizeCompaniesPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetUserCompaniesAsync(
        string userId,
        IUserCompanyAccessRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseUserId(userId, out var parsedUserId))
        {
            return InvalidUserIdResult();
        }

        try
        {
            var access = await repository.GetAsync(parsedUserId, cancellationToken);
            return access is null
                ? Results.NotFound(new { error = "USER_NOT_FOUND" })
                : Results.Ok(access);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("UserCompanyAccess").LogError(
                "Read-only user company access query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "USER_COMPANY_ACCESS_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> ReplaceUserCompaniesAsync(
        string userId,
        UserCompaniesRequest request,
        IUserCompanyAccessRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseUserId(userId, out var parsedUserId))
        {
            return InvalidUserIdResult();
        }

        var companyIds = TryBuildCompanyIds(request, out var errors);
        if (companyIds is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.ReplaceCompaniesAsync(
                parsedUserId,
                companyIds,
                cancellationToken);
            return result.Outcome switch
            {
                UserCompanyWriteOutcome.Success => Results.Ok(new
                {
                    userId = result.UserId,
                    authorizedCount = result.AuthorizedCount,
                    allCompaniesAuthorized = result.AllCompaniesAuthorized
                }),
                UserCompanyWriteOutcome.NotFound => Results.NotFound(
                    new { error = "USER_NOT_FOUND" }),
                UserCompanyWriteOutcome.InvalidCompanies => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["companyIds"] = ["One or more companies were not found."]
                    }),
                _ => Results.Json(
                    new { error = "USER_COMPANY_WRITE_UNAVAILABLE" },
                    statusCode: StatusCodes.Status503ServiceUnavailable)
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory);
        }
    }

    internal static IReadOnlyCollection<long>? TryBuildCompanyIds(
        UserCompaniesRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;
        var companyIds = new HashSet<long>();

        if (request.CompanyIds is null)
        {
            validation["companyIds"] = ["Company ids are required."];
            return null;
        }

        if (request.CompanyIds.Count > MaximumCompanyCount)
        {
            validation["companyIds"] = ["Too many company ids."];
            return null;
        }

        foreach (var raw in request.CompanyIds)
        {
            if (!long.TryParse(
                    raw?.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsed)
                || parsed <= 0)
            {
                validation["companyIds"] = ["Company ids must be positive integers."];
                return null;
            }

            companyIds.Add(parsed);
        }

        return validation.Count > 0 ? null : companyIds;
    }

    private static bool TryParseUserId(string? value, out long userId)
    {
        userId = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(
                value.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out userId)
            && userId > 0;
    }

    private static IResult InvalidUserIdResult() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["userId"] = ["User id must be a positive integer."]
        });

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory)
    {
        loggerFactory.CreateLogger("UserCompanyAccess").LogError(
            "User company authorization failed with MySQL error {ErrorNumber}.",
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "USER_COMPANY_WRITE_CONFLICT" });
        }

        if (exception.Number == 1452)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["companyIds"] = ["One or more companies were not found."]
            });
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "USER_COMPANY_IN_USE" });
        }

        return Results.Json(
            new { error = "USER_COMPANY_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
