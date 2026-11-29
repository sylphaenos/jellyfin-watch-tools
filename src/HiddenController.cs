using System.Globalization;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>Per-user hidden list: { "itemId": "lastPlayedDate" }.</summary>
[Route("WatchTools/hidden")]
public sealed class HiddenController : UserListController
{
    // A date has about 28 characters.
    private const int MaxDateLength = 40;

    public HiddenController(ILibraryManager libraryManager, IUserManager userManager)
        : base(libraryManager, userManager)
    {
    }

    protected override UserListStore Store => Stores.Hidden;

    // The web page offers Hide on these types.
    protected override BaseItemKind[] Kinds { get; } = [BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.Season, BaseItemKind.Episode];

    /// <param name="lastPlayed">LastPlayedDate of the item when it was hidden. Empty if never played.</param>
    [HttpPost("{itemId}")]
    public ActionResult Add(string itemId, [FromQuery] string? lastPlayed)
    {
        lastPlayed ??= string.Empty;
        bool valid = lastPlayed.Length == 0
            || (lastPlayed.Length <= MaxDateLength
                && DateTimeOffset.TryParse(lastPlayed, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _));
        return valid ? Save(itemId, lastPlayed) : BadRequest();
    }
}
