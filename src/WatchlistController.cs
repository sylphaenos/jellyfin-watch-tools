using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>Per-user watchlist: { "itemId": "dateAdded" }.</summary>
[Route("WatchTools/watchlist")]
public sealed class WatchlistController : UserListController
{
    public WatchlistController(ILibraryManager libraryManager, IUserManager userManager)
        : base(libraryManager, userManager)
    {
    }

    protected override UserListStore Store => Stores.Watchlist;

    // Same types as the home screen row.
    protected override BaseItemKind[] Kinds { get; } = [BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.Episode];

    [HttpPost("{itemId}")]
    public ActionResult Add(string itemId) => Save(itemId, DateTime.UtcNow.ToString("o"));
}
