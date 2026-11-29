using System.Collections;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// When the server has started, wraps every local similar-items provider so that hidden items are excluded.
/// It uses reflection and type names only, so a changed server API cannot stop the plugin from loading.
/// On any problem it logs a warning and does nothing.
/// </summary>
public sealed class SimilarItemsHook : BackgroundService
{
    private const string ManagerType = "MediaBrowser.Controller.Library.ISimilarItemsManager, MediaBrowser.Controller";
    private const string ProviderInterfaceName = "ISimilarItemsProvider";
    private const string LocalInterfaceName = "ILocalSimilarItemsProvider";
    private const string BatchInterfaceName = "IBatchLocalSimilarItemsProvider";
    private const BindingFlags AllInstanceFields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

    private readonly IServiceProvider _services;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<SimilarItemsHook> _logger;

    public SimilarItemsHook(IServiceProvider services, IHostApplicationLifetime lifetime, ILogger<SimilarItemsHook> logger)
    {
        _services = services;
        _lifetime = lifetime;
        _logger = logger;
    }

    private static bool HasInterface(object provider, string name) =>
        provider.GetType().GetInterfaces().Any(x => x.Name == name);

    private static string NameOf(object provider) =>
        provider.GetType().GetProperty("Name")?.GetValue(provider) as string ?? provider.GetType().Name;

    /// <summary>All fields of the object, including private and inherited ones.</summary>
    private static IEnumerable<FieldInfo> FieldsOf(object obj)
    {
        for (Type? t = obj.GetType(); t is not null; t = t.BaseType)
        {
            foreach (FieldInfo field in t.GetFields(AllInstanceFields))
            {
                yield return field;
            }
        }
    }

    /// <summary>The manager's list of providers.</summary>
    private static IList? FindProviderList(object manager)
    {
        foreach (FieldInfo field in FieldsOf(manager))
        {
            if (field.GetValue(manager) is not IList list)
            {
                continue;
            }

            if (list.Cast<object?>().Any(item => item is not null && HasInterface(item, ProviderInterfaceName)))
            {
                return list;
            }
        }

        return null;
    }

    /// <summary>The name of another manager field that also holds the provider, or null.</summary>
    private static string? FindStrayReference(object manager, object original, IList wrappedList)
    {
        foreach (FieldInfo field in FieldsOf(manager))
        {
            object? value = field.GetValue(manager);
            if (value is null || ReferenceEquals(value, wrappedList))
            {
                continue;
            }

            if (ReferenceEquals(value, original))
            {
                return field.Name;
            }

            IEnumerable? entries = value switch
            {
                IDictionary dictionary => dictionary.Values,
                IList list => list,
                _ => null
            };
            if (entries is not null && entries.Cast<object?>().Any(x => ReferenceEquals(x, original)))
            {
                return field.Name;
            }
        }

        return null;
    }

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        await Task.Yield();   // do not block server start

        try
        {
            // Other plugins add their providers while they start, so wait until the server has started.
            TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            using (_lifetime.ApplicationStarted.Register(() => started.TrySetResult()))
            using (token.Register(() => started.TrySetCanceled(token)))
            {
                await started.Task.ConfigureAwait(false);
            }

            Type? managerType = Type.GetType(ManagerType);
            object? manager = managerType is null ? null : _services.GetService(managerType);
            if (manager is null)
            {
                _logger.LogWarning("Watch Tools: similar-items manager not found. Hidden items will not be excluded from recommendations.");
                return;
            }

            IList? providers = FindProviderList(manager);
            if (providers is null)
            {
                _logger.LogWarning("Watch Tools: cannot find the similar-items provider list on {Type}. Hidden items will not be excluded from recommendations.", manager.GetType().FullName);
                return;
            }

            List<string> names = [];
            for (int i = 0; i < providers.Count; i++)
            {
                object? p = providers[i];
                if (p is null || p is HiddenAwareProxy || !HasInterface(p, LocalInterfaceName))
                {
                    continue;
                }

                string name = NameOf(p);

                // A proxy would hide the batch interface and break /Movies/Recommendations.
                // HiddenResultFilter covers that route.
                if (HasInterface(p, BatchInterfaceName))
                {
                    _logger.LogInformation("Watch Tools: not wrapping batch provider {Name}.", name);
                    continue;
                }

                try
                {
                    Type iface = p.GetType().GetInterfaces().First(x => x.Name == LocalInterfaceName);
                    providers[i] = HiddenAwareProxy.Wrap(p, iface, name, _logger);
                    names.Add(name);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Watch Tools: could not wrap provider {Name}. Hidden items will not be excluded from its recommendations.", name);
                    continue;
                }

                // The manager may hold the provider in a second place, where the wrapped one is not used.
                string? stray = FindStrayReference(manager, p, providers);
                if (stray is not null)
                {
                    _logger.LogWarning("Watch Tools: provider {Name} is also stored in the manager field '{Field}' and was not wrapped there. Hidden items may still appear in its recommendations.", name, stray);
                }
            }

            _logger.LogInformation("Watch Tools: hidden items are now excluded by {Count} similar-items provider(s): {Names}", names.Count, string.Join(", ", names));
        }
        catch (OperationCanceledException)
        {
            // server is stopping
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Watch Tools: could not wrap the similar-items providers.");
        }
    }
}
