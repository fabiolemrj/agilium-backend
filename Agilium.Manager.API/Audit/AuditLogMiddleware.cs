using Agilium.Manager.Application.Audit;

namespace Agilium.Manager.API.Audit;

/// <summary>
/// Records successful mutating requests (POST/PUT/PATCH/DELETE) in the legacy
/// <c>log_sist</c> table, mirroring the "Log do Sistema" trail written by the desktop app.
/// Failures while writing the trail never affect the API response.
/// </summary>
public sealed class AuditLogMiddleware
{
    private static readonly HashSet<string> MutatingMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "POST", "PUT", "PATCH", "DELETE"
    };

    private static readonly HashSet<string> IgnoredPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/v1/auth/login",
        "/api/v1/auth/logout"
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<AuditLogMiddleware> _logger;

    public AuditLogMiddleware(RequestDelegate next, ILogger<AuditLogMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        await _next(context);

        try
        {
            await TryWriteAsync(context);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Audit log middleware failed: {Message}",
                exception.Message);
        }
    }

    private async Task TryWriteAsync(HttpContext context)
    {
        if (!MutatingMethods.Contains(context.Request.Method))
        {
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
            || IgnoredPaths.Contains(path))
        {
            return;
        }

        if (context.Response.StatusCode is < 200 or >= 300)
        {
            return;
        }

        var writer = context.RequestServices.GetService<IAuditLogWriter>();
        if (writer is null)
        {
            return;
        }

        var userName = AuditTrail.ResolveUserName(context.User);
        var method = context.Request.Method.ToUpperInvariant();
        var screen = path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Skip(2)
            .FirstOrDefault() ?? "api";
        var control = $"{method} {path}";

        await writer.WriteAsync(
            new AuditLogWriteEntry(
                userName,
                $"Usuário executou a operação {method} em {path} pela API do Agilium Manager (HTTP {context.Response.StatusCode}).",
                screen,
                control.Length <= 50 ? control : control[..50],
                AuditTrail.ResolveMachine(context),
                null,
                AuditTrail.DescribeOperatingSystem()),
            CancellationToken.None);
    }
}
