using Agilium.Manager.Infrastructure.Legacy;
using Microsoft.AspNetCore.Diagnostics;

namespace Agilium.Manager.API.Legacy;

public sealed class LegacyConnectionUnavailableExceptionHandler : IExceptionHandler
{
    private readonly ILogger<LegacyConnectionUnavailableExceptionHandler> _logger;

    public LegacyConnectionUnavailableExceptionHandler(
        ILogger<LegacyConnectionUnavailableExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not LegacyConnectionUnavailableException)
        {
            return false;
        }

        _logger.LogError(
            "Directory query rejected because the legacy MySQL connection is not configured.");
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await httpContext.Response.WriteAsJsonAsync(
            new { error = "LEGACY_DATABASE_UNAVAILABLE" },
            cancellationToken);
        return true;
    }
}
