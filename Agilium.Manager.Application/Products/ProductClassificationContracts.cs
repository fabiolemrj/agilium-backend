namespace Agilium.Manager.Application.Products;

public sealed record ProductClassificationItem(
    string Id,
    string Code,
    string Name,
    int Status,
    long ProductCount);

public sealed record ProductClassificationPage(
    IReadOnlyList<ProductClassificationItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record ProductClassificationQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record ProductClassificationWriteInput(
    string Name,
    int? Status);

public sealed record ProductGroupDetail(
    string GroupId,
    string Code,
    string Name,
    int Status,
    long ProductCount,
    long SubGroupCount);

public sealed record ProductSubGroupItem(
    string SubGroupId,
    string GroupId,
    string Name,
    int Status,
    long ProductCount);

public enum ProductClassificationOutcome
{
    Success,
    NotFound,
    InUse,
    Conflict,
    Unavailable
}

public sealed record ProductClassificationWriteResult(
    ProductClassificationOutcome Outcome,
    string? Id = null);

public interface IProductClassificationRepository
{
    Task<ProductClassificationPage> GetGroupPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken);

    Task<ProductGroupDetail?> GetGroupByIdAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> CreateGroupAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> UpdateGroupAsync(
        long companyId,
        long groupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> DeleteGroupAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken);

    Task<ProductSubGroupItem[]?> GetSubGroupsAsync(
        long companyId,
        long groupId,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> CreateSubGroupAsync(
        long companyId,
        long groupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> UpdateSubGroupAsync(
        long companyId,
        long groupId,
        long subGroupId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> DeleteSubGroupAsync(
        long companyId,
        long groupId,
        long subGroupId,
        CancellationToken cancellationToken);

    Task<ProductClassificationPage> GetDepartmentPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken);

    Task<ProductClassificationItem?> GetDepartmentByIdAsync(
        long companyId,
        long departmentId,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> CreateDepartmentAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> UpdateDepartmentAsync(
        long companyId,
        long departmentId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> DeleteDepartmentAsync(
        long companyId,
        long departmentId,
        CancellationToken cancellationToken);

    Task<ProductClassificationPage> GetBrandPageAsync(
        long companyId,
        ProductClassificationQuery query,
        CancellationToken cancellationToken);

    Task<ProductClassificationItem?> GetBrandByIdAsync(
        long companyId,
        long brandId,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> CreateBrandAsync(
        long companyId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> UpdateBrandAsync(
        long companyId,
        long brandId,
        ProductClassificationWriteInput input,
        CancellationToken cancellationToken);

    Task<ProductClassificationWriteResult> DeleteBrandAsync(
        long companyId,
        long brandId,
        CancellationToken cancellationToken);
}
