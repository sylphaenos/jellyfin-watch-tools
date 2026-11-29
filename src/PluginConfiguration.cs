using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>Admin settings. All features are on by default.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    public bool EnableWatchlist { get; set; } = true;

    public bool EnableHistory { get; set; } = true;

    public bool EnableRatings { get; set; } = true;

    public bool EnableHidden { get; set; } = true;
}
