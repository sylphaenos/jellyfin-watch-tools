using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Removes an item from the user's watchlist when the user has watched it.
/// A show leaves the list when its last episode is watched.
/// </summary>
public sealed class WatchlistCleaner : IHostedService
{
    private readonly IUserDataManager _userDataManager;
    private readonly IUserManager _userManager;
    private readonly ILibraryManager _libraryManager;
    private readonly ILogger<WatchlistCleaner> _logger;

    public WatchlistCleaner(
        IUserDataManager userDataManager,
        IUserManager userManager,
        ILibraryManager libraryManager,
        ILogger<WatchlistCleaner> logger)
    {
        _userDataManager = userDataManager;
        _userManager = userManager;
        _libraryManager = libraryManager;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _userDataManager.UserDataSaved += OnUserDataSaved;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _userDataManager.UserDataSaved -= OnUserDataSaved;
        return Task.CompletedTask;
    }

    // Runs on the thread that saves the user data, so it must be fast and must not throw.
    private void OnUserDataSaved(object? sender, UserDataSaveEventArgs e)
    {
        if (e.UserData?.Played != true || e.Item is null || !Plugin.Config.EnableWatchlist)
        {
            return;
        }

        try
        {
            IReadOnlySet<Guid> ids = Stores.Watchlist.LoadIds(e.UserId);
            if (ids.Contains(e.Item.Id))
            {
                Stores.Watchlist.Remove(e.UserId, e.Item.Id.ToString("N"));
            }

            if (e.Item is Episode { SeriesId: var seriesId } && ids.Contains(seriesId) && IsPlayed(e.UserId, seriesId))
            {
                Stores.Watchlist.Remove(e.UserId, seriesId.ToString("N"));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Watch Tools: could not remove a watched item from the watchlist.");
        }
    }

    /// <summary>True if the user has watched the whole show.</summary>
    private bool IsPlayed(Guid userId, Guid seriesId)
    {
        User? user = _userManager.GetUserById(userId);
        if (user is null)
        {
            return false;
        }

        InternalItemsQuery query = new(user)
        {
            ItemIds = [seriesId],
            IncludeItemTypes = [BaseItemKind.Series],
            IsPlayed = true,
            Limit = 1,
            EnableTotalRecordCount = false
        };
        _libraryManager.ConfigureUserAccess(query, user);
        return _libraryManager.GetItemList(query).Count > 0;
    }
}
