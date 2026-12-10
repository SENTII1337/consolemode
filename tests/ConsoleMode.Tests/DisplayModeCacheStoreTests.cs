using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class DisplayModeCacheStoreTests
{
    [Fact]
    public void Existing_json_format_and_missing_refresh_rate_remain_supported()
    {
        const string stored = """{"TV":[{"width":3840,"height":2160,"frequency":120}],"PC":[{"width":1920,"height":1080}]}""";
        var cache = new DisplayModeCacheStore("cache", _ => stored, (_, _) => throw new InvalidOperationException("Read-only"));
        Assert.Equal(new CachedDisplayMode(3840, 2160, 120), Assert.Single(cache.Get("tv")));
        Assert.Equal(new CachedDisplayMode(1920, 1080, 0), Assert.Single(cache.Get("PC")));
    }

    [Fact]
    public void Invalidation_during_refresh_waits_for_the_combined_write()
    {
        var writes = 0;
        string? stored = null;
        var cache = new DisplayModeCacheStore("cache", _ => stored, (_, text) => { stored = text; writes++; });
        using (cache.BeginBatch())
        {
            cache.Update("TV", [new(3840, 2160, 120)]);
            cache.Invalidate();
            Assert.Single(cache.Get("TV"));
            cache.Update("PC", [new(1920, 1080, 240)]);
            Assert.Equal(0, writes);
        }
        Assert.Equal(1, writes);
        Assert.Single(cache.Get("TV"));
        Assert.Single(cache.Get("PC"));
    }

    [Fact]
    public void Refresh_loads_once_and_batches_all_monitors_into_one_write()
    {
        var reads = 0;
        var writes = 0;
        string? stored = null;
        var cache = new DisplayModeCacheStore("cache", _ => { reads++; return stored; }, (_, text) => { writes++; stored = text; });
        using (cache.BeginBatch())
        {
            cache.Update("TV", [new(3840, 2160, 120)]);
            cache.Update("PC", [new(1920, 1080, 240)]);
            Assert.Single(cache.Get("TV"));
            Assert.Equal(0, writes);
        }
        Assert.Equal(1, reads);
        Assert.Equal(1, writes);
        cache.Invalidate();
        Assert.Equal(120, Assert.Single(cache.Get("TV")).Frequency);
        Assert.Equal(2, reads);
        cache.Update("tv", [new(3840, 2160, 120), new(3840, 2160, 120)]);
        Assert.Equal(1, writes);
        Assert.Single(cache.Get("PC"));
    }

    [Fact]
    public void Failed_optional_write_retains_data_for_retry()
    {
        var fail = true;
        var failures = 0;
        string? stored = null;
        var cache = new DisplayModeCacheStore("cache", _ => stored, (_, text) =>
        {
            if (fail) throw new IOException();
            stored = text;
        }, _ => failures++);
        cache.Update("TV", [new(3840, 2160, 120)]);
        cache.Invalidate();
        Assert.Single(cache.Get("TV"));
        Assert.Equal(2, failures);
        fail = false;
        cache.Invalidate();
        Assert.Single(cache.Get("TV"));
        Assert.NotNull(stored);
    }

    [Fact]
    public void Corrupt_cache_does_not_prevent_collecting_live_modes()
    {
        var failures = 0;
        var cache = new DisplayModeCacheStore("cache", _ => "broken", (_, _) => { }, _ => failures++);
        Assert.Empty(cache.Get("TV"));
        cache.Update("TV", [new(3840, 2160, 120)]);
        Assert.Single(cache.Get("TV"));
        Assert.Equal(1, failures);
    }
}
