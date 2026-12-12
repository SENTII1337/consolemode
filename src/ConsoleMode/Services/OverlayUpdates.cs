namespace ConsoleMode.Services;

/// <summary>Reserve each change in UI order. Only the current request can write.
/// Queuing or superseding a request never waits for a native slot operation.</summary>
internal sealed class OverlayUpdates
{
    private readonly object _requests = new();
    private readonly object _slot = new();
    private bool _active;
    private long _generation;

    public long Begin()
    {
        lock (_requests)
        {
            _active = true;
            return Advance();
        }
    }

    public long? Request()
    {
        lock (_requests) return _active ? Advance() : null;
    }

    private long Advance()
    {
        Monitor.PulseAll(_requests);
        return ++_generation;
    }

    public bool Current(long generation)
    {
        lock (_requests) return _active && _generation == generation;
    }

    /// <summary>Wake the sampler and Afterburner watcher immediately on change or stop.</summary>
    public bool Wait(long generation, int milliseconds)
    {
        lock (_requests)
        {
            if (!_active || _generation != generation) return false;
            Monitor.Wait(_requests, milliseconds);
            return _active && _generation == generation;
        }
    }

    public bool Write(long generation, Func<bool> write)
    {
        lock (_slot) return Current(generation) && write();
    }

    public void Stop(Action clear)
    {
        long stopped;
        lock (_requests)
        {
            _active = false;
            stopped = Advance();
        }
        // Clear after the last in-flight write, even if a reader was blocked in RTSS.
        lock (_slot)
        {
            lock (_requests)
                if (stopped != _generation) return;
            clear();
        }
    }
}
