using System.Text.Json;

namespace ConsoleMode.Services;

public readonly record struct CachedDisplayMode(int Width, int Height, int Frequency);

/// <summary>Optional persistent cache. Readers load once; batch scopes coalesce atomic writes.</summary>
public sealed class DisplayModeCacheStore(string path, Func<string, string?> read, Action<string, string> write,
    Action<Exception>? failed = null)
{
    private readonly object _gate = new();
    private Dictionary<string, List<CachedDisplayMode>>? _values;
    private int _batches;
    private bool _dirty;
    private bool _invalidatePending;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public IReadOnlyList<CachedDisplayMode> Get(string name)
    {
        lock (_gate) return Values().GetValueOrDefault(name) ?? [];
    }

    public void Update(string name, IEnumerable<CachedDisplayMode> modes)
    {
        lock (_gate)
        {
            var incoming = modes.Distinct().OrderBy(m => m.Width).ThenBy(m => m.Height).ThenBy(m => m.Frequency).ToList();
            var values = Values();
            if (values.TryGetValue(name, out var old) && old.ToHashSet().SetEquals(incoming)) return;
            values[name] = incoming;
            _dirty = true;
            if (_batches == 0) Flush();
        }
    }

    public IDisposable BeginBatch()
    {
        lock (_gate) _batches++;
        return new Batch(this);
    }

    public void Invalidate()
    {
        lock (_gate)
        {
            if (_batches > 0) { _invalidatePending = true; return; }
            Flush();
            if (!_dirty) _values = null;
        }
    }

    private Dictionary<string, List<CachedDisplayMode>> Values()
    {
        if (_values is not null) return _values;
        _values = new(StringComparer.OrdinalIgnoreCase);
        try
        {
            var text = read(path);
            if (text is null) return _values;
            var loaded = JsonSerializer.Deserialize<Dictionary<string, List<CachedDisplayMode>?>>(text, Options);
            if (loaded is not null)
                foreach (var (name, modes) in loaded)
                    if (modes is not null)
                        _values[name] = modes.Where(m => m.Width > 0 && m.Height > 0).Distinct().ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            failed?.Invoke(ex);
        }
        return _values;
    }

    private void Flush()
    {
        if (!_dirty || _values is null) return;
        try
        {
            write(path, JsonSerializer.Serialize(_values.OrderBy(k => k.Key).ToDictionary(k => k.Key, k => k.Value), Options));
            _dirty = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            failed?.Invoke(ex);
        }
    }

    private sealed class Batch(DisplayModeCacheStore owner) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            lock (owner._gate)
            {
                if (_disposed) return;
                _disposed = true;
                if (--owner._batches == 0)
                {
                    owner.Flush();
                    if (owner._invalidatePending && !owner._dirty) owner._values = null;
                    owner._invalidatePending = false;
                }
            }
        }
    }
}
