using System.Globalization;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Querying;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>The Watchlist row. Home Screen Sections creates this class by name and calls GetResults.</summary>
public class WatchlistSectionHandler
{
    private static readonly BaseItemKind[] WatchTypes = [BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.Episode];

    /// <summary>The most items the row shows.</summary>
    private const int MaxItems = 100;

    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly IDtoService _dtoService;

    public WatchlistSectionHandler(ILibraryManager libraryManager, IUserManager userManager, IDtoService dtoService)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
        _dtoService = dtoService;
    }

    public QueryResult<BaseItemDto> GetResults(WatchlistSectionPayload payload)
    {
        User? user = _userManager.GetUserById(payload.UserId);
        if (user is null || !Plugin.Config.EnableWatchlist)
        {
            return new QueryResult<BaseItemDto>();
        }

        // The watchlist file stores { "itemId": "dateAdded" }. Read the dates.
        Dictionary<Guid, DateTimeOffset> dateAdded = new();
        foreach ((string key, string value) in Stores.Watchlist.Load(payload.UserId))
        {
            if (Guid.TryParse(key, out Guid id)
                && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset date))
            {
                dateAdded[id] = date;
            }
        }

        DateTimeOffset DateOf(Guid id) => dateAdded.GetValueOrDefault(id, DateTimeOffset.MinValue);

        // Pick the newest IDs first. This uses only memory, so it is cheap.
        // Watched items are already removed. IDs with a missing or bad date go last.
        Guid[] newestIds = Stores.Watchlist.LoadIds(payload.UserId)
            .OrderByDescending(DateOf)
            .Take(MaxItems)
            .ToArray();
        if (newestIds.Length == 0)
        {
            return new QueryResult<BaseItemDto>();
        }

        InternalItemsQuery query = new(user)
        {
            ItemIds = newestIds,
            Recursive = true,
            IncludeItemTypes = WatchTypes,
            IsPlayed = false,   // safety net, in case an item is watched before it is removed
            EnableTotalRecordCount = false
        };

        // Applies the user's library access.
        _libraryManager.ConfigureUserAccess(query, user);

        // The database does not return items newest first, so sort them again.
        List<BaseItem> items = _libraryManager.GetItemList(query)
            .OrderByDescending(item => DateOf(item.Id))
            .ThenBy(item => item.SortName)
            .ToList();

        DtoOptions dtoOptions = new()
        {
            Fields = [ItemFields.PrimaryImageAspectRatio],
            ImageTypes = [ImageType.Primary],
            ImageTypeLimit = 1
        };

        IReadOnlyList<BaseItemDto> dtos = _dtoService.GetBaseItemDtos(items, dtoOptions, user);
        return new QueryResult<BaseItemDto>(dtos);
    }
}

/// <summary>What Home Screen Sections sends to GetResults.</summary>
public class WatchlistSectionPayload
{
    public Guid UserId { get; set; }

    public string? AdditionalData { get; set; }
}
