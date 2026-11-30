using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>What to call in another plugin, and what to send it.</summary>
public sealed record RegistrarSpec(
    Func<string, bool> IsTargetAssembly,
    string InterfaceType,
    string MethodName,
    object Payload,
    string NotFoundMessage,
    string ErrorMessage,
    string SuccessMessage);

/// <summary>
/// Registers this plugin in File Transformation, Plugin Pages and Home Screen Sections.
/// They are separate plugins, so we call their "PluginInterface" with reflection.
/// They may start later than this plugin, so we retry for about a minute.
/// </summary>
public sealed class PluginRegistrar : BackgroundService
{
    private readonly ILogger<PluginRegistrar> _logger;
    private readonly RegistrarSpec _spec;

    public PluginRegistrar(ILogger<PluginRegistrar> logger, RegistrarSpec spec)
    {
        _logger = logger;
        _spec = spec;
    }

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        await Task.Yield();   // do not block server start

        Exception? last = null;
        for (int attempt = 0; attempt < 30 && !token.IsCancellationRequested; attempt++)
        {
            try
            {
                if (Register())
                {
                    _logger.LogInformation("{Message}", _spec.SuccessMessage);
                    return;
                }
            }
            catch (Exception ex)
            {
                last = ex;
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        if (last is not null)
        {
            _logger.LogError(last, "{Message}", _spec.ErrorMessage);
        }
        else
        {
            _logger.LogWarning("{Message}", _spec.NotFoundMessage);
        }
    }

    /// <returns>false when the other plugin is not loaded (yet).</returns>
    private bool Register()
    {
        Assembly? other = AssemblyLoadContext.All
            .SelectMany(x => x.Assemblies)
            .FirstOrDefault(x => x.FullName is not null && _spec.IsTargetAssembly(x.FullName));

        MethodInfo? method = other?.GetType(_spec.InterfaceType)?.GetMethod(_spec.MethodName);
        if (method is null)
        {
            return false;
        }

        // The method takes the other plugin's JSON type (JObject). Build it with that type's Parse method.
        Type paramType = method.GetParameters()[0].ParameterType;
        MethodInfo? parse = paramType.GetMethod("Parse", new[] { typeof(string) });

        string json = JsonSerializer.Serialize(_spec.Payload);
        object? arg = parse is not null
            ? parse.Invoke(null, new object[] { json })
            : JsonSerializer.Deserialize(json, paramType);

        method.Invoke(null, new[] { arg });
        return true;
    }
}

/// <summary>The data for each registration.</summary>
public static class Registrations
{
    /// <summary>Stable id. Home Screen Sections keeps user settings under it.</summary>
    private const string SectionId = "b7c4e2a1-5d38-4f60-9e11-8a6f3c2d4b57";

    /// <summary>Asks File Transformation to run <see cref="Transform.IndexHtml"/> on index.html.</summary>
    public static readonly RegistrarSpec FileTransformation = new(
        IsTargetAssembly: name => name.StartsWith("Jellyfin.Plugin.FileTransformation", StringComparison.Ordinal),
        InterfaceType: "Jellyfin.Plugin.FileTransformation.PluginInterface",
        MethodName: "RegisterTransformation",
        Payload: new
        {
            id = Plugin.PluginId.ToString(),
            fileNamePattern = "index.html",
            callbackAssembly = typeof(Transform).Assembly.FullName,
            callbackClass = typeof(Transform).FullName,
            callbackMethod = nameof(Transform.IndexHtml)
        },
        NotFoundMessage: "Watch Tools: File Transformation plugin not found. Install it and restart Jellyfin.",
        ErrorMessage: "Watch Tools: could not register with File Transformation",
        SuccessMessage: "Watch Tools: registered index.html transformation");

    /// <summary>Adds the Watch Tools page (one page with tabs, made by watchtools.js) to Plugin Pages.</summary>
    public static readonly RegistrarSpec PluginPages = new(
        IsTargetAssembly: name => name.StartsWith("Jellyfin.Plugin.PluginPages", StringComparison.Ordinal),
        InterfaceType: "Jellyfin.Plugin.PluginPages.PluginInterface",
        MethodName: "RegisterPage",
        Payload: new
        {
            id = "WatchTools.Page",
            url = "/WatchTools/pages/watchtools",
            displayText = "Watch Tools",
            icon = "local_play"
        },
        NotFoundMessage: "Watch Tools: Plugin Pages plugin not found. Install it and restart Jellyfin to get the Watch Tools page.",
        ErrorMessage: "Watch Tools: could not register pages with Plugin Pages",
        SuccessMessage: "Watch Tools: registered the page with Plugin Pages");

    /// <summary>Adds the watchlist as a Home Screen Sections row.</summary>
    public static readonly RegistrarSpec HomeScreenSections = new(
        IsTargetAssembly: name => name.StartsWith("Jellyfin.Plugin.HomeScreenSections", StringComparison.Ordinal),
        InterfaceType: "Jellyfin.Plugin.HomeScreenSections.PluginInterface",
        MethodName: "RegisterSection",
        Payload: new
        {
            id = SectionId,
            displayText = "Watchlist",
            limit = 1,
            route = "/WatchTools/pages/watchlist",
            additionalData = string.Empty,
            resultsAssembly = typeof(WatchlistSectionHandler).Assembly.FullName,
            resultsClass = typeof(WatchlistSectionHandler).FullName,
            resultsMethod = nameof(WatchlistSectionHandler.GetResults)
        },
        NotFoundMessage: "Watch Tools: Home Screen Sections not found. Install it and restart Jellyfin to get the watchlist Home Screen Section.",
        ErrorMessage: "Watch Tools: could not register the watchlist Home Screen Section",
        SuccessMessage: "Watch Tools: registered the watchlist section with Home Screen Sections");
}
