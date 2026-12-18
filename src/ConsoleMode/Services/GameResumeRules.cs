namespace ConsoleMode.Services;

/// <summary>A window and the process instance that owned it when the menu opened.</summary>
public readonly record struct ResumeWindowIdentity(nint Handle, uint ProcessId, long ProcessStartedTicks, string ProcessName);

/// <summary>Selection and stale-window checks shared by the resume action and its tests.</summary>
public static class GameResumeRules
{
    public static ResumeWindowIdentity? Select(IEnumerable<ResumeWindowIdentity> windows, nint foreground, uint ownProcessId)
    {
        ResumeWindowIdentity? rdr2 = null;
        var launcher = false;
        foreach (var window in windows)
        {
            if (!IsValid(window) || window.ProcessId == ownProcessId || IsSteamOverlay(window.ProcessName)) continue;
            if (window.Handle == foreground)
            {
                if (!IsRockstarLauncher(window.ProcessName)) return window;
                launcher = true;
            }
            if (string.Equals(window.ProcessName, "RDR2", StringComparison.OrdinalIgnoreCase)) rdr2 ??= window;
        }
        // Only a known Rockstar launcher is a reason to redirect to a different window.
        return launcher ? rdr2 : null;
    }

    public static bool IsSteamOverlay(string? name) =>
        string.Equals(name, "GameOverlayUI", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "GameOverlayUI64", StringComparison.OrdinalIgnoreCase);

    public static bool IsSameWindow(ResumeWindowIdentity saved, ResumeWindowIdentity current) =>
        saved.Handle == current.Handle && IsSameProcess(saved, current);

    /// <summary>A game may replace its HWND without replacing the process instance that owns it.</summary>
    public static bool IsSameProcess(ResumeWindowIdentity saved, ResumeWindowIdentity current) =>
        IsValid(saved) && IsValid(current) && saved.ProcessId == current.ProcessId
        && saved.ProcessStartedTicks == current.ProcessStartedTicks
        && string.Equals(saved.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase);

    private static bool IsValid(ResumeWindowIdentity window) =>
        window.Handle != 0 && window.ProcessId > 0 && window.ProcessStartedTicks > 0;

    internal static bool IsRockstarLauncher(string name) =>
        name.Equals("PlayRDR2", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Launcher", StringComparison.OrdinalIgnoreCase)
        || name.Equals("LauncherPatcher", StringComparison.OrdinalIgnoreCase)
        || name.Equals("SocialClubHelper", StringComparison.OrdinalIgnoreCase);
}
