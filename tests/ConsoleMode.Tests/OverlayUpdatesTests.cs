using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class OverlayUpdatesTests
{
    [Fact]
    public void Changes_outside_a_session_cannot_start_a_worker()
    {
        var updates = new OverlayUpdates();
        Assert.Null(updates.Request());
        var first = updates.Begin();
        Assert.True(updates.Current(first));
        updates.Stop(() => { });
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
    public void An_old_sampler_cannot_write_after_stop_or_into_the_next_session()
    {
        var updates = new OverlayUpdates();
        var old = updates.Begin();
        var slot = "";
        updates.Write(old, () => { slot = "old"; return true; });
        updates.Stop(() => slot = "");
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
        if (stop) updates.Stop(() => { });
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
        var stop = Task.Run(() => updates.Stop(() => slot = ""));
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
    public void Failed_writes_can_retry_only_while_they_are_current()
    {
        var updates = new OverlayUpdates();
        var generation = updates.Begin();
        Assert.False(updates.Write(generation, () => false));
        Assert.True(updates.Write(generation, () => true));
        Assert.Throws<IOException>(() => updates.Stop(() => throw new IOException()));
        Assert.False(updates.Current(generation));
        Assert.Null(updates.Request());
    }
}
