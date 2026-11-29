using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Serves the HTML fragment that the Plugin Pages plugin loads into its page.
/// The fragment has one empty root element and a small script. The script calls
/// window.watchToolsPages.page (in watchtools.js), which builds the tabs.
/// "watchtools" opens the last tab used. The other names open one tab: watchlist, history, ratings, hidden.
/// </summary>
[ApiController]
[Route("WatchTools/pages")]
public sealed class PagesController : ControllerBase
{
    [HttpGet("{name}")]
    [AllowAnonymous]
    public ActionResult GetPage(string name)
    {
        if (name is not ("watchtools" or "watchlist" or "history" or "ratings" or "hidden"))
        {
            return NotFound();
        }

        // The name goes only into an HTML attribute (encoded). The script has no request text.
        // watchtools.js loads with "defer", so the script waits for it.
        string html = $@"<div class=""wt-page-root"" data-wt-page=""{WebUtility.HtmlEncode(name)}""></div>
<script>
(function () {{
  var tries = 0;
  (function go() {{
    var root = document.querySelector('.wt-page-root:not([data-wt-ready])');
    var api = window.watchToolsPages;
    if (root && api && window.ApiClient) {{
      root.setAttribute('data-wt-ready', '1');
      api.page(root, root.getAttribute('data-wt-page'));
    }} else if (root && ++tries < 100) {{
      setTimeout(go, 100);
    }}
  }})();
}})();
</script>";

        Response.Headers.CacheControl = "no-cache";
        return Content(html, "text/html");
    }
}
