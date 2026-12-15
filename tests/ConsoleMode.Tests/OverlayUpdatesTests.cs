using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class OverlayUpdatesTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Starting_a_counter_does_not_hold_up_the_launcher_and_stale_work_cannot_write(bool stop)
    {
        var updates = new OverlayUpdates();
        var layout = new FpsOverlayLayout { ShowGpu = true, Color = "FFFFFF" };
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var wrote = false;
        var pending = updates.BeginAsync(true, layout, (generation, snapshot) =>
        {
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
            Assert.NotSame(layout, snapshot);
            Assert.True(snapshot!.ShowGpu);
            Assert.Equal("FFFFFF", snapshot.Color);
            updates.Write(generation, () => wrote = true);
            return Task.CompletedTask;
        });
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(pending.IsCompleted);
            layout.ShowGpu = false;
            layout.Color = "4CC2FF";
            if (stop) await updates.StopAsync(() => true);
            else updates.Request();
        }
        finally { release.Set(); }
        await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(wrote);
    }

    [Fact]
    public async Task External_style_skips_initial_work_but_accepts_later_changes()
    {
        var updates = new OverlayUpdates();
        var initial = updates.BeginAsync(false, null, (_, _) => throw new Exception());
        Assert.True(initial.IsCompletedSuccessfully);
        var generation = updates.Request()!.Value;
        Assert.True(await updates.WaitAsync(generation, 1));
        Assert.True(updates.Write(generation, () => true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Changing_or_stopping_an_overlay_immediately_releases_pending_retries(bool stop)
    {
        var updates = new OverlayUpdates();
        var id = updates.Begin();
        var workers = Task.WhenAll(updates.WaitAsync(id, 30000), updates.WaitAsync(id, 30000));
        Assert.False(workers.IsCompleted);
        if (stop) await updates.StopAsync(() => true);
        else updates.Request();
        Assert.All(await workers.WaitAsync(TimeSpan.FromSeconds(5)), value => Assert.False(value));
        Assert.False(await updates.WaitAsync(id, 30000));
        var next = updates.Begin();
        Assert.True(await updates.WaitAsync(next, 0));
    }

    [Fact]
    public async Task Changes_outside_a_session_cannot_start_a_worker()
    {
        var updates = new OverlayUpdates();
        Assert.Null(updates.Request());
        var first = updates.Begin();
        Assert.True(updates.Current(first));
        await updates.StopAsync(() => true);
        Assert.Null(updates.Request());
        Assert.False(updates.Write(first, () => throw new Exception()));
    }

    [Fact]
    public void A_late_ui_worker_cannot_override_the_latest_style()
    {
        var updates = new OverlayUpdates();
        var initial = updates.Begin();
        var slow = updates.Request()!.Value;
        var latest = updates.Request()!.Value;
        var calls = 0;
        Assert.True(updates.Write(latest, () => { calls++; return true; }));
        Assert.False(updates.Write(slow, () => throw new Exception()));
        Assert.False(updates.Write(initial, () => throw new Exception()));
        Assert.Equal(1, calls);
        Assert.True(updates.Wait(latest, 0));
        Assert.False(updates.Wait(slow, 1000));
    }

    [Fact]
    public async Task An_old_sampler_cannot_write_after_stop_or_into_the_next_session()
    {
        var updates = new OverlayUpdates();
        var old = updates.Begin();
        var slot = "";
        updates.Write(old, () => { slot = "old"; return true; });
        await updates.StopAsync(() => { slot = ""; return true; });
        Assert.Empty(slot);
        var next = updates.Begin();
        Assert.False(updates.Write(old, () => throw new Exception()));
        Assert.True(updates.Write(next, () => { slot = "next"; return true; }));
        Assert.Equal("next", slot);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Samplers_waiting_for_a_long_period_are_released_by_a_change_or_stop(bool stop)
    {
        var updates = new OverlayUpdates();
        var old = updates.Begin();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = Task.Run(() =>
        {
            started.SetResult();
            return updates.Wait(old, 30000);
        });
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (stop) await updates.StopAsync(() => true);
        else updates.Request();
        Assert.False(await worker.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Stop_invalidates_queued_work_then_clears_after_an_in_flight_native_write()
    {
        var updates = new OverlayUpdates();
        var first = updates.Begin();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var slot = "";
        var writing = Task.Run(() => updates.Write(first, () =>
        {
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
            slot = "late";
            return true;
        }));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var queued = updates.Request()!.Value;
        var stop = Task.Run(() => updates.StopAsync(() => { slot = ""; return true; }));
        try
        {
            Assert.True(SpinWait.SpinUntil(() => !updates.Current(queued), TimeSpan.FromSeconds(5)));
            Assert.False(stop.IsCompleted);
            Assert.Null(updates.Request());
        }
        finally { release.Set(); }
        await Task.WhenAll(stop, writing).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(slot);
        Assert.False(updates.Write(queued, () => throw new Exception()));
    }

    [Fact]
    public async Task Failed_writes_can_retry_only_while_they_are_current()
    {
        var updates = new OverlayUpdates();
        var generation = updates.Begin();
        Assert.False(updates.Write(generation, () => false));
        Assert.True(updates.Write(generation, () => true));
        await Assert.ThrowsAsync<IOException>(() => updates.StopAsync(() => throw new IOException()));
        Assert.False(updates.Current(generation));
        Assert.Null(updates.Request());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(100, 3)]
    public async Task A_busy_slot_retries_at_most_twice_on_exit(int busyAttempts, int expected)
    {
        var updates = new OverlayUpdates();
        updates.Begin();
        int calls = 0;
        var completion = updates.StopAsync(() => ++calls > busyAttempts);
        Assert.Null(updates.Request());
        await completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(expected, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_delayed_clear_cannot_erase_a_new_style_or_session(bool stop)
    {
        var updates = new OverlayUpdates();
        var previous = updates.Begin();
        bool cleared = false;
        long next = 0;
        bool Clear()
        {
            if (next != 0) return cleared = true;
            // A new request can arrive even while the old native write is in flight.
            next = stop ? updates.Begin() : updates.Request()!.Value;
            return false;
        }
        var cleaning = stop ? updates.StopAsync(Clear) : updates.ClearAsync(previous, Clear);
        Assert.True(updates.Write(next, () => true));
        await cleaning.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(cleared);
        Assert.True(updates.Current(next));
    }
}
