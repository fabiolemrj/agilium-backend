using Agilium.PDV.Infrastructure.Legacy;
using Microsoft.AspNetCore.Diagnostics;

namespace Agilium.PDV.API.Legacy;

public sealed class PdvLegacyConnectionUnavailableExceptionHandler : IExceptionHandler
{
    private readonly ILogger<PdvLegacyConnectionUnavailableExceptionHandler> _logger;

    public PdvLegacyConnectionUnavailableExceptionHandler(
        ILogger<PdvLegacyConnectionUnavailableExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not PdvLegacyConnectionUnavailableException)
        {
            return false;
        }

        _logger.LogError(
            "PDV query rejected because the legacy MySQL connection is not configured.");
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await httpContext.Response.WriteAsJsonAsync(
            new { error = "LEGACY_DATABASE_UNAVAILABLE" },
            cancellationToken);
        return true;
    }
}
