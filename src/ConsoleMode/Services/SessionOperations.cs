namespace ConsoleMode.Services;

/// <summary>UI requests wait asynchronously for an in-flight session tick. Ticks never
/// queue behind a UI request. All callers asking to restore wait for the same operation.</summary>
internal sealed class SessionOperations
{
    private readonly object _requests = new();
    private readonly SemaphoreSlim _engine = new(1, 1);
    private Task? _restore;
    private bool _actionPending;

    public bool Busy
    {
        get { lock (_requests) return _actionPending || _restore is { IsCompleted: false }; }
    }

    public async Task RunAsync(Func<Task> action)
    {
        lock (_requests)
        {
            if (_actionPending || _restore is { IsCompleted: false }) return;
            _actionPending = true;
        }

        await _engine.WaitAsync();
        try
        {
            // A stop queued during a long tick supersedes a now stale menu action.
            lock (_requests)
                if (_restore is { IsCompleted: false }) return;
            await action();
        }
        finally
        {
            lock (_requests) _actionPending = false;
            _engine.Release();
        }
    }

    public Task RestoreAsync(Func<Task> restore)
    {
        lock (_requests)
        {
            if (_restore is { IsCompleted: false }) return _restore;
            return _restore = RestoreCoreAsync(restore);
        }
    }

    private async Task RestoreCoreAsync(Func<Task> restore)
    {
        // Publish the shared task before invoking UI code that may itself request a stop.
        await Task.Yield();
        await _engine.WaitAsync();
        try { await restore(); }
        finally { _engine.Release(); }
    }

    public string? TryTick(Func<string> tick)
    {
        if (Busy || !_engine.Wait(0)) return null;
        try { return Busy ? null : tick(); }
        finally { _engine.Release(); }
    }
}
