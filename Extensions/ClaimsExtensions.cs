using System.Security.Claims;

namespace InventoryApi.Extensions;

public static class ClaimsExtensions
{
    public static int? GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirst("sub")?.Value;
        return int.TryParse(value, out var id) ? id : null;
    }
}
