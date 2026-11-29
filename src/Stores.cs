namespace Jellyfin.Plugin.WatchTools;

/// <summary>The two per-user lists. Files: hidden-{userId}.json and watchlist-{userId}.json.</summary>
public static class Stores
{
    /// <summary>The most items one user can have in a list. It stops a file from growing without limit.</summary>
    public const int MaxEntries = 5000;

    private static readonly IReadOnlySet<Guid> NoIds = new HashSet<Guid>();

    /// <summary>Hidden items: { "itemId": "lastPlayedDate" }.</summary>
    public static readonly UserListStore Hidden = new("hidden", MaxEntries);

    /// <summary>Watchlist items: { "itemId": "dateAdded" }.</summary>
    public static readonly UserListStore Watchlist = new("watchlist", MaxEntries);

    /// <summary>The user's hidden item ids. Empty if Hidden is off or the plugin is not loaded. Do not change the result.</summary>
    public static IReadOnlySet<Guid> HiddenIds(Guid userId) =>
        Plugin.Instance is not null && Plugin.Config.EnableHidden ? Hidden.LoadIds(userId) : NoIds;
}
