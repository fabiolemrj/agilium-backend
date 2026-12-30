using System.Globalization;
using System.Security.Claims;

namespace Agilium.PDV.API.Operator;

internal static class PdvActor
{
    public static bool TryRead(
        ClaimsPrincipal principal,
        out long companyId,
        out long userId)
    {
        companyId = 0;
        userId = 0;
        var userClaim = principal.FindFirst("sub") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        var companyClaim = principal.FindFirst("company_id");
        return TryParsePositiveId(userClaim?.Value, out userId)
            && TryParsePositiveId(companyClaim?.Value, out companyId);
    }

    private static bool TryParsePositiveId(string? value, out long id)
    {
        id = 0;
        return !string.IsNullOrWhiteSpace(value)
            && long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out id)
            && id > 0;
    }
}
