using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class OverlaySamplingLoopTests
{
    private sealed class Counter : IDisposable
    {
        public int Disposals { get; private set; }
        public void Dispose() => Disposals++;
    }

    [Theory]
    [InlineData(false, 1000)]
    [InlineData(true, 3000)]
    public void Isolated_write_failures_preserve_the_counter_and_normal_cadence(bool low, int interval)
    {
        var counter = new Counter();
        var waits = new List<int>();
        var samples = 0;
        OverlaySampling.Run(new(low), ms => { waits.Add(ms); return samples < 6; },
            () => counter,
            c => { Assert.Equal(0, c.Disposals); return ++samples % 2 == 0; },
            () => throw new InvalidOperationException());
        Assert.Equal(6, samples);
        Assert.Equal(1000, waits[0]);
        Assert.All(waits.Skip(1), ms => Assert.Equal(interval, ms));
        Assert.Equal(1, counter.Disposals);
    }

    [Theory]
    [InlineData(false, 8)] // seconds 3, 5, 9, 17, 27, 37, 47, 57
    [InlineData(true, 6)]  // seconds 7, 13, 23, 33, 43, 53
    public void A_minute_of_failed_writes_disposes_counters_and_backs_off_without_sampling(bool low, int expectedProbes)
    {
        var counter = new Counter();
        int elapsed = 0, samples = 0, probes = 0;
        OverlaySampling.Run(new(low), ms => (elapsed += ms) <= 60_000, () => counter,
            _ => { samples++; return false; },
            () =>
            {
                Assert.Equal(1, counter.Disposals);
                probes++;
                return false;
            });
        Assert.Equal(2, samples);
        Assert.Equal(expectedProbes, probes);
        Assert.Equal(1, counter.Disposals);
    }

    [Fact]
    public void Restored_slot_primes_new_counters_and_resets_the_backoff()
    {
        var counters = new List<Counter>();
        var waits = new List<int>();
        int probes = 0, samples = 0;
        OverlaySampling.Run(new(true), ms => { waits.Add(ms); return waits.Count <= 7; },
            () => { var c = new Counter(); counters.Add(c); return c; },
            c => { Assert.Equal(0, c.Disposals); samples++; return false; },
            () => ++probes == 2);
        Assert.Equal(new[] { 1000, 3000, 3000, 6000, 1000, 3000, 3000, 6000 }, waits);
        Assert.Equal(4, samples);
        Assert.Equal(3, probes);
        Assert.Equal(2, counters.Count);
        Assert.All(counters, c => Assert.Equal(1, c.Disposals));
    }

    [Fact]
    public void A_style_change_during_recovery_never_reopens_a_retired_monitor()
    {
        var updates = new OverlayUpdates();
        var id = updates.Begin();
        var counter = new Counter();
        int waits = 0, opens = 0;
        OverlaySampling.Run(new(false), _ =>
        {
            if (++waits == 3) updates.Request();
            return updates.Current(id);
        }, () => { opens++; return counter; }, _ => false, () => throw new InvalidOperationException());
        Assert.Equal(1, opens);
        Assert.Equal(1, counter.Disposals);
    }

    [Fact]
    public void A_failed_sample_always_releases_the_native_counter()
    {
        var counter = new Counter();
        Assert.Throws<IOException>(() => OverlaySampling.Run(new(false), _ => true, () => counter,
            _ => throw new IOException(), () => false));
        Assert.Equal(1, counter.Disposals);
    }
}
