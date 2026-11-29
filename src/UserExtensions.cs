using System.Security.Claims;

namespace Jellyfin.Plugin.WatchTools;

public static class UserExtensions
{
    /// <summary>The signed-in user's id. Jellyfin puts it in the "Jellyfin-UserId" claim. Null when missing.</summary>
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        string? value = user.FindFirst("Jellyfin-UserId")?.Value;
        return Guid.TryParse(value, out Guid id) ? id : null;
    }
}
