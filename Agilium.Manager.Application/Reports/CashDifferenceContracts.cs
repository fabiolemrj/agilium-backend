namespace Agilium.Manager.Application.Reports;

public static class CashDifferenceType
{
    public const int Missing = 1;
    public const int Surplus = 2;
}

public static class CashDifferenceRules
{
    public const int DefaultPageSize = 50;
    public const int MaximumPageSize = 100;
    public const int MaximumPage = 100_000;

    public static string TypeLabel(int type) => type switch
    {
        CashDifferenceType.Missing => "Faltando",
        CashDifferenceType.Surplus => "Sobrando",
        _ => "Indefinido"
    };

    public static double SignedDifference(double closingAmount) => Math.Abs(closingAmount);

    public static int DifferenceType(double closingAmount) =>
        closingAmount > 0 ? CashDifferenceType.Missing : CashDifferenceType.Surplus;
}

public sealed record CashDifferenceQuery(
    DateTime DateFrom,
    DateTime DateTo,
    long? EmployeeId,
    int Page,
    int PageSize);

public sealed record CashDifferenceItem(
    string CashRegisterId,
    int RegisterNumber,
    string? OperatorId,
    string? OperatorName,
    double OpeningAmount,
    double ClosingAmount,
    double Amount,
    int Type,
    string Classification,
    DateTime? OpenedAt,
    DateTime? ClosedAt);

public sealed record CashDifferenceSummary(
    long RegisterCount,
    long MissingCount,
    long SurplusCount,
    double TotalMissing,
    double TotalSurplus);

public sealed record CashDifferenceResult(
    DateOnly DateFrom,
    DateOnly DateTo,
    string? CompanyName,
    CashDifferenceSummary Summary,
    IReadOnlyList<CashDifferenceItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record CashDifferenceEmployeeOption(
    string EmployeeId,
    string Name);

public sealed record CashDifferenceLookups(
    IReadOnlyList<CashDifferenceEmployeeOption> Employees);

public interface ICashDifferenceRepository
{
    Task<CashDifferenceResult> GetAsync(
        long companyId,
        CashDifferenceQuery query,
        CancellationToken cancellationToken);

    Task<CashDifferenceLookups> GetLookupsAsync(
        long companyId,
        CancellationToken cancellationToken);
}
