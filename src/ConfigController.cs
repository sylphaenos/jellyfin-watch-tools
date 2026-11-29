using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>Tells the web script which features are on. Any signed-in user can read it.</summary>
[ApiController]
[Authorize]
[Route("WatchTools/config")]
public sealed class ConfigController : ControllerBase
{
    [HttpGet]
    public ActionResult Get()
    {
        Response.Headers.CacheControl = "no-cache";
        return new JsonResult(new
        {
            watchlist = Plugin.Config.EnableWatchlist,
            history = Plugin.Config.EnableHistory,
            ratings = Plugin.Config.EnableRatings,
            hidden = Plugin.Config.EnableHidden
        });
    }
}
