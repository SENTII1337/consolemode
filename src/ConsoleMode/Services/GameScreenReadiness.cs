using ConsoleMode.Models;

namespace ConsoleMode.Services;

internal sealed record ReadyGameScreen(IReadOnlyList<MonitorInfo> Screens, MonitorInfo Monitor, ScreenRect Bounds);

public static class GameScreenReadiness
{
    public static bool IsReady(MonitorInfo? monitor, int? currentWidth, int? currentHeight, ScreenRect? bounds) =>
        monitor is { IsActive: true, IsPrimary: true }
        && currentWidth is > 0 && currentHeight is > 0
        && bounds is { Width: > 0, Height: > 0 };

    /// <summary>A clone shares a GDI source. Neither it nor a duplicate ID
    /// can safely be targeted for a change to just the game display.</summary>
    internal static MonitorInfo? Unique(IReadOnlyList<MonitorInfo> screens, string id)
    {
        MonitorInfo? found = null;
        foreach (var screen in screens)
        {
            if (!screen.Matches(id)) continue;
            if (found is not null || string.IsNullOrWhiteSpace(screen.Name)) return null;
            found = screen;
        }
        return found is not null && screens.Count(s => string.Equals(s.Name, found.Name, StringComparison.OrdinalIgnoreCase)) == 1
            ? found : null;
    }

    /// <summary>Recheck the device at the point of placement. While a launcher opens,
    /// Windows can hand its old DISPLAY number and rectangle to another monitor.</summary>
    internal static ScreenRect? Placement(ConsoleRuntimeState state, IReadOnlyList<MonitorInfo> screens,
        Func<string, ScreenRect?> bounds)
    {
        var id = state.FocusMonitorId ?? state.FocusMonitor ?? "";
        var screen = Unique(screens, id);
        if (screen is not null
            && (state.FocusMonitorId is null || string.Equals(screen.StableId, id, StringComparison.OrdinalIgnoreCase))
            && VerifiedBounds(screen, bounds) is { } rect)
        {
            state.FocusMonitorId = screen.StableId;
            state.FocusMonitor = screen.Name;
            return state.FocusMonitorRect = rect;
        }
        return state.FocusMonitorRect = null;
    }

    internal static ScreenRect? VerifiedBounds(MonitorInfo screen, Func<string, ScreenRect?> bounds) =>
        screen is { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } mode }
        && bounds(screen.Name) is { } rect && rect.Width == mode.Width && rect.Height == mode.Height
        && rect.X == mode.PositionX && rect.Y == mode.PositionY ? rect : null;

    /// <summary>Wait for a sleeping output to appear and attach just that device.
    /// The global extend fallback is safe only when no other output is detached.</summary>
    internal static bool EnsureActive(string id, Func<IReadOnlyList<MonitorInfo>> read,
        Action<string> enable, Action extendAll, Action<int> sleep)
    {
        var changes = 0;
        var nextChange = 0;
        for (var poll = 0; poll <= 28; poll++)
        {
            if (poll > 0) sleep(400);
            var screens = read();
            var target = Unique(screens, id);
            if (target is null) continue;
            if (target.IsActive)
            {
                if (target.ActiveLayout is { Width: > 0, Height: > 0 }) return true;
                continue;
            }
            if (poll < nextChange || poll == 28 || changes == 3) continue;
            if (changes == 2 && screens.Count(s => !s.IsActive) == 1) extendAll();
            else enable(target.Name);
            changes++;
            nextChange = poll + 8;
        }
        return false;
    }

    /// <summary>Up to five seconds of polling. Re-resolve the display on every
    /// attempt, including the second request to make it primary after two seconds.</summary>
    internal static ReadyGameScreen? Wait(string id, Func<IReadOnlyList<MonitorInfo>> read,
        Func<string, ScreenRect?> bounds, Action<string>? makePrimary, Action<int> sleep,
        IReadOnlyList<string>? disconnecting = null)
    {
        var changes = 0;
        var nextChange = 0;
        for (var poll = 0; poll <= 20; poll++)
        {
            if (poll > 0) sleep(250);
            var screens = read();
            // Windows can return the previous layout for a short time after SetDisplayConfig.
            // Stop waiting as soon as the requested devices have left the active desktop.
            if (poll < 2 && disconnecting is { Count: > 0 } && screens.Any(s => s.IsActive
                && disconnecting.Contains(s.StableId, StringComparer.OrdinalIgnoreCase))) continue;
            var target = Unique(screens, id);
            if (target is not { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } mode }) continue;
            if (!target.IsPrimary)
            {
                if (makePrimary is not null && changes < 2 && poll >= nextChange && poll < 20)
                {
                    makePrimary(target.Name);
                    changes++;
                    nextChange = poll + 8;
                }
                continue;
            }
            if (screens.Count(s => s.IsActive && s.IsPrimary) != 1) continue;
            var rect = bounds(target.Name);
            if (IsReady(target, mode.Width, mode.Height, rect))
                return new ReadyGameScreen(screens, target, rect!);
        }
        return null;
    }
}
