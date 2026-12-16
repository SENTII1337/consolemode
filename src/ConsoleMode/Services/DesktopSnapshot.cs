using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Capture the layout, primary screen and device names from the same Windows
/// inventory. Preferred EDID dimensions are never evidence of a current desktop mode.</summary>
internal sealed record DesktopSnapshot(IReadOnlyList<MonitorInfo> Screens, string Primary, List<LayoutEntry> Entries)
{
    public string Layout { get; } = DisplayIdentity.FormatLayout(Entries);

    public static DesktopSnapshot? Capture(IReadOnlyList<MonitorInfo> screens)
    {
        var primary = screens.FirstOrDefault(m => m.IsActive && m.IsPrimary);
        if (primary is null || screens.Count(m => m.IsPrimary && m.IsActive) != 1
            || screens.DistinctBy(m => m.Name, StringComparer.OrdinalIgnoreCase).Count() != screens.Count
            || screens.DistinctBy(m => m.StableId, StringComparer.OrdinalIgnoreCase).Count() != screens.Count)
            return null;
        var entries = new List<LayoutEntry>(screens.Count);
        foreach (var screen in screens)
        {
            if (string.IsNullOrWhiteSpace(screen.Name)) return null;
            var entry = screen.IsActive ? screen.ActiveLayout
                : new LayoutEntry(screen.Name, screen.MonitorId, screen.SerialNumber, 0, 0, 0, 0, 0, 0);
            if (entry is null || screen.IsActive && (entry.Width <= 0 || entry.Height <= 0)) return null;
            // Some drivers expose the CCD device path but no registry driver key.
            // A GDI number is especially likely to be reassigned during HDMI wake.
            if (string.IsNullOrWhiteSpace(entry.MonitorId) && !string.IsNullOrWhiteSpace(screen.DevicePath))
                entry = entry with { DevicePath = screen.DevicePath };
            entries.Add(entry);
        }
        return new DesktopSnapshot(screens, primary.Name, entries);
    }

    /// <summary>Preserve the pre-wake GDI names used in the backup. If the TV
    /// isn't listed yet, its saved ID will let restore find it after HDMI wakes.</summary>
    public MonitorRestoreContext Metadata(AppConfig resolved) => new()
    {
        OriginalPrimary = Primary,
        FocusWasInactive = !Screens.Any(m => m.IsActive && m.Matches(resolved.FocusMonitor)),
        FocusMonitor = resolved.FocusMonitor,
        HideMonitors = [.. resolved.HideMonitors],
        HideStrategy = resolved.HideStrategy
    };

    /// <summary>Bind any legacy display numbers to the devices present before the first change.</summary>
    public AppConfig PinIdentities(AppConfig saved) =>
        Remap(saved, id => GameScreenReadiness.Unique(Screens, id)?.StableId ?? id);

    public static AppConfig Resolve(AppConfig saved, IReadOnlyList<MonitorInfo> screens) =>
        Remap(saved, id => GameScreenReadiness.Unique(screens, id)?.Name ?? id);

    private static AppConfig Remap(AppConfig saved, Func<string, string> nameOf)
    {
        var focus = nameOf(saved.FocusMonitor);
        var hide = saved.HideMonitors.Select(nameOf)
            .Where(n => !string.Equals(n, focus, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var modes = new Dictionary<string, SavedDisplayMode>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, mode) in saved.MonitorModes) modes[nameOf(id)] = mode;
        return saved.WithMonitors(focus, hide, modes);
    }

    /// <summary>Skip the mode set only for an exact match on the current primary.
    /// Rate tolerance is for checking the driver's result after an explicit request.</summary>
    public static bool AlreadyApplied(MonitorInfo? screen, SavedDisplayMode requested, bool requirePrimary = true) =>
        screen is { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } mode }
        && (!requirePrimary || screen.IsPrimary)
        && (requested.Width == 0 || mode.Width == requested.Width)
        && (requested.Height == 0 || mode.Height == requested.Height)
        && DisplayRate.Matches(requested, mode.Frequency, mode.ExactRate, accepted: false);

    /// <summary>A missing or incomplete size is not a request to detach a monitor.</summary>
    public static bool CanRestore(IReadOnlyDictionary<string, Dictionary<string, string>> specs)
    {
        var hasActive = false;
        foreach (var (name, spec) in specs)
        {
            if (string.IsNullOrWhiteSpace(name)
                || !int.TryParse(spec.GetValueOrDefault("Width"), out var width)
                || !int.TryParse(spec.GetValueOrDefault("Height"), out var height)
                || width < 0 || height < 0 || (width == 0) != (height == 0)
                || (spec.TryGetValue("DisplayFrequency", out var rate) && (!int.TryParse(rate, out var hz) || hz < 0))
                || !DisplayRate.ReadBackup(spec, out var precise) || (precise.HasValue && width == 0)
                || (spec.TryGetValue("BitsPerPixel", out var bits) && (!int.TryParse(bits, out var bpp) || bpp < 0))
                || spec.ContainsKey("PositionX") != spec.ContainsKey("PositionY")
                || (spec.TryGetValue("PositionX", out var x) && (!int.TryParse(x, out _) || !int.TryParse(spec["PositionY"], out _)))
                || (spec.TryGetValue("DisplayOrientation", out var angle)
                    && (!int.TryParse(angle, out var o) || o is < 0 or > 3))) return false;
            if (width > 0) hasActive = true;
        }
        return hasActive;
    }
}

/// <summary>Bind the original screen names, IDs and modes to this session. Old
/// journals use the separate files. Never mix a new journal with a stale file.</summary>
internal sealed record SessionDisplays(string Layout, int Count, MonitorRestoreContext Context)
{
    public Dictionary<string, Dictionary<string, string>> ReadLayout()
    {
        if (string.IsNullOrWhiteSpace(Layout) || Layout.Length > RecoveryFile.LayoutBytes
            || Count <= 0 || Context is not { OriginalPrimary.Length: > 0, HideMonitors: not null }
            || Context.HideMonitors.Any(string.IsNullOrWhiteSpace))
            return [];
        var saved = DisplayIdentity.ParseLayout(Layout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        if (saved.Count != Count || !saved.TryGetValue(Context.OriginalPrimary, out var primary)
            || !int.TryParse(primary.GetValueOrDefault("Width"), out var width) || width <= 0
            || !DesktopSnapshot.CanRestore(saved)) return [];
        return saved;
    }
}
