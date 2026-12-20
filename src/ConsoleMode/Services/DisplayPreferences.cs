using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Keep the user's display choices separate from this boot's list of GDI devices.</summary>
internal static class DisplayPreferences
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    private static bool IsTemporaryName(string id) =>
        id.StartsWith(@"\\.\DISPLAY", StringComparison.OrdinalIgnoreCase);

    internal static MonitorInfo? Focus(IReadOnlyList<MonitorInfo> ordered, string? saved, bool cleared = false)
    {
        if (ordered.Count == 0) return null;
        if (string.IsNullOrWhiteSpace(saved))
            return cleared ? null : ordered.FirstOrDefault(m => !m.IsActive) ?? ordered.FirstOrDefault(m => m.IsPrimary) ?? ordered[0];

        var found = ordered.FirstOrDefault(m => m.Matches(saved));
        if (found is not null) return found;

        // A sleeping TV can drop HDMI hotplug completely. This row is for the
        // picker only. Never pass it to Windows as a detected screen.
        return new MonitorInfo { MonitorId = saved, IsDisconnected = true, IsSavedOnly = true };
    }

    internal static bool CanPrepare(MonitorInfo? focus, bool controlsTv) =>
        focus is not null && (!focus.IsSavedOnly || controlsTv && !IsTemporaryName(focus.StableId));

    internal static DisplayModeOption SelectMode(List<DisplayModeOption> options, SavedDisplayMode? saved)
    {
        if (saved is null || !GameDisplayMode.Valid(saved)) return options[0];
        if (options.FirstOrDefault(m => m.Key == saved.Key) is { } match) return match;

        // Do not silently turn an explicit 4K/120 request into "don't change"
        // while the TV is asleep. The driver still tests the mode at launch.
        var choice = new DisplayModeOption
        {
            Width = saved.Width, Height = saved.Height, Frequency = saved.Frequency,
            Key = saved.Key, TextKey = "SavedModeSuffix", ExactRate = saved.ExactRate
        }.RefreshText();
        options.Add(choice);
        return choice;
    }

    /// <summary>Update visible rows, leaving unrelated stable devices intact.
    /// Drop absent legacy DISPLAY numbers that may be reused on the next boot.</summary>
    internal static void Update(AppConfig config,
        IEnumerable<(MonitorInfo Screen, bool Focus, bool Hide, DisplayModeOption Mode)> rows)
    {
        var hidden = new HashSet<string>(config.HideMonitors.Where(id => !IsTemporaryName(id)), Names);
        var modes = config.MonitorModes;
        foreach (var key in modes.Keys.Where(IsTemporaryName).ToArray()) modes.Remove(key);
        config.FocusMonitor = "";
        foreach (var (screen, focus, hide, mode) in rows)
        {
            var id = screen.StableId;
            if (focus) config.FocusMonitor = id;
            if (hide && !focus) hidden.Add(id);
            else hidden.Remove(id);
            if (mode.UseCurrent) modes.Remove(id);
            else modes[id] = new SavedDisplayMode { Width = mode.Width, Height = mode.Height, Frequency = mode.Frequency, ExactRate = mode.ExactRate };
        }
        config.FocusMonitorCleared = string.IsNullOrWhiteSpace(config.FocusMonitor);
        hidden.Remove(config.FocusMonitor);
        config.HideMonitors = [.. hidden];
    }

    /// <summary>Never send an absent ID, a recycled number or a clone to a hide operation.</summary>
    internal static List<string> ActiveToHide(AppConfig pinned, ReadyGameScreen ready) =>
        [.. HiddenScreens(pinned, ready).Select(screen => screen.Name)];

    private static IEnumerable<MonitorInfo> HiddenScreens(AppConfig pinned, ReadyGameScreen ready)
    {
        var names = new HashSet<string>(Names);
        foreach (var id in pinned.HideMonitors)
        {
            var screen = GameScreenReadiness.Unique(ready.Screens, id);
            if (screen is not { IsActive: true } || screen.IsPrimary || Names.Equals(screen.Name, ready.Monitor.Name)
                || !Names.Equals(screen.StableId, id)) continue;
            if (names.Add(screen.Name)) yield return screen;
        }
    }

    /// <summary>Validate the whole layout before creating the first topmost window.
    /// A resolution or HDR change may have moved the TV since the initial enumeration.</summary>
    internal static List<ScreenRect>? CurtainBounds(AppConfig pinned, ReadyGameScreen ready,
        Func<string, ScreenRect?> bounds)
    {
        if (GameScreenReadiness.VerifiedBounds(ready.Monitor, bounds) is not { } focus) return null;
        var rects = new List<ScreenRect>();
        foreach (var screen in HiddenScreens(pinned, ready))
        {
            if (GameScreenReadiness.VerifiedBounds(screen, bounds) is not { } rect) return null;
            if (rect.X < (long)focus.X + focus.Width && focus.X < (long)rect.X + rect.Width
                && rect.Y < (long)focus.Y + focus.Height && focus.Y < (long)rect.Y + rect.Height) return null;
            rects.Add(rect);
        }
        return rects;
    }
}
