using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class DisplayModeOptionsTests
{
    private static readonly CachedDisplayMode TvMode = new(3840, 2160, 119);
    private static readonly CachedDisplayMode DeskMode = new(1920, 1080, 240);

    private static MonitorInfo Screen(string id, string name, bool on = true) =>
        new() { MonitorId = id, Name = name, MaxWidth = 3840, MaxHeight = 2160, IsActive = on };

    [Fact]
    public void The_cache_follows_the_tv_instead_of_the_reused_number_after_a_restart()
    {
        string? stored = null;
        var store = new DisplayModeCacheStore("cache", _ => stored, (_, json) => stored = json);
        using (store.BeginBatch())
        {
            DisplayModeOptions.Build(Screen("TV", "D2"), [TvMode], store, true);
            DisplayModeOptions.Build(Screen("desktop", "D1"), [DeskMode], store, true);
        }
        store.Invalidate();
        var tv = DisplayModeOptions.Build(Screen("tv", "D1", false), [], store, true);
        var pc = DisplayModeOptions.Build(Screen("desktop", "D2"), [], store, true);
        Assert.Contains(tv, o => o.Frequency == 119 && o.TextKey == "CachedModeSuffix");
        Assert.DoesNotContain(tv, o => o.Frequency == 240 && o.TextKey == "CachedModeSuffix");
        Assert.Equal(240, Assert.Single(pc).Frequency);
        Assert.DoesNotContain("D1", stored);
        Assert.DoesNotContain("D2", stored);
    }

    [Fact]
    public void Legacy_numbers_and_unidentified_outputs_never_lend_their_modes_to_another_display()
    {
        var cache = new DisplayModeCacheStore("cache", _ => null, (_, _) => { });
        cache.Update(@"\\.\DISPLAY1", [TvMode]);
        var desk = Screen("new-screen", @"\\.\DISPLAY1", false);
        var choices = DisplayModeOptions.Build(desk, [], cache, true);
        Assert.All(choices, o => Assert.Equal("EstimatedModeSuffix", o.TextKey));
        var unknown = Screen("", @"\\.\DISPLAY1");
        Assert.Null(DisplayModeOptions.CacheKey(unknown));
        DisplayModeOptions.Build(unknown, [DeskMode], cache, true);
        Assert.Equal(TvMode, Assert.Single(cache.Get(unknown.Name)));
    }

    [Fact]
    public void Device_path_and_serial_fallbacks_do_not_depend_on_the_display_number()
    {
        var path = new MonitorInfo { Name = "D1", DevicePath = "device-path" };
        Assert.Equal("device-path", DisplayModeOptions.CacheKey(path));
        var serial = new MonitorInfo { Name = "D2", ShortId = "SAM123", SerialNumber = "1234" };
        Assert.Equal("SAM123#1234", DisplayModeOptions.CacheKey(serial));
        serial.SerialNumber = "";
        Assert.Null(DisplayModeOptions.CacheKey(serial));
        Assert.Null(DisplayModeOptions.CacheKey(new MonitorInfo { MonitorId = "tv", IsSavedOnly = true }));
    }

    [Fact]
    public void Live_modes_replace_the_old_list_and_need_no_cache_labels()
    {
        var writes = 0;
        var store = new DisplayModeCacheStore("cache", _ => null, (_, _) => writes++);
        store.Update("TV", [TvMode]);
        var list = DisplayModeOptions.Build(Screen("TV", "D1"), [DeskMode], store, true);
        var selected = Assert.Single(list);
        Assert.Equal("1920x1080@240", selected.Key);
        Assert.Null(selected.TextKey);
        Assert.Equal(DeskMode, Assert.Single(store.Get("TV")));
        DisplayModeOptions.Build(Screen("TV", "D4"), [DeskMode], store, true);
        Assert.Equal(2, writes);
    }

    [Fact]
    public void Ambiguous_or_inactive_sources_cannot_replace_the_last_confirmed_list()
    {
        var store = new DisplayModeCacheStore("cache", _ => null, (_, _) => { });
        store.Update("TV", [TvMode]);
        DisplayModeOptions.Build(Screen("TV", "D1", false), [DeskMode], store, true);
        DisplayModeOptions.Build(Screen("TV", "D2"), [DeskMode], store, false);
        var ambiguous = DisplayModeOptions.Build(Screen("TV", "D2"), [], store, false);
        Assert.DoesNotContain(ambiguous, o => o.TextKey == "CachedModeSuffix");
        Assert.Equal(TvMode, Assert.Single(store.Get("TV")));
    }

    [Fact]
    public void Estimates_do_not_duplicate_or_relabel_saved_modes()
    {
        var store = new DisplayModeCacheStore("cache", _ => null, (_, _) => { });
        store.Update("TV", [new(3840, 2160, 120), TvMode]);
        var options = DisplayModeOptions.Build(Screen("TV", "D1", false), [], store, true);
        Assert.Equal("CachedModeSuffix", Assert.Single(options, o => o.Key == "3840x2160@120").TextKey);
        Assert.Equal(options.Count, options.Select(o => o.Key).Distinct().Count());
        Assert.DoesNotContain(options, o => o.Width >= 3840 && o.Frequency > 120);
        Assert.Contains(options, o => o.TextKey == "EstimatedModeSuffix");
        Assert.Equal(2, store.Get("TV").Count);
    }

    [Fact]
    public void Unordered_legacy_lists_are_normalized_once_and_empty_or_bad_updates_preserve_them()
    {
        const string data = """{"tv":[{"width":3840,"height":2160,"frequency":119},{"width":1920,"height":1080,"frequency":240},{"width":800,"height":600,"frequency":-1}]}""";
        var cache = new DisplayModeCacheStore("cache", _ => data, (_, _) => throw new InvalidOperationException());
        cache.Update("tv", [DeskMode, TvMode, DeskMode]);
        cache.Update("tv", []);
        cache.Update("tv", [new(1920, 1080, -1), new(0, 0, 60)]);
        Assert.Equal([DeskMode, TvMode], cache.Get("tv"));
    }
}
