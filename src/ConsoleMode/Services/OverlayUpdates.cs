namespace ConsoleMode.Services;

/// <summary>Reserve each change in UI order. Only the current request can write.
/// Queuing or superseding a request never waits for a native slot operation.</summary>
internal sealed class OverlayUpdates
{
    private readonly object _requests = new();
    private readonly object _slot = new();
    private bool _active;
    private long _generation;
    private TaskCompletionSource? _changed;

    // Reserve the first slot synchronously, before a menu change or a failed
    // launcher can retire it. Discovering RTSS and its shared memory can take seconds.
    public Task BeginAsync(bool applyNow, FpsOverlayLayout? layout, Func<long, FpsOverlayLayout?, Task> apply)
    {
        var generation = Begin();
        if (!applyNow) return Task.CompletedTask;
        var snapshot = layout?.Snapshot();
        return Task.Run(() => Current(generation) ? apply(generation, snapshot) : Task.CompletedTask);
    }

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
        _changed?.TrySetResult();
        _changed = null;
        return ++_generation;
    }

    public bool Current(long generation)
    {
        lock (_requests) return _active && _generation == generation;
    }

    /// <summary>Style changes and startup retries do not need a dedicated waiting thread.</summary>
    public async Task<bool> WaitAsync(long generation, int milliseconds)
    {
        Task changed;
        lock (_requests)
        {
            if (!_active || _generation != generation) return false;
            _changed ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
            changed = _changed.Task;
        }
        await Task.WhenAny(changed, Task.Delay(milliseconds)).ConfigureAwait(false);
        return Current(generation);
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
