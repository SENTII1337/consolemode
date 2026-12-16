using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Mode lists belong to the physical display. A Windows display number
/// alone cannot identify the device that produced an old list.</summary>
internal static class DisplayModeOptions
{
    internal static string? CacheKey(MonitorInfo monitor)
    {
        if (monitor.IsSavedOnly) return null;
        if (!string.IsNullOrWhiteSpace(monitor.MonitorId)) return monitor.MonitorId;
        if (!string.IsNullOrWhiteSpace(monitor.DevicePath)) return monitor.DevicePath;
        if (!string.IsNullOrWhiteSpace(monitor.ShortId) && !string.IsNullOrWhiteSpace(monitor.SerialNumber))
            return monitor.StableId;
        return null;
    }

    /// <summary>Windows returns unique modes sorted by descending size and rate.
    /// Format each label just once. A live list replaces, rather than augments, the cache.</summary>
    internal static List<DisplayModeOption> Build(MonitorInfo monitor, IReadOnlyList<CachedDisplayMode> live,
        DisplayModeCacheStore store, bool unambiguous)
    {
        var key = unambiguous ? CacheKey(monitor) : null;
        if (live.Count > 0)
        {
            if (monitor.IsActive && key is not null) store.Update(key, live);
            var options = new List<DisplayModeOption>(live.Count);
            foreach (var mode in live) options.Add(Format(mode));
            return options;
        }

        var saved = key is not null ? store.Get(key) : [];
        var modes = new List<DisplayModeOption>(saved.Count);
        foreach (var mode in saved) modes.Add(Format(mode, "CachedModeSuffix"));
        if (saved.Count == 0 || !monitor.IsActive)
        {
            var seen = saved.ToHashSet();
            foreach (var mode in Estimate(monitor))
                if (seen.Add(mode)) modes.Add(Format(mode, "EstimatedModeSuffix"));
        }
        modes.Sort(static (a, b) =>
        {
            var result = b.Width.CompareTo(a.Width);
            if (result != 0) return result;
            result = b.Height.CompareTo(a.Height);
            return result != 0 ? result : b.Frequency.CompareTo(a.Frequency);
        });
        return modes;
    }

    internal static IReadOnlyList<DisplayModeOption> Live(IReadOnlyList<DisplayModeOption> previous,
        DisplayModeOption selected, IReadOnlyList<SavedDisplayMode> available)
    {
        if (available.Count == 0) return previous;
        var choices = previous.Where(m => m.UseCurrent).ToList();
        foreach (var mode in available)
        {
            var option = mode.Key == selected.Key ? selected : new DisplayModeOption
            {
                Width = mode.Width, Height = mode.Height, Frequency = mode.Frequency,
                Key = mode.Key, ExactRate = mode.ExactRate
            };
            option.TextKey = null;
            choices.Add(option.RefreshText());
        }
        // A saved integer represents a legacy request. Opening the picker
        // alone must never silently convert it into an exact timing.
        if (!choices.Contains(selected))
        {
            selected.TextKey = "SavedModeSuffix";
            choices.Add(selected.RefreshText());
        }
        return choices;
    }

    private static DisplayModeOption Format(CachedDisplayMode mode, string? suffix = null) =>
        new DisplayModeOption
        {
            Width = mode.Width, Height = mode.Height, Frequency = mode.Frequency,
            Key = $"{mode.Width}x{mode.Height}@{mode.Frequency}", TextKey = suffix
        }.RefreshText();

    private static IEnumerable<CachedDisplayMode> Estimate(MonitorInfo monitor)
    {
        var resolutions = new List<(int W, int H)>();
        var maxW = monitor.MaxWidth;
        var maxH = monitor.MaxHeight;
        if (maxW <= 0) maxW = monitor.Width;
        if (maxH <= 0) maxH = monitor.Height;
        if (maxW > 0 && maxH > 0)
        {
            resolutions.Add((maxW, maxH));
            if (maxW >= 3840 && maxH >= 2160)
            {
                resolutions.Add((2560, 1440));
                resolutions.Add((1920, 1080));
            }
            else if (maxW >= 2560 && maxH >= 1440)
            {
                resolutions.Add((1920, 1080));
            }
        }
        else
        {
            resolutions.Add((3840, 2160));
            resolutions.Add((2560, 1440));
            resolutions.Add((1920, 1080));
        }

        int[] hz = [24, 30, 50, 59, 60, 75, 100, 120, 144, 165, 240, 300];
        foreach (var (w, h) in resolutions)
        {
            foreach (var rate in hz)
            {
                if (w >= 3840 && rate > 120 || w >= 2560 && rate > 165) continue;
                yield return new CachedDisplayMode(w, h, rate);
            }
        }
    }
}
