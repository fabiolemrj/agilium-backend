namespace Agilium.Manager.Application.Employees;

public sealed record EmployeeListItem(
    string EmployeeId,
    string Code,
    string Name,
    int Status,
    int Shift,
    string? Document,
    string? RfidCode,
    string? UserName,
    string? ProfileName,
    string? CompanyName);

public sealed record EmployeePage(
    EmployeeListItem[] Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record EmployeeQuery(
    string? Search,
    int? Status,
    int Page,
    int PageSize);

public sealed record EmployeeAddress(
    string AddressId,
    string Street,
    string? Number,
    string? Complement,
    string? District,
    string? ZipCode,
    string? City,
    string? State,
    string? Country,
    int? Ibge,
    string? Reference);

public sealed record EmployeeDetail(
    string EmployeeId,
    string Code,
    string Name,
    int Status,
    int Shift,
    int NightShift,
    int Role,
    string? Cpf,
    string? Rg,
    DateOnly? HiredAt,
    DateOnly? DismissedAt,
    string? RfidCode,
    string? UserId,
    string? UserName,
    string? ProfileName,
    EmployeeAddress? Address);

public sealed record EmployeeUserReference(
    string Id,
    string UserName,
    string Name);

public sealed record EmployeeLookups(
    EmployeeUserReference[] Users);

public sealed record EmployeeAddressInput(
    string Street,
    string? Number,
    string? Complement,
    string? District,
    string? ZipCode,
    string? City,
    string? State,
    string? Country,
    int? Ibge,
    string? Reference);

public sealed record EmployeeWriteInput(
    string? Code,
    string Name,
    int Status,
    int Shift,
    int NightShift,
    int Role,
    string? Cpf,
    string? Rg,
    DateOnly? HiredAt,
    DateOnly? DismissedAt,
    string? RfidCode,
    long? UserId,
    EmployeeAddressInput? Address);

public enum EmployeeOutcome
{
    Success,
    NotFound,
    InUse,
    CodeInUse,
    UserInUse,
    InvalidUser,
    Conflict
}

public sealed record EmployeeWriteResult(
    EmployeeOutcome Outcome,
    string? Id = null);

public interface IEmployeeRepository
{
    Task<EmployeePage> GetPageAsync(
        long companyId,
        EmployeeQuery query,
        CancellationToken cancellationToken);

    Task<EmployeeDetail?> GetByIdAsync(
        long companyId,
        long employeeId,
        CancellationToken cancellationToken);

    Task<EmployeeLookups> GetLookupsAsync(
        long companyId,
        long? employeeId,
        CancellationToken cancellationToken);

    Task<EmployeeWriteResult> CreateAsync(
        long companyId,
        EmployeeWriteInput input,
        CancellationToken cancellationToken);

    Task<EmployeeWriteResult> UpdateAsync(
        long companyId,
        long employeeId,
        EmployeeWriteInput input,
        CancellationToken cancellationToken);

    Task<EmployeeWriteResult> DeleteAsync(
        long companyId,
        long employeeId,
        CancellationToken cancellationToken);
}
