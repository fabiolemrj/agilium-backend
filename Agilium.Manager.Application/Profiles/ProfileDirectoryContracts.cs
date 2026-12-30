namespace Agilium.Manager.Application.Profiles;

public sealed record ProfileSummary(
    string ProfileId,
    string Description,
    long UserCount);

public sealed record PermissionArea(
    string AreaId,
    string Title,
    int Hierarchy,
    int Order,
    int SubItem,
    int? Tag,
    bool Selected);

public sealed record ProfilePermissions(
    string ProfileId,
    string ProfileName,
    IReadOnlyList<PermissionArea> Areas);

public enum ProfileWriteOutcome
{
    Success,
    NotFound,
    ProtectedProfile,
    DuplicateDescription,
    InUse,
    InvalidAreas
}

public sealed record ProfileWriteResult(
    ProfileWriteOutcome Outcome,
    string? ProfileId = null,
    int? SelectedCount = null,
    bool? AllAreasSelected = null);

public interface IProfileDirectoryRepository
{
    Task<IReadOnlyList<ProfileSummary>> ListAsync(
        CancellationToken cancellationToken);

    Task<ProfilePermissions?> GetPermissionsAsync(
        long profileId,
        CancellationToken cancellationToken);

    Task<ProfileWriteResult> CreateAsync(
        string description,
        CancellationToken cancellationToken);

    Task<ProfileWriteResult> RenameAsync(
        long profileId,
        string description,
        CancellationToken cancellationToken);

    Task<ProfileWriteResult> DeleteAsync(
        long profileId,
        CancellationToken cancellationToken);

    Task<ProfileWriteResult> ReplacePermissionsAsync(
        long profileId,
        IReadOnlyCollection<long> areaIds,
        CancellationToken cancellationToken);
}
