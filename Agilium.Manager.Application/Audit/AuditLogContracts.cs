namespace Agilium.Manager.Application.Audit;

public static class AuditLogRules
{
    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumSearchLength = 100;
    public const int MaximumUserLength = 50;
    public const int MaximumExportRows = 50_000;

    public const string LogonToken = "logon";
    public const string LogoffToken = "logoff";

    public static DateOnly CurrentMonthCutoff(DateOnly today) => new(today.Year, today.Month, 1);

    public static bool IsProtectedFromCleanup(string? description) =>
        description is not null
        && (description.Contains(LogonToken, StringComparison.OrdinalIgnoreCase)
            || description.Contains(LogoffToken, StringComparison.OrdinalIgnoreCase));
}

public sealed record AuditLogQuery(
    string? Search,
    string? User,
    DateOnly? From,
    DateOnly? To,
    int Page,
    int PageSize);

public sealed record AuditLogExportQuery(
    string? Search,
    string? User,
    DateOnly? From,
    DateOnly? To);

public sealed record AuditLogItem(
    long Id,
    string? UserName,
    string? Description,
    string? Screen,
    string? Control,
    string? Machine,
    DateOnly? LogDate,
    string? LogTime,
    bool HasSql);

public sealed record AuditLogPage(
    IReadOnlyList<AuditLogItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record AuditLogDetail(
    long Id,
    string? UserName,
    string? Description,
    string? Screen,
    string? Control,
    string? Machine,
    DateOnly? LogDate,
    string? LogTime,
    string? Sql,
    string? OperatingSystem);

public sealed record AuditErrorQuery(
    string? Search,
    string? User,
    DateOnly? From,
    DateOnly? To,
    int Page,
    int PageSize);

public sealed record AuditErrorItem(
    long Id,
    string? UserName,
    string? Error,
    string? Kind,
    string? Screen,
    string? Control,
    string? Machine,
    DateOnly? LogDate,
    string? LogTime,
    bool HasSql);

public sealed record AuditErrorPage(
    IReadOnlyList<AuditErrorItem> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record AuditErrorDetail(
    long Id,
    string? UserName,
    string? Error,
    string? Kind,
    string? Screen,
    string? Control,
    string? Machine,
    DateOnly? LogDate,
    string? LogTime,
    string? Sql);

public sealed record AuditLogExport(string FileName, string ContentType, string Content);

public sealed record AuditLogClearResult(
    DateOnly CutoffDate,
    int Exported,
    int Deleted,
    string FileName,
    string Content);

public sealed record AuditLogWriteEntry(
    string? UserName,
    string Description,
    string? Screen,
    string? Control,
    string? Machine,
    string? Sql,
    string? OperatingSystem);

public interface IAuditLogRepository
{
    Task<AuditLogPage> GetPageAsync(AuditLogQuery query, CancellationToken cancellationToken);

    Task<AuditLogDetail?> GetByIdAsync(long id, CancellationToken cancellationToken);

    Task<AuditErrorPage> GetErrorPageAsync(
        AuditErrorQuery query,
        CancellationToken cancellationToken);

    Task<AuditErrorDetail?> GetErrorByIdAsync(long id, CancellationToken cancellationToken);

    Task<AuditLogExport> ExportAsync(
        AuditLogExportQuery query,
        string? actorName,
        CancellationToken cancellationToken);

    Task<AuditLogClearResult> ClearAsync(string? actorName, CancellationToken cancellationToken);
}

public interface IAuditLogWriter
{
    Task WriteAsync(AuditLogWriteEntry entry, CancellationToken cancellationToken);
}
