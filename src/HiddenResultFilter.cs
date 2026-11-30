using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Removes hidden items on the server from:
/// /Movies/Recommendations, /HomeScreen/Section/*, and Moonfin library and "More like this" requests.
/// </summary>
public sealed class HiddenResultFilter : IAsyncActionFilter
{
    private const int MaxExtra = 50;
    private const int MaxItemLimit = 100;
    private const int MaxRefills = 2;
    private const string MoonfinClientPrefix = "Moonfin";

    // GET /Items and GET /Users/{userId}/Items
    private static readonly HashSet<string> LibraryActions = ["GetItems", "GetItemsByUserIdLegacy"];

    private readonly ILogger<HiddenResultFilter> _logger;

    public HiddenResultFilter(ILogger<HiddenResultFilter> logger) => _logger = logger;

    private static T? Arg<T>(ActionExecutingContext context, string name) =>
        context.ActionArguments.TryGetValue(name, out object? v) && v is T t ? t : default;

    private static bool IsMoonfinClient(ActionExecutingContext context) =>
        (context.HttpContext.User.FindFirst("Jellyfin-Client")?.Value ?? string.Empty)
            .StartsWith(MoonfinClientPrefix, StringComparison.OrdinalIgnoreCase);

    // GET /Moonfin/Items/{id}/Similar
    private static bool IsMoonfinSimilar(ActionExecutingContext context) =>
        context.ActionDescriptor is ControllerActionDescriptor { ControllerName: "Moonfin", ActionName: "GetSimilarItems" };

