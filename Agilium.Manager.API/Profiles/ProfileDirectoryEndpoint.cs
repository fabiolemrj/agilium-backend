using System.Globalization;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Profiles;
using MySqlConnector;

namespace Agilium.Manager.API.Profiles;

public sealed record ProfileDescriptionRequest(string? Description);

public sealed record ProfilePermissionsRequest(IReadOnlyList<string?>? AreaIds);

public static class ProfileDirectoryEndpoint
{
    public const string CreateProfilePolicy = "CanCreateProfiles";
    public const string CreateProfileTag = "TAG:1005";
    public const string RenameProfilePolicy = "CanRenameProfiles";
    public const string RenameProfileTag = "TAG:1007";
    public const string DeleteProfilePolicy = "CanDeleteProfiles";
    public const string DeleteProfileTag = "TAG:1006";
    public const string EditPermissionsPolicy = "CanEditProfilePermissions";
    public const string EditPermissionsTag = "TAG:1008";
    public const int MaximumDescriptionLength = 50;
    public const int MaximumAreaCount = 2000;

    public static IEndpointRouteBuilder MapProfileDirectoryEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/profiles", GetProfilesAsync)
            .WithName("GetProfiles")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet(
                "/api/v1/profiles/{profileId}/permissions",
                GetProfilePermissionsAsync)
            .WithName("GetProfilePermissions")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapPost("/api/v1/profiles", CreateProfileAsync)
            .WithName("CreateProfile")
            .RequireAuthorization(CreateProfilePolicy);
        endpoints.MapPut("/api/v1/profiles/{profileId}", RenameProfileAsync)
            .WithName("RenameProfile")
            .RequireAuthorization(RenameProfilePolicy);
        endpoints.MapDelete("/api/v1/profiles/{profileId}", DeleteProfileAsync)
            .WithName("DeleteProfile")
            .RequireAuthorization(DeleteProfilePolicy);
        endpoints.MapPut(
                "/api/v1/profiles/{profileId}/permissions",
                ReplacePermissionsAsync)
            .WithName("ReplaceProfilePermissions")
            .RequireAuthorization(EditPermissionsPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetProfilesAsync(
        IProfileDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var profiles = await repository.ListAsync(cancellationToken);
            return Results.Ok(profiles);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ProfileDirectory").LogError(
                "Read-only profile directory query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PROFILE_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> GetProfilePermissionsAsync(
        string profileId,
        IProfileDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!long.TryParse(
                profileId,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var parsedProfileId)
            || parsedProfileId <= 0)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["profileId"] = ["Profile id must be a positive integer."]
            });
        }

        try
        {
            var permissions = await repository.GetPermissionsAsync(
                parsedProfileId,
                cancellationToken);
            return permissions is null
                ? Results.NotFound(new { error = "PROFILE_NOT_FOUND" })
                : Results.Ok(permissions);
        }
        catch (MySqlException exception)
        {
            loggerFactory.CreateLogger("ProfileDirectory").LogError(
                "Read-only profile permissions query failed with MySQL error {ErrorNumber}.",
                exception.Number);
            return Results.Json(
                new { error = "PROFILE_DIRECTORY_UNAVAILABLE" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> CreateProfileAsync(
        ProfileDescriptionRequest request,
        IProfileDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        var description = TryBuildDescription(request, out var errors);
        if (description is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.CreateAsync(description, cancellationToken);
            return result.Outcome switch
            {
                ProfileWriteOutcome.Success => Results.Json(
                    new { id = result.ProfileId },
                    statusCode: StatusCodes.Status201Created),
                ProfileWriteOutcome.DuplicateDescription => Results.Conflict(
                    new { error = "PROFILE_DESCRIPTION_ALREADY_EXISTS" }),
                _ => Results.Json(
                    new { error = "PROFILE_WRITE_UNAVAILABLE" },
                    statusCode: StatusCodes.Status503ServiceUnavailable)
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "create", "description");
        }
    }

    private static async Task<IResult> RenameProfileAsync(
        string profileId,
        ProfileDescriptionRequest request,
        IProfileDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseProfileId(profileId, out var parsedProfileId))
        {
            return InvalidProfileIdResult();
        }

        var description = TryBuildDescription(request, out var errors);
        if (description is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.RenameAsync(
                parsedProfileId,
                description,
                cancellationToken);
            return result.Outcome switch
            {
                ProfileWriteOutcome.Success => Results.Ok(
                    new { id = result.ProfileId, description }),
                ProfileWriteOutcome.NotFound => Results.NotFound(
                    new { error = "PROFILE_NOT_FOUND" }),
                ProfileWriteOutcome.ProtectedProfile => Results.Conflict(
                    new { error = "PROFILE_PROTECTED" }),
                ProfileWriteOutcome.DuplicateDescription => Results.Conflict(
                    new { error = "PROFILE_DESCRIPTION_ALREADY_EXISTS" }),
                _ => Results.Json(
                    new { error = "PROFILE_WRITE_UNAVAILABLE" },
                    statusCode: StatusCodes.Status503ServiceUnavailable)
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "rename", "description");
        }
    }

    private static async Task<IResult> DeleteProfileAsync(
        string profileId,
        IProfileDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseProfileId(profileId, out var parsedProfileId))
        {
            return InvalidProfileIdResult();
        }

        try
        {
            var result = await repository.DeleteAsync(parsedProfileId, cancellationToken);
            return result.Outcome switch
            {
                ProfileWriteOutcome.Success => Results.NoContent(),
                ProfileWriteOutcome.NotFound => Results.NotFound(
                    new { error = "PROFILE_NOT_FOUND" }),
                ProfileWriteOutcome.ProtectedProfile => Results.Conflict(
                    new { error = "PROFILE_PROTECTED" }),
                ProfileWriteOutcome.InUse => Results.Conflict(
                    new { error = "PROFILE_IN_USE" }),
                _ => Results.Json(
                    new { error = "PROFILE_WRITE_UNAVAILABLE" },
                    statusCode: StatusCodes.Status503ServiceUnavailable)
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "delete", "description");
        }
    }

    private static async Task<IResult> ReplacePermissionsAsync(
        string profileId,
        ProfilePermissionsRequest request,
        IProfileDirectoryRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseProfileId(profileId, out var parsedProfileId))
        {
            return InvalidProfileIdResult();
        }

        var areaIds = TryBuildAreaIds(request, out var errors);
        if (areaIds is null)
        {
            return Results.ValidationProblem(errors);
        }

        try
        {
            var result = await repository.ReplacePermissionsAsync(
                parsedProfileId,
                areaIds,
                cancellationToken);
            return result.Outcome switch
            {
                ProfileWriteOutcome.Success => Results.Ok(new
                {
                    profileId = result.ProfileId,
                    selectedCount = result.SelectedCount,
                    allAreasSelected = result.AllAreasSelected
                }),
                ProfileWriteOutcome.NotFound => Results.NotFound(
                    new { error = "PROFILE_NOT_FOUND" }),
                ProfileWriteOutcome.InvalidAreas => Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["areaIds"] = ["One or more areas were not found."]
                    }),
                _ => Results.Json(
                    new { error = "PROFILE_WRITE_UNAVAILABLE" },
                    statusCode: StatusCodes.Status503ServiceUnavailable)
            };
        }
        catch (MySqlException exception)
        {
            return MapMySqlWriteException(exception, loggerFactory, "permissions", "areaIds");
        }
    }

    internal static string? TryBuildDescription(
        ProfileDescriptionRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;

        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0)
        {
            validation["description"] = ["Description is required."];
        }
        else if (description.Length > MaximumDescriptionLength)
        {
            validation["description"] =
                [$"Description must not exceed {MaximumDescriptionLength} characters."];
        }

        return validation.Count > 0 ? null : description;
    }

    internal static IReadOnlyCollection<long>? TryBuildAreaIds(
        ProfilePermissionsRequest request,
        out Dictionary<string, string[]> errors)
    {
        var validation = new Dictionary<string, string[]>();
        errors = validation;
        var areaIds = new HashSet<long>();

        if (request.AreaIds is null)
        {
            validation["areaIds"] = ["Area ids are required."];
            return null;
        }

        if (request.AreaIds.Count > MaximumAreaCount)
        {
            validation["areaIds"] = ["Too many area ids."];
            return null;
        }

        foreach (var raw in request.AreaIds)
        {
            if (!long.TryParse(
                    raw?.Trim(),
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var parsed)
                || parsed <= 0)
            {
                validation["areaIds"] = ["Area ids must be positive integers."];
                return null;
            }

            areaIds.Add(parsed);
        }

        return validation.Count > 0 ? null : areaIds;
    }

    private static bool TryParseProfileId(string? value, out long profileId)
    {
        profileId = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(
                value.Trim(),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out profileId)
            && profileId > 0;
    }

    private static IResult InvalidProfileIdResult() =>
        Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["profileId"] = ["Profile id must be a positive integer."]
        });

    private static IResult MapMySqlWriteException(
        MySqlException exception,
        ILoggerFactory loggerFactory,
        string action,
        string field)
    {
        loggerFactory.CreateLogger("ProfileDirectory").LogError(
            "Profile {Action} failed with MySQL error {ErrorNumber}.",
            action,
            exception.Number);
        if (exception.Number == 1062)
        {
            return Results.Conflict(new { error = "PROFILE_DESCRIPTION_ALREADY_EXISTS" });
        }

        if (exception.Number == 1406)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [field] = ["Value is too long."]
            });
        }

        if (exception.Number == 1451)
        {
            return Results.Conflict(new { error = "PROFILE_IN_USE" });
        }

        if (exception.Number == 1452)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                [field] = ["Reference was not found."]
            });
        }

        return Results.Json(
            new { error = "PROFILE_WRITE_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
