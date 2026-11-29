using System.Text.Json;

namespace Jellyfin.Plugin.WatchTools;

/// <summary>
/// One small JSON file per user in the plugin data folder: { "itemId": "value" }.
/// The file name is "{prefix}-{userId}.json". Hidden and Watchlist each use their own prefix (see Stores).
///
/// A user's list is read from disk once, then kept in memory. Only this plugin writes the files,
/// so a change updates both. After a manual file edit, restart Jellyfin.
/// </summary>
public sealed class UserListStore
{
    /// <summary>One user's list. It is never changed: a change makes a new snapshot.</summary>
    private sealed record Snapshot(IReadOnlyDictionary<string, string> Map, IReadOnlySet<Guid> Ids)
    {
        public static readonly Snapshot Empty = new(new Dictionary<string, string>(), new HashSet<Guid>());

        public static Snapshot From(Dictionary<string, string> map)
        {
            HashSet<Guid> ids = new();
            foreach (string key in map.Keys)
            {
                if (Guid.TryParse(key, out Guid id) && id != Guid.Empty)
                {
                    ids.Add(id);
                }
            }

            return new Snapshot(map, ids);
        }
    }

    // Under the lock we only use memory, except for the first read and for writes.
    private readonly object _lock = new();
    private readonly Dictionary<Guid, Snapshot> _cache = new();
    private readonly string _prefix;
    private readonly int _maxEntries;

    public UserListStore(string prefix, int maxEntries)
    {
        _prefix = prefix;
        _maxEntries = maxEntries;
    }

    /// <summary>The path of the user's file. Null while the plugin is not loaded.</summary>
    private string? PathFor(Guid userId)
    {
        Plugin? plugin = Plugin.Instance;
        return plugin is null ? null : Path.Combine(plugin.DataFolderPath, $"{_prefix}-{userId:N}.json");
    }

    // Call inside the lock.
    private Snapshot Get(Guid userId)
    {
        if (_cache.TryGetValue(userId, out Snapshot? cached))
        {
            return cached;
        }

        string? path = PathFor(userId);
        if (path is null)
        {
            return Snapshot.Empty;   // plugin not loaded: nothing is read or kept
        }

        Snapshot snapshot = Snapshot.From(ReadFile(path));
        _cache[userId] = snapshot;
        return snapshot;
    }

    private static Dictionary<string, string> ReadFile(string path)
    {
        if (!File.Exists(path))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))
                   ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            // Keep the broken file so it is not overwritten by the next change.
            try
            {
                File.Move(path, path + ".bad", overwrite: true);
            }
            catch (IOException)
            {
                // ignore
            }

            return new Dictionary<string, string>();
        }
    }

    /// <summary>The user's list. Do not change the result.</summary>
    public IReadOnlyDictionary<string, string> Load(Guid userId)
    {
        lock (_lock)
        {
            return Get(userId).Map;
        }
    }

    /// <summary>The item ids as Guids. Keys that are not a Guid are skipped. Do not change the result.</summary>
    public IReadOnlySet<Guid> LoadIds(Guid userId)
    {
        lock (_lock)
        {
            return Get(userId).Ids;
        }
    }

    // Write a temp file, then replace the real file, so a crash cannot leave half a file.
    // The memory copy changes after the file is written. Call inside the lock.
    private void Save(Guid userId, Dictionary<string, string> map)
    {
        string path = PathFor(userId) ?? throw new InvalidOperationException("Watch Tools is not loaded yet.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(map));
        File.Move(temp, path, overwrite: true);
        _cache[userId] = Snapshot.From(map);
    }

    /// <summary>Adds or changes an item. Returns false if the list is full.</summary>
    public bool Set(Guid userId, string itemId, string value)
    {
        lock (_lock)
        {
            Dictionary<string, string> map = new(Get(userId).Map);
            if (!map.ContainsKey(itemId) && map.Count >= _maxEntries)
            {
                return false;
            }

            map[itemId] = value;
            Save(userId, map);
            return true;
        }
    }

    public void Remove(Guid userId, string itemId) => RemoveMany(userId, [itemId]);

    /// <summary>Removes items and writes the file once, only if something changed.</summary>
    public void RemoveMany(Guid userId, IEnumerable<string> itemIds)
    {
        lock (_lock)
        {
            Dictionary<string, string> map = new(Get(userId).Map);
            bool changed = false;
            foreach (string itemId in itemIds)
            {
                changed |= map.Remove(itemId);
            }

            if (changed)
            {
                Save(userId, map);
            }
        }
    }
}
