namespace ConsoleMode.Services;

/// <summary>A window and the process instance that owned it when the menu opened.</summary>
public readonly record struct ResumeWindowIdentity(nint Handle, uint ProcessId, long ProcessStartedTicks, string ProcessName);

/// <summary>Selection and stale-window checks shared by the resume action and its tests.</summary>
public static class GameResumeRules
{
    public static ResumeWindowIdentity? Select(IEnumerable<ResumeWindowIdentity> windows, nint foreground, uint ownProcessId)
    {
        var candidates = windows.Where(w => IsValid(w) && w.ProcessId != ownProcessId && !IsRockstarLauncher(w.ProcessName)).ToList();
        foreach (var window in candidates)
            if (string.Equals(window.ProcessName, "RDR2", StringComparison.OrdinalIgnoreCase)) return window;
        foreach (var window in candidates)
            if (window.Handle == foreground) return window;
        return null;
    }

    public static bool IsSameWindow(ResumeWindowIdentity saved, ResumeWindowIdentity current) =>
        saved.Handle == current.Handle && IsSameProcess(saved, current);

    /// <summary>A game may replace its HWND without replacing the process instance that owns it.</summary>
    public static bool IsSameProcess(ResumeWindowIdentity saved, ResumeWindowIdentity current) =>
        IsValid(saved) && IsValid(current) && saved.ProcessId == current.ProcessId
        && saved.ProcessStartedTicks == current.ProcessStartedTicks
        && string.Equals(saved.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase);

    private static bool IsValid(ResumeWindowIdentity window) =>
        window.Handle != 0 && window.ProcessId > 0 && window.ProcessStartedTicks > 0;

    private static bool IsRockstarLauncher(string name) =>
        name.Equals("PlayRDR2", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Launcher", StringComparison.OrdinalIgnoreCase)
        || name.Equals("LauncherPatcher", StringComparison.OrdinalIgnoreCase)
        || name.Equals("SocialClubHelper", StringComparison.OrdinalIgnoreCase);
}
