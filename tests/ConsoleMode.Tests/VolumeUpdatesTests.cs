using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class VolumeUpdatesTests
{
    [Fact]
    public async Task Rapid_steps_and_a_final_mute_keep_the_latest_value_and_use_one_worker()
    {
        var seen = new List<VolumeChange>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var updates = new VolumeUpdates(change =>
        {
            seen.Add(change);
            if (started.TrySetResult() && !release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
        });
        var batch = updates.Schedule(new("tv", 10, false));
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            for (var i = 11; i <= 85; i++) Assert.Same(batch, updates.Schedule(new("tv", i, false)));
            Assert.Same(batch, updates.Schedule(new("TV", null, true)));
            Assert.Same(batch, updates.Idle);
            Assert.False(batch.IsCompleted);
        }
        finally { release.Set(); }
        Assert.Null(await batch);
        Assert.Equal([new VolumeChange("tv", 10, false), new("TV", 85, true)], seen);
        Assert.True(updates.Idle.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task A_new_output_does_not_inherit_the_old_percentage()
    {
        var seen = new List<VolumeChange>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var updates = new VolumeUpdates(change =>
        {
            seen.Add(change);
            if (started.TrySetResult() && !release.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
        });
        var batch = updates.Schedule(new("tv", 30, false));
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(batch, updates.Schedule(new("tv", 35, false)));
            Assert.Same(batch, updates.Schedule(new("headphones", null, true)));
            Assert.Same(batch, updates.Schedule(new("tv", null, true)));
            Assert.Same(batch, updates.Schedule(new("tv", 40, false)));
        }
        finally { release.Set(); }
        Assert.Null(await batch);
        Assert.Equal([new VolumeChange("tv", 30, false), new("tv", 40, false), new("headphones", null, true)], seen);
    }

    [Fact]
    public async Task A_disconnection_can_be_reported_and_the_next_batch_still_runs()
    {
        var seen = new List<VolumeChange>();
        var updates = new VolumeUpdates(change =>
        {
            if (change.Endpoint == "unplugged") throw new IOException();
            seen.Add(change);
        });
        Assert.IsType<IOException>(await updates.Schedule(new("unplugged", 5, false)));
        Assert.Null(await updates.Schedule(new("speakers", null, false)));
        Assert.Equal(new VolumeChange("speakers", null, false), Assert.Single(seen));
        Assert.True(updates.Idle.IsCompletedSuccessfully);
    }
}
