using System.Globalization;
using Agilium.Manager.Application.Users;
using Microsoft.AspNetCore.Authorization;
using MySqlConnector;

namespace Agilium.Manager.API.Users;

public sealed record UserUpdateRequest(
    string? DisplayName,
    string? UserName,
    string? Email,
    string? ProfileId);

public static class UserDirectoryEndpoint
{
    public const string PermissionPolicy = "CanViewUsers";
    public const string UpdateUserPolicy = "CanUpdateUsers";
    public const string SetUserActivePolicy = "CanSetUserActive";
    public const string UpdateUserTag = "TAG:1004";
    public const string SetUserActiveTag = "TAG:1003";
    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;
    public const int MaximumSearchLength = 100;
    public const int MaximumDisplayNameLength = 50;
    public const int MaximumUserNameLength = 20;
    public const int MaximumEmailLength = 100;

    public static IEndpointRouteBuilder MapUserDirectoryEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/users", GetUsersAsync)
            .WithName("GetUsers")
            .RequireAuthorization(PermissionPolicy);
        endpoints.MapGet("/api/v1/users/{userId}", GetUserByIdAsync)
            .WithName("GetUserById")
            .RequireAuthorization(PermissionPolicy);
        endpoints.MapPut("/api/v1/users/{userId}", UpdateUserAsync)
            .WithName("UpdateUser")
            .RequireAuthorization(UpdateUserPolicy);
        endpoints.MapPost("/api/v1/users/{userId}/deactivate", DeactivateUserAsync)
            .WithName("DeactivateUser")
            .RequireAuthorization(SetUserActivePolicy);
        endpoints.MapPost("/api/v1/users/{userId}/activate", ActivateUserAsync)
            .WithName("ActivateUser")
            .RequireAuthorization(SetUserActivePolicy);

