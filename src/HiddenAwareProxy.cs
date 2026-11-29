using System.Reflection;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Wraps one local similar-items provider (for example "Moonfin Recommends").
/// Before the provider runs, the user's hidden item ids are added to the query's ExcludeItemIds.
/// If that is not possible, a warning is logged (once for each kind of problem). The web page then
/// removes the hidden cards, and the row is short.
///
/// This class names no Jellyfin similar-items type. It is a DispatchProxy built at run time from the
/// interface of the real provider, so a changed server API only breaks this feature.
/// </summary>
public class HiddenAwareProxy : DispatchProxy
{
    private readonly HashSet<string> _warned = [];

    private object _inner = null!;
    private ILogger _logger = null!;
    private string _name = string.Empty;

    public static object Wrap(object inner, Type providerInterface, string name, ILogger logger)
    {
        object proxy = Create(providerInterface, typeof(HiddenAwareProxy));
        HiddenAwareProxy self = (HiddenAwareProxy)proxy;
        self._inner = inner;
        self._name = name;
        self._logger = logger;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod is null)
        {
            return null;
        }

        if (args is not null && targetMethod.Name.StartsWith("GetSimilarItems", StringComparison.Ordinal))
        {
            bool foundQuery = false;
            foreach (object? arg in args)
            {
                try
                {
                    foundQuery |= AddHidden(arg);
                }
                catch (Exception ex)
                {
                    // never break recommendations, but log it
                    _logger.LogWarning(ex, "Watch Tools: {Provider}: could not add hidden items to the query. Hidden items may appear in its recommendations.", _name);
                }
            }

            if (!foundQuery)
            {
                WarnOnce("noquery", "Watch Tools: {Provider}: {Method} has no query argument with ExcludeItemIds. Hidden items cannot be excluded from its recommendations.", _name, targetMethod.Name);
            }
        }

        try
        {
            return targetMethod.Invoke(_inner, args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    /// <summary>Adds the user's hidden ids to the query's ExcludeItemIds. Returns false if the argument is not such a query.</summary>
    private bool AddHidden(object? query)
    {
        if (query is null)
        {
            return false;
        }

        Type type = query.GetType();
        PropertyInfo? exclude = type.GetProperty("ExcludeItemIds");
        if (exclude is null)
        {
            return false;
        }

        if (!exclude.CanWrite)
        {
            WarnOnce("readonly", "Watch Tools: {Provider}: ExcludeItemIds on {Type} cannot be set. Hidden items cannot be excluded from its recommendations.", _name, type.FullName);
            return true;
        }

        object? user = type.GetProperty("User")?.GetValue(query);
        if (user?.GetType().GetProperty("Id")?.GetValue(user) is not Guid id)
        {
            // Normal for a call without a user, so log once.
            WarnOnce("nouser", "Watch Tools: {Provider}: the query has no user (User.Id). Hidden items cannot be excluded for that call.", _name);
            return true;
        }

        IReadOnlySet<Guid> hiddenIds = Stores.HiddenIds(id);
        if (hiddenIds.Count == 0)
        {
            return true;
        }

        IEnumerable<Guid> current = exclude.GetValue(query) as IEnumerable<Guid> ?? [];
        List<Guid> all = current.Concat(hiddenIds).Distinct().ToList();
        exclude.SetValue(query, exclude.PropertyType == typeof(Guid[]) ? all.ToArray() : all);

        // Check that the query kept the ids.
        if (exclude.GetValue(query) is not IEnumerable<Guid> after || hiddenIds.Any(h => !after.Contains(h)))
        {
            _logger.LogWarning("Watch Tools: {Provider}: ExcludeItemIds did not keep the {Count} hidden item(s) of user {User}. Hidden items may appear in its recommendations.", _name, hiddenIds.Count, id);
        }

        return true;
    }

    private void WarnOnce(string key, string message, params object?[] args)
    {
        lock (_warned)
        {
            if (!_warned.Add(key))
            {
                return;
            }
        }

        _logger.LogWarning(message, args);
    }
}
