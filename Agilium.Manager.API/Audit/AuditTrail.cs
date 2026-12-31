using System.Net;
using System.Runtime.InteropServices;
using System.Security.Claims;
using Agilium.Manager.Application.Audit;

namespace Agilium.Manager.API.Audit;

public static class AuditTrail
{
    public static string? ResolveUserName(ClaimsPrincipal principal) =>
        principal.FindFirst("unique_name")?.Value
        ?? principal.FindFirst(ClaimTypes.Name)?.Value
        ?? principal.FindFirst("sub")?.Value;

    public static string ResolveMachine(HttpContext context)
    {
        var header = context.Request.Headers["X-Agilium-Machine"].ToString();
        if (!string.IsNullOrWhiteSpace(header))
        {
            return header.Trim();
        }

        var remote = context.Connection.RemoteIpAddress;
        if (remote is null)
        {
            return "API Manager";
        }

        return IPAddress.IsLoopback(remote) ? "localhost" : remote.ToString();
    }

    public static string DescribeOperatingSystem() =>
        $"{RuntimeInformation.FrameworkDescription}|{RuntimeInformation.OSDescription}";

    public static async Task TryWriteAsync(
        HttpContext context,
        string? userName,
        string description,
        string screen,
        string control,
        string? sql = null)
    {
        try
        {
            var writer = context.RequestServices.GetService<IAuditLogWriter>();
            if (writer is null)
            {
                return;
            }

            await writer.WriteAsync(
                new AuditLogWriteEntry(
                    userName,
                    description,
                    screen,
                    control,
                    ResolveMachine(context),
                    sql,
                    DescribeOperatingSystem()),
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            var logger = context.RequestServices
                .GetService<ILoggerFactory>()
                ?.CreateLogger("AuditTrail");
            logger?.LogWarning(
                exception,
                "Audit trail write failed: {Message}",
                exception.Message);
        }
    }
}
