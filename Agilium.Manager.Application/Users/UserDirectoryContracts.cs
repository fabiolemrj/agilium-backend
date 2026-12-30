namespace Agilium.Manager.Application.Users;

public sealed record UserDirectoryEntry(
    string UserId,
    string DisplayName,
    string UserName,
    string? Email,
    string? ProfileName,
    bool Active,
    string? ProfileId);

public sealed record UserDirectoryPage(
    IReadOnlyList<UserDirectoryEntry> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record UserDirectoryQuery(
    string? Search,
    bool? Active,
    long? ProfileId,
    int Page,
    int PageSize);

public sealed record UserUpdateInput(
    string DisplayName,
    string UserName,
    string? Email,
    long ProfileId);

public enum UserWriteOutcome
{
    Success,
    NotFound,
    DuplicateUserName,
    InvalidProfile
}

public sealed record UserWriteResult(UserWriteOutcome Outcome, string? UserId, bool? Active = null);

public interface IUserDirectoryRepository
{
    Task<UserDirectoryPage> GetPageAsync(
        UserDirectoryQuery query,
        CancellationToken cancellationToken);

    Task<UserDirectoryEntry?> GetByIdAsync(
        long userId,
        CancellationToken cancellationToken);

    Task<UserWriteResult> UpdateAsync(
        long userId,
        UserUpdateInput input,
        CancellationToken cancellationToken);

    Task<UserWriteResult> SetActiveAsync(
        long userId,
        bool active,
        CancellationToken cancellationToken);
}
