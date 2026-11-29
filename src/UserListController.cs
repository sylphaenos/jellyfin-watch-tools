using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Shared code of the Hidden and Watchlist endpoints. A user can only read and change their own list.
/// An item can only be added if it exists, has an allowed type, and the user can see it.
/// </summary>
[ApiController]
[Authorize]
public abstract class UserListController : ControllerBase
{
    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;

    protected UserListController(ILibraryManager libraryManager, IUserManager userManager)
    {
        _libraryManager = libraryManager;
        _userManager = userManager;
    }

    protected abstract UserListStore Store { get; }

    /// <summary>The item types this list accepts.</summary>
    protected abstract BaseItemKind[] Kinds { get; }

    [HttpGet]
    public ActionResult<Dictionary<string, string>> GetAll()
    {
        Guid? user = User.GetUserId();
        if (user is null)
        {
            return Unauthorized();
        }

        // Copy: the store shares its dictionary.
        return new Dictionary<string, string>(Store.Load(user.Value));
    }

    /// <summary>Does not check the item: it may be gone from the library, and the user must be able to remove it.</summary>
    [HttpDelete("{itemId}")]
    public ActionResult Remove(string itemId)
    {
        ActionResult? error = Resolve(itemId, out Guid user, out Guid item);
        if (error is not null)
        {
            return error;
        }

        Store.Remove(user, item.ToString("N"));
        return NoContent();
    }

    /// <summary>Saves an item. Used by the POST action of each list.</summary>
    protected ActionResult Save(string itemId, string value)
    {
        ActionResult? error = Resolve(itemId, out Guid user, out Guid item);
        if (error is not null)
        {
            return error;
        }

        if (!CanSee(user, item))
        {
            return NotFound();
        }

        // 409: the list is full.
        return Store.Set(user, item.ToString("N"), value) ? NoContent() : Conflict();
    }

    /// <summary>Gets the user and the item id. Returns an error result if either is bad, else null.</summary>
    private ActionResult? Resolve(string itemId, out Guid user, out Guid item)
    {
        user = Guid.Empty;

        Guid? userId = User.GetUserId();
        if (userId is null)
        {
            item = Guid.Empty;
            return Unauthorized();
        }

        if (!Guid.TryParse(itemId, out item) || item == Guid.Empty)
        {
            return BadRequest();
        }

        user = userId.Value;
        return null;
    }

    /// <summary>True if the item exists, has an allowed type, and the user can see it.</summary>
    private bool CanSee(Guid userId, Guid itemId)
    {
        User? user = _userManager.GetUserById(userId);
        if (user is null)
        {
            return false;
        }

        InternalItemsQuery query = new(user)
        {
            ItemIds = [itemId],
            Recursive = true,
            IncludeItemTypes = Kinds,
            Limit = 1,
            EnableTotalRecordCount = false
        };

        // Applies the user's library access.
        _libraryManager.ConfigureUserAccess(query, user);
        return _libraryManager.GetItemList(query).Count > 0;
    }
}
