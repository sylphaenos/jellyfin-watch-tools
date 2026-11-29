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

        Guid[] ids = Stores.Watchlist.LoadIds(payload.UserId).ToArray();
        if (ids.Length == 0)
        {
            return new QueryResult<BaseItemDto>();
        }

        InternalItemsQuery query = new(user)
        {
            ItemIds = ids,
            Recursive = true,
            IncludeItemTypes = WatchTypes,
            IsPlayed = false,
            EnableTotalRecordCount = false,
            OrderBy = [(ItemSortBy.SortName, SortOrder.Ascending)],
            Limit = 100
        };

        // Applies the user's library access.
        _libraryManager.ConfigureUserAccess(query, user);

        IReadOnlyList<BaseItem> items = _libraryManager.GetItemList(query);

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
