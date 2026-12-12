namespace ConsoleMode.Native;

/// <summary>Metadata queried without requesting input access.</summary>
internal sealed record HidInfo(string Path, ushort VendorId, ushort ProductId, ushort UsagePage, ushort Usage, int InputReportLength)
{
    public bool IsGameController => UsagePage == 0x01 && Usage is 0x04 or 0x05;
}

/// <summary>Share a short-lived inventory between the Sony, Home and battery readers.
/// Never cache open handles or button state. Device events invalidate even an in-flight scan.</summary>
internal sealed class HidInventory(Func<IEnumerable<string>> enumerate, Func<string, HidInfo?> query, Func<long> ticks)
{
    private readonly object _gate = new();
    private Dictionary<string, HidInfo> _known = new(StringComparer.OrdinalIgnoreCase);
    private HidInfo[] _snapshot = [];
    private int _version;
    private int _loadedVersion = -1;
    private long _lastScan, _lastFull;

    public void Invalidate() => Interlocked.Increment(ref _version);

    public IReadOnlyList<HidInfo> Read()
    {
        lock (_gate)
        {
            var version = Volatile.Read(ref _version);
            var now = ticks();
            if (version == _loadedVersion && now - _lastScan < 2000) return _snapshot;
            // Keep the 3 s discovery loops. Even without notifications, removed paths
            // disappear on the next scan and replaced descriptors are eventually refreshed.
            var full = version != _loadedVersion || now - _lastFull >= 60000;
            var next = new Dictionary<string, HidInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in enumerate())
            {
                if (next.ContainsKey(path)) continue;
                var info = !full && _known.TryGetValue(path, out var saved) ? saved : query(path);
                if (info is not null) next.Add(path, info);
            }
            _known = next;
            _snapshot = [.. next.Values];
            _loadedVersion = version;
            _lastScan = now;
            if (full) _lastFull = now;
            return _snapshot;
        }
    }
}
