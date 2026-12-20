using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Validate the selected device and requested mode before each change.
/// The driver may report e.g. 119 Hz after a successful 120 Hz request.</summary>
internal static class GameDisplayMode
{
    internal static bool HasOptions(string id, Func<IReadOnlyList<MonitorInfo>> read,
        Func<string, bool> probe) => ReadVerified(id, read, probe, false, out _);

    internal static T[] ReadOptions<T>(string id, Func<IReadOnlyList<MonitorInfo>> read,
        Func<string, T[]> enumerate, out LayoutEntry? current) =>
        ReadVerified(id, read, enumerate, [], out current);

    /// <summary>A driver can renumber a display during enumeration. Both the quick
    /// probe and the full picker may only return data from the same active device.</summary>
    private static T ReadVerified<T>(string id, Func<IReadOnlyList<MonitorInfo>> read,
        Func<string, T> enumerate, T unavailable, out LayoutEntry? current)
    {
        current = null;
        var target = GameScreenReadiness.Unique(read(), id);
        if (target is not { IsActive: true, ActiveLayout: not null }) return unavailable;
        var options = enumerate(target.Name);
        var after = GameScreenReadiness.Unique(read(), id);
        if (after is not { IsActive: true, ActiveLayout: not null }
            || !string.Equals(target.Name, after.Name, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(target.StableId, after.StableId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(target.DevicePath, after.DevicePath, StringComparison.OrdinalIgnoreCase)) return unavailable;
        current = after.ActiveLayout;
        return options;
    }

    internal static bool Valid(SavedDisplayMode mode) =>
        (mode.ExactRate is null || mode.ExactRate is { Valid: true } rate
            && mode.Frequency > 0 && Math.Abs(mode.Frequency - rate.Hertz) < 1)
        && mode.Frequency >= 0 && (mode is { Width: > 0, Height: > 0 }
            || mode is { Width: 0, Height: 0, Frequency: > 0 });

    internal static bool Matches(MonitorInfo? screen, SavedDisplayMode mode) =>
        Valid(mode) && screen is { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } current }
        && (mode.Width == 0 || current.Width == mode.Width) && (mode.Height == 0 || current.Height == mode.Height)
        && DisplayRate.Matches(mode, current.Frequency, current.ExactRate, accepted: true);

    internal static MonitorInfo? Apply(string id, SavedDisplayMode mode, Func<IReadOnlyList<MonitorInfo>> read,
        Func<string, bool, int> change, Action<int> sleep, string? expectedPath = null)
    {
        if (!Valid(mode) || string.IsNullOrWhiteSpace(id)) return null;
        string? identity = null;
        bool SameDevice(MonitorInfo screen)
        {
            identity ??= screen.StableId;
            expectedPath ??= screen.DevicePath;
            return identity.Equals(screen.StableId, StringComparison.OrdinalIgnoreCase)
                && expectedPath.Equals(screen.DevicePath, StringComparison.OrdinalIgnoreCase);
        }
        var attempts = 0;
        var nextAttempt = 0;
        var accepted = false;
        // Allow a desktop to disappear briefly while the driver negotiates a new mode.
        for (var poll = 0; poll <= 12; poll++)
        {
            if (poll > 0) sleep(200);
            var screen = GameScreenReadiness.Unique(read(), id);
            if (screen is not { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } }) continue;
            if (!SameDevice(screen)) return null;
            if (accepted ? Matches(screen, mode) : DesktopSnapshot.AlreadyApplied(screen, mode, requirePrimary: false))
                return screen;
            if (attempts == 3 || poll < nextAttempt || poll == 12) continue;

            // CDS_TEST must succeed on the same display that will receive the write.
            if (change(screen.Name, true) != 0) return null;
            var target = GameScreenReadiness.Unique(read(), id);
            if (target is not { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } }
                || !string.Equals(target.Name, screen.Name, StringComparison.OrdinalIgnoreCase)) continue;
            if (!SameDevice(target) || change(target.Name, false) != 0) return null;
            accepted = true;
            attempts++;
            nextAttempt = poll + 4;
        }
        return null;
    }
}
