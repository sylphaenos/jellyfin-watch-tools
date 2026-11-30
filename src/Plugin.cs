using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.WatchTools;

public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    // Same as "guid" in meta.json and pluginId in configPage.html.
    public static readonly Guid PluginId = Guid.Parse("6f1c2b7e-3a54-4d0e-9b6a-5c8e1d2f4a90");

    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    /// <summary>The current settings. The defaults (all on) if the plugin is not loaded.</summary>
    public static PluginConfiguration Config => Instance?.Configuration ?? new PluginConfiguration();

    public override string Name => "Watch Tools";

    public override Guid Id => PluginId;

    public override string Description =>
        "Watchlist, Watch History, My Ratings, and Hidden list. Needs the plugins File Transformation and Plugin Pages.";

    /// <summary>The settings page, with a link in the Dashboard sidebar.</summary>
    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = "WatchToolsSettings",
            DisplayName = "Watch Tools",
            EnableInMainMenu = true,
            MenuSection = "server",
            EmbeddedResourcePath = $"{GetType().Namespace}.Web.configPage.html"
        };
    }
}
