using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Querying;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// Removes hidden items on the server from /Movies/Recommendations and /HomeScreen/Section/*.
/// Those routes do not use the similar-items providers, so HiddenAwareProxy cannot cover them.
/// /Movies/Recommendations: asks for extra items first, so rows stay full.
/// /HomeScreen/Section/*: fills the row again (see RefillAsync) after removing hidden items.
/// </summary>
public sealed class HiddenResultFilter : IAsyncActionFilter
{
    private const int MaxExtra = 50;

    // The most items one recommendation row can ask for.
    private const int MaxItemLimit = 100;

    // The most extra calls RefillAsync makes.
    private const int MaxRefills = 2;
    private readonly ILogger<HiddenResultFilter> _logger;

    public HiddenResultFilter(ILogger<HiddenResultFilter> logger) => _logger = logger;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        string path = context.HttpContext.Request.Path.Value ?? string.Empty;
        bool recs = path.EndsWith("/Movies/Recommendations", StringComparison.OrdinalIgnoreCase);
        bool hss = path.Contains("/HomeScreen/Section/", StringComparison.OrdinalIgnoreCase);
        if (!recs && !hss)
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

        int limit = 0;
        if (recs && context.ActionArguments.TryGetValue("itemLimit", out object? v) && v is int n)
        {
            // Ask for extra items. This changes the argument for this request only, and the value is capped.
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

    /// <summary>A row of items (Home Screen Sections): removes hidden items, then refills the row. Returns the number removed.</summary>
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

    /// <summary>/Movies/Recommendations: removes hidden items from each category and drops empty ones. Returns the number removed.</summary>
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
    /// Calls the action again and adds items that are not hidden, until the row is full.
    /// Random sections (for example Hidden Gems) return other items each time. Fixed sections return
    /// the same items, so we stop after one extra call. At most <see cref="MaxRefills"/> extra calls.
    /// The action is called directly, so filters do not run again.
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
                    // async action: wait, then read Result
                    await task.ConfigureAwait(false);
                    result = task.GetType().GetProperty("Result")?.GetValue(task);
                }

                // the value is in "Value" (ActionResult<T> and ObjectResult)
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
