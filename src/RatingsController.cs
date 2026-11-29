using System.Collections.Concurrent;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Returns the ids of the items the user rated, in order. Jellyfin cannot sort by the user's own rating
/// (UserData.Rating), so this endpoint does it. The web page then loads the items one page at a time.
/// A user can only read their own ratings.
///
/// Finding rated items scans the library, so the result is kept for 2 minutes. It is reused only when the
/// page asks (cached=true), which it does when the sort order changes. Opening the tab always scans again.
/// </summary>
[ApiController]
[Authorize]
[Route("WatchTools/ratings")]
public sealed class RatingsController : ControllerBase
{
    // How long a scan may be reused.
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(2);

    // One entry for each user and type.
    private static readonly ConcurrentDictionary<(Guid User, string Type), (DateTime At, RatedItem[] Items)> Scans = new();

    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly IUserDataManager _userDataManager;

    /// <summary>Group: 0 = show, 1 = season, 2 = other.</summary>
    private sealed record RatedItem(string Id, double Rating, int Group, string Name);

    public RatingsController(ILibraryManager libraryManager, IUserManager userManager, IUserDataManager userDataManager)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
        _userDataManager = userDataManager;
    }

    /// <param name="type">"movies", "tv" (series and seasons) or "episodes".</param>
    /// <param name="order">"name" (default), "desc" (best rated first) or "asc" (worst rated first).</param>
    /// <param name="cached">True: a scan of the last 2 minutes may be reused. Default: scan again.</param>
    [HttpGet]
    public ActionResult<string[]> GetIds([FromQuery] string type = "movies", [FromQuery] string order = "name", [FromQuery] bool cached = false)
    {
        Guid? userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        User? user = _userManager.GetUserById(userId.Value);
        if (user is null)
        {
            return Unauthorized();
        }

        // Only three types are valid, so the cache stays small.
        type = (type is "tv" or "episodes") ? type : "movies";

        RatedItem[] rated;
        if (cached && Scans.TryGetValue((userId.Value, type), out var scan) && DateTime.UtcNow - scan.At < CacheTime)
        {
            rated = scan.Items;
        }
        else
        {
            rated = Scan(user, type);
            Scans[(userId.Value, type)] = (DateTime.UtcNow, rated);
        }

        StringComparer names = StringComparer.OrdinalIgnoreCase;

        // Shows first, then seasons, then the rest. Each group in the chosen order.
        IOrderedEnumerable<RatedItem> byGroup = rated.OrderBy(r => r.Group);
        IEnumerable<RatedItem> sorted = order switch
        {
            "desc" => byGroup.ThenByDescending(r => r.Rating).ThenBy(r => r.Name, names),
            "asc" => byGroup.ThenBy(r => r.Rating).ThenBy(r => r.Name, names),
            _ => byGroup.ThenBy(r => r.Name, names)
        };

        return sorted.Select(r => r.Id).ToArray();
    }

    /// <summary>Reads every rated item of the type. This is the slow part.</summary>
    private RatedItem[] Scan(User user, string type)
    {
        BaseItemKind[] kinds = type switch
        {
            "tv" => [BaseItemKind.Series, BaseItemKind.Season],
            "episodes" => [BaseItemKind.Episode],
            _ => [BaseItemKind.Movie]
        };

        // Jellyfin has no "rated" filter. Likes (rating 6.5 or more) and Dislikes (rated, but lower)
        // together are every rated item.
        List<RatedItem> rated = new();
        foreach (bool liked in new[] { true, false })
        {
            InternalItemsQuery query = new(user)
            {
                Recursive = true,
                IncludeItemTypes = kinds,
                IsLiked = liked,   // true = Likes filter, false = Dislikes filter
                EnableTotalRecordCount = false
            };
            _libraryManager.ConfigureUserAccess(query, user);

            foreach (BaseItem item in _libraryManager.GetItemList(query))
            {
                // A rating of 0 or empty means "not rated".
                double rating = _userDataManager.GetUserData(user, item)?.Rating ?? 0;
                if (rating > 0)
                {
                    rated.Add(new RatedItem(item.Id.ToString("N"), rating, GroupOf(item), NameOf(item)));
                }
            }
        }

        return rated.ToArray();
    }

    private static int GroupOf(BaseItem item) => item switch
    {
        Series => 0,
        Season => 1,
        _ => 2
    };

    // Episodes: by show, season and episode number. Others: by sort name.
    private static string NameOf(BaseItem item) => item is Episode ep
        ? $"{ep.SeriesName} {(ep.ParentIndexNumber ?? 0):D4} {(ep.IndexNumber ?? 0):D4}"
        : item.SortName ?? item.Name ?? string.Empty;
}
