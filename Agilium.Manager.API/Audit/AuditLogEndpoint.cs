using System.Globalization;
using System.Text;
using Agilium.Manager.API.Users;
using Agilium.Manager.Application.Audit;
using MySqlConnector;

namespace Agilium.Manager.API.Audit;

public static class AuditLogEndpoint
{
    public const string ClearPolicy = "CanClearAuditLogs";
    public const string ClearTag = "TAG:1013";
    public const string ExportPolicy = "CanExportAuditLogs";
    public const string ExportTag = "TAG:1017";

    public const int DefaultPageSize = AuditLogRules.DefaultPageSize;
    public const int MaximumPageSize = AuditLogRules.MaximumPageSize;
    public const int MaximumPage = 100_000;

    public static IEndpointRouteBuilder MapAuditLogEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/audit-logs", GetPageAsync)
            .WithName("GetAuditLogs")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/audit-logs/export", ExportAsync)
            .WithName("ExportAuditLogs")
            .RequireAuthorization(ExportPolicy);
        endpoints.MapPost("/api/v1/audit-logs/clear", ClearAsync)
            .WithName("ClearAuditLogs")
            .RequireAuthorization(ClearPolicy);
        endpoints.MapGet("/api/v1/audit-logs/errors", GetErrorPageAsync)
            .WithName("GetAuditErrors")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/audit-logs/errors/{errorId:long}", GetErrorByIdAsync)
            .WithName("GetAuditErrorById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);
        endpoints.MapGet("/api/v1/audit-logs/{logId:long}", GetByIdAsync)
            .WithName("GetAuditLogById")
            .RequireAuthorization(UserDirectoryEndpoint.PermissionPolicy);

        return endpoints;
    }

    private static async Task<IResult> GetPageAsync(
        IAuditLogRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? user,
        string? from,
        string? to,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateFilters(
            search,
            user,
            from,
            to,
            page,
            pageSize,
            out var normalizedSearch,
            out var normalizedUser,
            out var fromDate,
            out var toDate);
        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.GetPageAsync(
                new AuditLogQuery(
                    normalizedSearch,
                    normalizedUser,
                    fromDate,
                    toDate,
                    page,
                    pageSize),
                cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "list");
        }
    }

    private static async Task<IResult> GetByIdAsync(
        long logId,
        IAuditLogRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (logId <= 0)
        {
            return NotFound("AUDIT_LOG_NOT_FOUND");
        }

        try
        {
            var detail = await repository.GetByIdAsync(logId, cancellationToken);
            return detail is null ? NotFound("AUDIT_LOG_NOT_FOUND") : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "detail");
        }
    }

    private static async Task<IResult> GetErrorPageAsync(
        IAuditLogRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? user,
        string? from,
        string? to,
        int page = 1,
        int pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateFilters(
            search,
            user,
            from,
            to,
            page,
            pageSize,
            out var normalizedSearch,
            out var normalizedUser,
            out var fromDate,
            out var toDate);
        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var result = await repository.GetErrorPageAsync(
                new AuditErrorQuery(
                    normalizedSearch,
                    normalizedUser,
                    fromDate,
                    toDate,
                    page,
                    pageSize),
                cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "errors");
        }
    }

    private static async Task<IResult> GetErrorByIdAsync(
        long errorId,
        IAuditLogRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        if (errorId <= 0)
        {
            return NotFound("AUDIT_ERROR_NOT_FOUND");
        }

        try
        {
            var detail = await repository.GetErrorByIdAsync(errorId, cancellationToken);
            return detail is null ? NotFound("AUDIT_ERROR_NOT_FOUND") : Results.Ok(detail);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "error-detail");
        }
    }

    private static async Task<IResult> ExportAsync(
        HttpContext httpContext,
        IAuditLogRepository repository,
        ILoggerFactory loggerFactory,
        string? search,
        string? user,
        string? from,
        string? to,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = ValidateFilters(
            search,
            user,
            from,
            to,
            1,
            DefaultPageSize,
            out var normalizedSearch,
            out var normalizedUser,
            out var fromDate,
            out var toDate);
        if (validationErrors.Count > 0)
        {
            return Results.ValidationProblem(validationErrors);
        }

        try
        {
            var export = await repository.ExportAsync(
                new AuditLogExportQuery(normalizedSearch, normalizedUser, fromDate, toDate),
                AuditTrail.ResolveUserName(httpContext.User),
                cancellationToken);
            var content = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(export.Content))
                .ToArray();
            return Results.File(content, $"{export.ContentType}; charset=utf-8", export.FileName);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "export");
        }
    }

    private static async Task<IResult> ClearAsync(
        HttpContext httpContext,
        IAuditLogRepository repository,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var actorName = AuditTrail.ResolveUserName(httpContext.User);
            var result = await repository.ClearAsync(actorName, cancellationToken);
            return Results.Ok(result);
        }
        catch (MySqlException exception)
        {
            return Unavailable(exception, loggerFactory, "clear");
        }
    }

    private static Dictionary<string, string[]> ValidateFilters(
        string? search,
        string? user,
        string? from,
        string? to,
        int page,
        int pageSize,
        out string? normalizedSearch,
        out string? normalizedUser,
        out DateOnly? fromDate,
        out DateOnly? toDate)
    {
        var errors = new Dictionary<string, string[]>();
        normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        normalizedUser = string.IsNullOrWhiteSpace(user) ? null : user.Trim();
        fromDate = null;
        toDate = null;

        if (page < 1 || page > MaximumPage)
        {
            errors["page"] = [$"Page must be between 1 and {MaximumPage}."];
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            errors["pageSize"] = [$"Page size must be between 1 and {MaximumPageSize}."];
        }

        if (normalizedSearch?.Length > AuditLogRules.MaximumSearchLength)
        {
            errors["search"] =
                [$"Search must not exceed {AuditLogRules.MaximumSearchLength} characters."];
        }

        if (normalizedUser?.Length > AuditLogRules.MaximumUserLength)
        {
            errors["user"] =
                [$"User must not exceed {AuditLogRules.MaximumUserLength} characters."];
        }

        if (!string.IsNullOrWhiteSpace(from))
        {
            if (TryParseDate(from, out var parsedFrom))
            {
                fromDate = parsedFrom;
            }
            else
            {
                errors["from"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        if (!string.IsNullOrWhiteSpace(to))
        {
            if (TryParseDate(to, out var parsedTo))
            {
                toDate = parsedTo;
            }
            else
            {
                errors["to"] = ["Date must use the yyyy-MM-dd format."];
            }
        }

        if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
        {
            errors["to"] = ["End date must not be before the start date."];
        }

        return errors;
    }

    private static bool TryParseDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(
            value.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);

    private static IResult NotFound(string errorCode) =>
        Results.NotFound(new { error = errorCode });

    private static IResult Unavailable(MySqlException exception, ILoggerFactory loggerFactory, string operation)
    {
        loggerFactory.CreateLogger("AuditLog").LogError(
            "Audit log {Operation} query failed with MySQL error {ErrorNumber}.",
            operation,
            exception.Number);
        return Results.Json(
            new { error = "AUDIT_LOG_UNAVAILABLE" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
