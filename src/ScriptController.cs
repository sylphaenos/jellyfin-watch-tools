using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Jellyfin.Plugin.WatchTools;

[ApiController]
[Route("WatchTools")]
public sealed class ScriptController : ControllerBase
{
    // Changes with every build, so the ETag changes when the script does.
    private static readonly EntityTagHeaderValue ETag = new(
        $"\"{Assembly.GetExecutingAssembly().ManifestModule.ModuleVersionId:N}\"");

    /// <summary>
    /// Serves the embedded web script. Public, because it loads before login.
    /// With "no-cache" and an ETag, the browser gets a short 304 answer if nothing changed.
    /// </summary>
    [HttpGet("script.js")]
    [AllowAnonymous]
    public ActionResult GetScript()
    {
        Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Jellyfin.Plugin.WatchTools.Web.watchtools.js");
        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-cache";
        return File(stream, "application/javascript", lastModified: null, entityTag: ETag);
    }
}
