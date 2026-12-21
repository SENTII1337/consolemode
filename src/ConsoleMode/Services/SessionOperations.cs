namespace ConsoleMode.Services;

/// <summary>UI requests wait asynchronously for an in-flight session tick. Ticks never
/// queue behind a UI request. All callers asking to restore wait for the same operation.</summary>
internal sealed class SessionOperations
{
    private readonly object _requests = new();
    private readonly SemaphoreSlim _engine = new(1, 1);
    private Task? _restore;
    private Task? _displayRetry;
    private bool _actionPending;
    private CancellationTokenSource? _start;

    public bool Busy
    {
        get { lock (_requests) return _actionPending || _restore is { IsCompleted: false }; }
    }

    public Task RunAsync(Func<Task> action) => RunCoreAsync(action, null);

    // Only the forward part of a start can be interrupted. Never cancel a
    // restore or a write already in progress, even on a second stop request.
    public async Task StartAsync(Func<CancellationToken, Task> action)
    {
        using var start = new CancellationTokenSource();
        try { await RunCoreAsync(() => action(start.Token), start); }
        catch (OperationCanceledException) when (start.IsCancellationRequested) { }
    }

    private async Task RunCoreAsync(Func<Task> action, CancellationTokenSource? start)
    {
        lock (_requests)
        {
            if (_actionPending || _restore is { IsCompleted: false }) return;
            _actionPending = true;
            _start = start;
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
            lock (_requests)
            {
                _actionPending = false;
                _start = null;
            }
            _engine.Release();
        }
    }

    // A controller shortcut arriving while Home rechecks an empty list must
    // wait for the same result before deciding whether there is a game screen.
    public Task RetryDisplaysAsync(Func<Task> retry)
    {
        lock (_requests)
        {
            if (_displayRetry is { IsCompleted: false }) return _displayRetry;
            return _displayRetry = RunAsync(async () =>
            {
                // Publish the shared task before invoking UI or display code.
                await Task.Yield();
                await retry();
            });
        }
    }

    public void Suspend()
    {
        lock (_requests) if (_start is { } start) _ = start.CancelAsync();
    }

    public Task RestoreAsync(Func<Task> restore)
    {
        lock (_requests)
        {
            if (_restore is { IsCompleted: false }) return _restore;
            _restore = RestoreCoreAsync(restore);
            // Mark the token immediately without invoking callbacks inside the lock.
            if (_start is { } start) _ = start.CancelAsync();
            return _restore;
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
