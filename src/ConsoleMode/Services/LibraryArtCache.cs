namespace ConsoleMode.Services;

/// <summary>UI thread only. Keep at most two pages for a single Steam inventory,
/// including missing covers. A rescan or leaving the library releases all entries.</summary>
internal sealed class LibraryArtCache<T>(int capacity) where T : class
{
    private readonly List<(int AppId, T? Art)> _items = new(capacity);
    internal int Count => _items.Count;

    internal bool TryGet(int appId, out T? art)
    {
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            var entry = _items[i];
            if (entry.AppId != appId) continue;
            _items.RemoveAt(i);
            _items.Add(entry);
            art = entry.Art;
            return true;
        }
        art = null;
        return false;
    }

    internal void Remember(int appId, T? art)
    {
        if (appId <= 0 || capacity == 0) return;
        for (var i = _items.Count - 1; i >= 0; i--)
            if (_items[i].AppId == appId) { _items.RemoveAt(i); break; }
        if (_items.Count == capacity) _items.RemoveAt(0);
        _items.Add((appId, art));
    }

    internal void Clear() => _items.Clear();
}
