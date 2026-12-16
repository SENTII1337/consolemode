using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SessionOperationsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    [Fact]
    public async Task Stop_cancels_the_wake_before_launch_and_waits_for_cleanup_once()
    {
        var operations = new SessionOperations();
        var inWake = Signal();
        var cleanup = Signal();
        var release = Signal();
        var events = new List<string>();
        var start = operations.StartAsync(async token =>
        {
            inWake.SetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, token);
                events.Add("launched");
            }
            finally
            {
                cleanup.SetResult();
                await release.Task.WaitAsync(Limit);
                events.Add("cleanup");
            }
        });
        await inWake.Task.WaitAsync(Limit);
        var stop = operations.RestoreAsync(() => { events.Add("restore"); return Task.CompletedTask; });
        await cleanup.Task.WaitAsync(Limit);
        Assert.Same(stop, operations.RestoreAsync(() => throw new InvalidOperationException()));
        Assert.False(stop.IsCompleted);
        await operations.StartAsync(_ => throw new InvalidOperationException());
        release.SetResult();
        await Task.WhenAll(start, stop).WaitAsync(Limit);
        await operations.StartAsync(token =>
        {
            Assert.False(token.IsCancellationRequested);
            events.Add("next");
            return Task.CompletedTask;
        });
        Assert.Equal(["cleanup", "restore", "next"], events);
    }

    [Fact]
    public async Task Independent_cancellation_is_not_confused_with_a_restore_request()
    {
        var operations = new SessionOperations();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            operations.StartAsync(_ => throw new OperationCanceledException()));
        Assert.False(operations.Busy);
    }

    [Fact]
    public async Task Shortcut_and_home_share_one_display_retry_and_can_start_after_it()
    {
        var operations = new SessionOperations();
        var entered = Signal();
        var finish = Signal();
        var events = new List<string>();
        var home = operations.RetryDisplaysAsync(async () =>
        {
            events.Add("read");
            entered.SetResult();
            await finish.Task.WaitAsync(Limit);
            events.Add("screens");
        });
        await entered.Task.WaitAsync(Limit);
        var shortcut = operations.RetryDisplaysAsync(() => throw new InvalidOperationException());
        Assert.Same(home, shortcut);
        Assert.True(operations.Busy);
        Assert.Null(operations.TryTick(() => "should not overlap the display read"));
        finish.SetResult();
        await shortcut.WaitAsync(Limit);
        await operations.RunAsync(() => { events.Add("start"); return Task.CompletedTask; });
        Assert.Equal(["read", "screens", "start"], events);
        Assert.False(operations.Busy);
    }

    [Fact]
    public async Task A_failed_display_retry_can_be_requested_again_without_background_polling()
    {
        var operations = new SessionOperations();
        var reads = 0;
        await Assert.ThrowsAsync<IOException>(() => operations.RetryDisplaysAsync(() => { reads++; throw new IOException(); }));
        Assert.False(operations.Busy);
        Assert.Equal(1, reads);
        await operations.RetryDisplaysAsync(() => { reads++; return Task.CompletedTask; }).WaitAsync(Limit);
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task Display_retries_never_interrupt_an_active_operation_or_a_pending_restore()
    {
        var operations = new SessionOperations();
        var finish = Signal();
        var running = operations.RunAsync(() => finish.Task.WaitAsync(Limit));
        await operations.RetryDisplaysAsync(() => throw new InvalidOperationException()).WaitAsync(Limit);
        var restoring = operations.RestoreAsync(() => Task.CompletedTask);
        await operations.RetryDisplaysAsync(() => throw new InvalidOperationException()).WaitAsync(Limit);
        finish.SetResult();
        await Task.WhenAll(running, restoring).WaitAsync(Limit);
        Assert.False(operations.Busy);
    }

    [Fact]
    public async Task Tray_exit_waits_for_the_restore_already_started_by_a_shortcut()
    {
        var operations = new SessionOperations();
        var entered = Signal();
        var finished = Signal();
        var count = 0;
        var first = operations.RestoreAsync(async () =>
        {
            count++;
            entered.SetResult();
            await finished.Task.WaitAsync(Limit);
        });
        await entered.Task.WaitAsync(Limit);
        var second = operations.RestoreAsync(() => { count++; return Task.CompletedTask; });
        Assert.Same(first, second);
        Assert.True(operations.Busy);
        Assert.False(second.IsCompleted);
        Assert.Null(operations.TryTick(() => "should not run"));
        await operations.RunAsync(() => { count++; return Task.CompletedTask; });
        finished.SetResult();
        await Task.WhenAll(first, second).WaitAsync(Limit);
        Assert.Equal(1, count);
        Assert.False(operations.Busy);
    }

    [Fact]
    public async Task A_tick_releases_the_engine_before_restore_and_stale_menu_actions_are_dropped()
    {
        var operations = new SessionOperations();
        var entered = Signal();
        using var release = new ManualResetEventSlim();
        var events = new List<string>();
        var tick = Task.Run(() => operations.TryTick(() =>
        {
            entered.SetResult();
            if (!release.Wait(Limit)) throw new TimeoutException();
            events.Add("profile");
            return "running";
        }));
        await entered.Task.WaitAsync(Limit);
        var menu = operations.RunAsync(() => { events.Add("stale"); return Task.CompletedTask; });
        var restore = operations.RestoreAsync(() => { events.Add("restore"); return Task.CompletedTask; });
        Assert.False(menu.IsCompleted);
        Assert.False(restore.IsCompleted);
        release.Set();
        await Task.WhenAll(tick, menu, restore).WaitAsync(Limit);
        Assert.Equal(["profile", "restore"], events);
        Assert.Equal("running", operations.TryTick(() => "running"));
    }

    [Fact]
    public async Task A_stop_waits_for_a_started_screen_change_and_rejects_repeated_start()
    {
        var operations = new SessionOperations();
        var done = Signal();
        var events = new List<string>();
        var start = operations.RunAsync(async () =>
        {
            events.Add("starting");
            await done.Task.WaitAsync(Limit);
            events.Add("ready");
        });
        Assert.Null(operations.TryTick(() => "not yet"));
        await operations.RunAsync(() => { events.Add("duplicate"); return Task.CompletedTask; });
        var restore = operations.RestoreAsync(() => { events.Add("restore"); return Task.CompletedTask; });
        Assert.False(restore.IsCompleted);
        done.SetResult();
        await Task.WhenAll(start, restore).WaitAsync(Limit);
        Assert.Equal(["starting", "ready", "restore"], events);
        Assert.False(operations.Busy);
    }

    [Fact]
    public async Task A_failure_never_blocks_the_next_session_or_manual_retry()
    {
        var operations = new SessionOperations();
        Assert.Throws<IOException>(() => operations.TryTick(() => throw new IOException()));
        await Assert.ThrowsAsync<IOException>(() => operations.RunAsync(() => throw new IOException()));
        await Assert.ThrowsAsync<IOException>(() => operations.RestoreAsync(() => throw new IOException()));
        Assert.False(operations.Busy);
        var attempts = 0;
        await operations.RestoreAsync(() => { attempts++; return Task.CompletedTask; }).WaitAsync(Limit);
        Assert.Equal(1, attempts);
        Assert.Equal("running", operations.TryTick(() => "running"));
    }

    [Fact]
    public async Task Even_a_reentrant_stop_shares_the_current_task()
    {
        var operations = new SessionOperations();
        Task? nested = null;
        var outer = operations.RestoreAsync(() =>
        {
            nested = operations.RestoreAsync(() => throw new InvalidOperationException());
            return Task.CompletedTask;
        });
        await outer.WaitAsync(Limit);
        Assert.Same(outer, nested);
    }
}