        return endpoints;
    }

    private static async Task<IResult> GetUsersAsync(
        IUserDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? active,
        string? profileId,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = new Dictionary<string, string[]>();
        if (page < 1 || page > MaximumPage)
        {
            validationErrors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            validationErrors["pageSize"] =
                [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (search?.Trim().Length > MaximumSearchLength)
        {
            validationErrors["search"] =
                [$"Search must not exceed {MaximumSearchLength} characters."];
        }

        bool? activeFilter = null;
        if (!string.IsNullOrWhiteSpace(active))
        {
            if (string.Equals(active, "true", StringComparison.OrdinalIgnoreCase))
            {
                activeFilter = true;
            }
            else if (string.Equals(active, "false", StringComparison.OrdinalIgnoreCase))
            {
                activeFilter = false;
            }
            else
            {
                validationErrors["active"] = ["Active must be 'true' or 'false'."];
            }
        }

        long? profileIdFilter = null;
        if (!string.IsNullOrWhiteSpace(profileId))
        {
            if (long.TryParse(
                    profileId,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsedProfileId)
                && parsedProfileId > 0)
            {
                profileIdFilter = parsedProfileId;
            }
            else
            {
                validationErrors["profileId"] = ["Profile id must be a positive integer."];
            }
        }

        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        var query = new UserDirectoryQuery(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            activeFilter,
            profileIdFilter,
            page,
            pageSize);
        try
        {
            var result = await repository.GetPageAsync(query, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("UserDirectory").LogError(
                "Read-only user directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "USER_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetUserByIdAsync(
        string userId,
        IUserDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(
                userId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedUserId)
            || parsedUserId <= 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["userId"] = ["User id must be a positive integer."]
            });
        }

        try
        {
            var entry = await repository.GetByIdAsync(parsedUserId, cancellationToken);
            return entry is null
                ? Results.NotFound(new { error = "USER_NOT_FOUND" })
                : Results.Ok(entry);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("UserDirectory").LogError(
                "Read-only user lookup failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "USER_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> UpdateUserAsync(
        string userId,
        UserUpdateRequest request,
        IUserDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseUserId(userId, out var parsedUserId))
        {
            return InvalidUserIdResult();
        }

        var input = TryBuildUpdateInput(request, out var errors);
        if (input is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.UpdateAsync(parsedUserId, input, cancellationToken);
            return result.Outcome switch
            {
                UserWriteOutcome.Success => Results.Ok(new { id = result.UserId }),
                UserWriteOutcome.NotFound => Results.NotFound(new { error = "USER_NOT_FOUND" }),
                UserWriteOutcome.DuplicateUserName => Results.Conflict(
                    new { error = "USER_NAME_ALREADY_EXISTS" }),
                UserWriteOutcome.InvalidProfile => Results.ValidationProblem(
                    new Dictionary<string, string[]> { ["profileId"] = ["Profile was not found."] }),
                _ => Results.Json(
                    new { error = "USER_WRITE_UNAVAILABLE" },
                    statusCode: StatusCodes.Status503ServiceUnavailable)
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "update");
        }
    }

    private static Task<IResult> DeactivateUserAsync(
        string userId,
        IUserDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        SetActiveAsync(userId, false, repository, loggerFactory, cancellationToken);

    private static Task<IResult> ActivateUserAsync(
        string userId,
        IUserDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default) =>
        SetActiveAsync(userId, true, repository, loggerFactory, cancellationToken);

    private static async Task<IResult> SetActiveAsync(
        string userId,
        bool active,
        IUserDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (!TryParseUserId(userId, out var parsedUserId))
        {
            return InvalidUserIdResult();
        }

        try
        {
            var result = await repository.SetActiveAsync(parsedUserId, active, cancellationToken);
            return result.Outcome == UserWriteOutcome.Success
                ? Results.Ok(new { id = result.UserId, active })
                : Results.NotFound(new { error = "USER_NOT_FOUND" });
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "set active");
        }
    }

    internal static UserUpdateInput? TryBuildUpdateInput(
        UserUpdateRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var displayName = request.DisplayName?.Trim() ?? string.Empty;
        if (displayName.Length == 0)
        {
            validation["displayName"] = ["Display name is required."];
        }
        else if (displayName.Length > MaximumDisplayNameLength)
        {
            validation["displayName"] =
                [$"Display name must not exceed {MaximumDisplayNameLength} characters."];
        }

        var userName = request.UserName?.Trim() ?? string.Empty;
        if (userName.Length == 0)
        {
            validation["userName"] = ["User name is required."];
        }
        else if (userName.Length > MaximumUserNameLength)
        {
            validation["userName"] =
                [$"User name must not exceed {MaximumUserNameLength} characters."];
        }
        else if (userName.Any(char.IsWhiteSpace))
        {
            validation["userName"] = ["User name must not contain spaces."];
        }

        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (email is not null)
        {
            if (email.Length > MaximumEmailLength)
            {
                validation["email"] = [$"Email must not exceed {MaximumEmailLength} characters."];
            }
            else if (!email.Contains('@', StringComparison.Ordinal)
                || email.StartsWith('@')
                || email.EndsWith('@'))
            {
                validation["email"] = ["Email is invalid."];
            }
        }

        long profileId = 0;
        if (!long.TryParse(
                request.ProfileId?.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out profileId)
            || profileId <= 0
            || profileId > int.MaxValue)
        {
            validation["profileId"] = ["Profile id must be a positive integer."];
        }

        if (validation.Count > 0)
        {
            return null;
        }

        return new UserUpdateInput(displayName, userName, email, profileId);
    }

    private static bool TryParseUserId(string? value, out long userId)
    {
        userId = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out userId)
            && userId > 0;
    }

    private static IResult InvalidUserIdResult() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["userId"] = ["User id must be a positive integer."]
        });

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action)
    {
        loggerFactory.CreateLogger("UserDirectory").LogError(
            "User {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "USER_NAME_ALREADY_EXISTS" });
        }

        if (exception.Number == 1452)
        {
            return Results.Json(
                new { error = "USER_REFERENCE_MISSING" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (exception.Number == 1451)
        {
            return Results.Json(
                new { error = "USER_IN_USE" },
                statusCode: StatusCodes.Status409Conflict);
        }

        return Results.Json(
            new { error = "USER_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
