using System.Reflection;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>The JSON File Transformation sends us: { "contents": "..." }.</summary>
public class PatchRequestPayload
{
    [JsonPropertyName("contents")]
    public string? Contents { get; set; }
}

public static class Transform
{
    private const string Marker = "WatchTools/script.js";

    /// <summary>Adds one script tag to index.html.</summary>
    public static string IndexHtml(PatchRequestPayload payload)
    {
        string html = payload.Contents ?? string.Empty;
        if (html.Contains(Marker, StringComparison.Ordinal))
        {
            return html;
        }

        // Relative path: index.html is in /web/, so ".." is the server root. This also works under a base URL.
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1";
        string tag = $"<script defer src=\"../{Marker}?v={version}\"></script>";
        return html.Replace("</body>", tag + "</body>", StringComparison.OrdinalIgnoreCase);
    }
}
