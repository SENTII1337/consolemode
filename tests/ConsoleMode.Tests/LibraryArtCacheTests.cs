using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class LibraryArtCacheTests
{
    [Fact]
    public void Repeatedly_turning_between_two_pages_needs_only_one_decode_per_installed_game()
    {
        var cache = new LibraryArtCache<object>(12);
        var reads = 0;
        var objects = new Dictionary<int, object>();
        for (var turn = 0; turn < 24; turn++)
        {
            for (var i = 1; i <= 6; i++)
            {
                var app = turn % 2 * 6 + i;
                if (!cache.TryGet(app, out var item))
                {
                    reads++;
                    item = app == 9 ? null : new object();
                    if (item is not null) objects[app] = item;
                    cache.Remember(app, item);
                }
                Assert.Same(objects.GetValueOrDefault(app), item);
            }
        }
        Assert.Equal(12, reads);
        Assert.Equal(12, cache.Count);
    }

    [Fact]
    public void Drops_the_least_recent_item_including_misses_and_invalidates_on_rescan()
    {
        var cache = new LibraryArtCache<string>(2);
        cache.Remember(7, "was installed");
        cache.Remember(8, null);
        Assert.True(cache.TryGet(7, out _));
        cache.Remember(9, "new");
        Assert.False(cache.TryGet(8, out _));
        cache.Remember(7, "changed");
        Assert.True(cache.TryGet(9, out _));
        Assert.True(cache.TryGet(7, out var hit));
        Assert.Equal("changed", hit);
        cache.Clear();
        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGet(7, out _));
    }

    [Fact]
    public void Large_libraries_and_non_Steam_tiles_cannot_grow_the_cache()
    {
        var cache = new LibraryArtCache<string>(12);
        cache.Remember(0, "custom");
        Assert.False(cache.TryGet(0, out _));
        for (var app = 1; app <= 16384; app++) cache.Remember(app, "art");
        Assert.Equal(12, cache.Count);
        Assert.False(cache.TryGet(1, out _));
        Assert.True(cache.TryGet(16384, out _));
    }
}
