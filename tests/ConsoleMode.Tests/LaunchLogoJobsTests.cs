using System.Collections.Concurrent;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class LaunchLogoJobsTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(1, 73)]
    [InlineData(1.5, 110)]
    [InlineData(2, 146)]
    [InlineData(5, 256)]
    public void Focused_logo_has_one_bounded_pixel_size(double scale, int expected) =>
        Assert.Equal(expected, LaunchLogoJobs.PixelSize(scale));

    [Fact]
    public async Task Hidden_or_rebuilt_tiles_stop_before_the_next_read_and_cannot_publish_late_results()
    {
        var queue = new LaunchLogoJobs();
        var first = queue.Invalidate();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new ConcurrentQueue<int>();
        var published = new ConcurrentQueue<int>();
        var old = queue.RunAsync(first, Enumerable.Range(1, 30).ToArray(), async item =>
        {
            started.Enqueue(item);
            await gate.Task;
            if (queue.IsCurrent(first)) published.Enqueue(item);
        });
        Assert.Equal([1, 2], started.ToArray());

        var second = queue.Invalidate();
        var superseded = queue.RunAsync(second, new[] { 40, 41 }, _ => throw new Exception("retired"));
        var latest = queue.Invalidate();
        var current = queue.RunAsync(latest, new[] { 50, 51, 52 }, item =>
        {
            published.Enqueue(item);
            return Task.CompletedTask;
        });
        Assert.Empty(published);
        gate.SetResult();
        await Task.WhenAll(old, superseded, current).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal([1, 2], started.ToArray());
        Assert.Equal([50, 51, 52], published.Order().ToArray());
    }

    [Fact]
    public async Task Failed_reader_releases_capacity_for_the_next_batch()
    {
        var queue = new LaunchLogoJobs();
        await Assert.ThrowsAsync<IOException>(() => queue.RunAsync(queue.Invalidate(), new[] { 1, 2 },
            _ => Task.FromException(new IOException())));
        var calls = 0;
        await queue.RunAsync(queue.Invalidate(), new[] { 1, 2, 3 }, _ =>
        {
            Interlocked.Increment(ref calls);
            return Task.CompletedTask;
        }).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(3, calls);
    }
}
