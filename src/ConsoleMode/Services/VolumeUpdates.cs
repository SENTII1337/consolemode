namespace ConsoleMode.Services;

/// <summary>A mute-only request leaves the current volume alone.</summary>
internal readonly record struct VolumeChange(string Endpoint, int? Percent, bool Muted);

/// <summary>Serialize endpoint writes on demand. While a call is blocked, retain only
/// the latest volume and mute state for each device, including a final mute-only press.</summary>
internal sealed class VolumeUpdates(Action<VolumeChange> write)
{
    private readonly object _gate = new();
    private readonly List<VolumeChange> _pending = [];
    private Task<Exception?>? _worker;

    public Task Idle
    {
        get { lock (_gate) return _worker ?? Task.CompletedTask; }
    }

    public Task<Exception?> Schedule(VolumeChange change)
    {
        lock (_gate)
        {
            for (var i = 0; i < _pending.Count; i++)
            {
                var old = _pending[i];
                if (!string.Equals(old.Endpoint, change.Endpoint, StringComparison.OrdinalIgnoreCase)) continue;
                _pending[i] = change with { Percent = change.Percent ?? old.Percent };
                return _worker!;
            }
            _pending.Add(change);
            return _worker ??= Task.Run(Drain);
        }
    }

    private Exception? Drain()
    {
        Exception? error = null;
        while (true)
        {
            VolumeChange next;
            lock (_gate)
            {
                if (_pending.Count == 0) { _worker = null; return error; }
                next = _pending[0];
                _pending.RemoveAt(0);
            }
            try { write(next); }
            catch (Exception ex) { error = ex; }
        }
    }
}