    // Library browsing only: not a search, not a fetch by id.
    private static bool IsMoonfinLibraryBrowse(ActionExecutingContext context)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor { ControllerName: "Items" } d
            || !LibraryActions.Contains(d.ActionName)
            || !IsMoonfinClient(context))
        {
            return false;
        }

        return Arg<Guid>(context, "parentId") != Guid.Empty
            && Arg<Guid[]>(context, "ids") is not { Length: > 0 }
            && string.IsNullOrEmpty(Arg<string>(context, "searchTerm"));
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        string path = context.HttpContext.Request.Path.Value ?? string.Empty;
        bool recs = path.EndsWith("/Movies/Recommendations", StringComparison.OrdinalIgnoreCase);
        bool hss = path.Contains("/HomeScreen/Section/", StringComparison.OrdinalIgnoreCase);
        bool moonfinSimilar = IsMoonfinSimilar(context);
        bool moonfinLibrary = IsMoonfinLibraryBrowse(context);
        if (!recs && !hss && !moonfinSimilar && !moonfinLibrary)
        {
            await next();
            return;
        }

        Guid user = context.HttpContext.User.GetUserId() ?? Guid.Empty;
        IReadOnlySet<Guid> hidden = user == Guid.Empty ? new HashSet<Guid>() : Stores.HiddenIds(user);
        if (hidden.Count == 0)
        {
            await next();
            return;
        }

        if (moonfinSimilar || moonfinLibrary)
        {
            // The database filters these out, so paging and counts stay correct.
            Guid[] existing = Arg<Guid[]>(context, "excludeItemIds") ?? [];
            context.ActionArguments["excludeItemIds"] = existing.Concat(hidden).Distinct().ToArray();
            _logger.LogInformation("Watch Tools: excluding {Count} hidden item(s) from {Path}.", hidden.Count, path);
            await next();
            return;
        }

        int limit = 0;
        if (recs && context.ActionArguments.TryGetValue("itemLimit", out object? v) && v is int n)
        {
            // Ask for extra items so rows stay full.
            limit = n;
            context.ActionArguments["itemLimit"] = Math.Min(n + Math.Min(hidden.Count, MaxExtra), Math.Max(n, MaxItemLimit));
        }

        ActionExecutedContext done = await next();
        int removed = 0;
        try
        {
            if (done.Result is ObjectResult { Value: QueryResult<BaseItemDto> items } itemsResult)
            {
                removed = await FilterItemsAsync(context, itemsResult, items, hidden, path);
            }
            else if (done.Result is ObjectResult { Value: IEnumerable<RecommendationDto> categories } categoriesResult)
            {
                removed = FilterCategories(categoriesResult, categories, hidden, limit);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Watch Tools: could not remove hidden items from {Path}.", path);
            return;
        }

        if (removed > 0)
        {
            _logger.LogInformation("Watch Tools: removed {Count} hidden item(s) from {Path} for user {User}.", removed, path, user);
        }
    }

    /// <summary>A row of items (Home Screen Sections): removes hidden items, then refills the row.</summary>
    private async Task<int> FilterItemsAsync(ActionExecutingContext context, ObjectResult result, QueryResult<BaseItemDto> items, IReadOnlySet<Guid> hidden, string path)
    {
        List<BaseItemDto> kept = items.Items.Where(i => !hidden.Contains(i.Id)).ToList();
        int removed = items.Items.Count - kept.Count;
        if (removed == 0)
        {
            return 0;
        }

        int target = items.Items.Count;
        await RefillAsync(context, kept, hidden, target);
        result.Value = new QueryResult<BaseItemDto>(kept)
        {
            StartIndex = items.StartIndex,
            TotalRecordCount = Math.Max(items.TotalRecordCount - removed, kept.Count)
        };
        _logger.LogInformation("Watch Tools: {Path} now has {Count} of {Target} item(s) after refill.", path, kept.Count, target);
        return removed;
    }

    /// <summary>/Movies/Recommendations: removes hidden items from each category and drops empty ones.</summary>
    private static int FilterCategories(ObjectResult result, IEnumerable<RecommendationDto> categories, IReadOnlySet<Guid> hidden, int limit)
    {
        int removed = 0;
        List<RecommendationDto> list = [];
        foreach (RecommendationDto category in categories)
        {
            BaseItemDto[] all = category.Items.ToArray();
            BaseItemDto[] kept = all.Where(i => !hidden.Contains(i.Id)).ToArray();
            removed += all.Length - kept.Length;
            category.Items = limit > 0 ? kept.Take(limit).ToArray() : kept;
            if (category.Items.Count > 0)
            {
                list.Add(category);
            }
        }

        result.Value = list;
        return removed;
    }

    /// <summary>
    /// Calls the action again (filters do not rerun) and adds non-hidden items until the row is full.
    /// Stops when a call returns no new items.
    /// </summary>
    private async Task RefillAsync(ActionExecutingContext context, List<BaseItemDto> kept, IReadOnlySet<Guid> hidden, int target)
    {
        try
        {
            if (context.ActionDescriptor is not ControllerActionDescriptor d)
            {
                return;
            }

            object controller = context.Controller;
            object?[] args = d.MethodInfo.GetParameters()
                .Select(p => context.ActionArguments.TryGetValue(p.Name ?? string.Empty, out object? a) ? a : null)
                .ToArray();
            HashSet<Guid> keptIds = kept.Select(k => k.Id).ToHashSet();
            for (int i = 0; i < MaxRefills && kept.Count < target; i++)
            {
                object? result = d.MethodInfo.Invoke(controller, args);
                if (result is Task task)
                {
                    await task.ConfigureAwait(false);
                    result = task.GetType().GetProperty("Result")?.GetValue(task);
                }

                object? value = result?.GetType().GetProperty("Value")?.GetValue(result);
                if (value is not QueryResult<BaseItemDto> more)
                {
                    return;
                }

                int before = kept.Count;
                foreach (BaseItemDto item in more.Items)
                {
                    if (kept.Count < target && !hidden.Contains(item.Id) && keptIds.Add(item.Id))
                    {
                        kept.Add(item);
                    }
                }

                if (kept.Count == before)
                {
                    return;   // same items again: stop
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Watch Tools: could not refill the row.");
        }
    }
}
