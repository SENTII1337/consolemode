namespace ConsoleMode.Services;

/// <summary>Only optional work changes cadence. RTSS renders FPS and frame time itself.
/// Shortcuts, game detection and desktop recovery use independent timers.</summary>
internal readonly record struct GamingResources(bool LowResourceMode)
{
    // Keep the first display of data prompt, even in a short session.
    public const int FirstSampleMs = 1000;
    public int HardwareIntervalMs => LowResourceMode ? 3000 : 1000;

    public TimeSpan BatteryInterval(ControllerActivity activity) =>
        TimeSpan.FromSeconds(LowResourceMode && activity.SessionActive && !activity.Hints ? 60 : 30);

    public bool ReleaseHomeArt(ControllerActivity activity) =>
        LowResourceMode && activity.SessionActive && !activity.MainActive;
}
