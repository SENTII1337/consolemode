namespace ConsoleMode.Services;

/// <summary>Home-button behavior, independent from launchers and other ways to start a session.</summary>
public static class ControllerHomeAction
{
    public const string Start = "start";
    public const string Show = "show";

    // Unknown or missing settings retain the existing session-start behavior.
    public static string Normalize(string? action) => action == Show ? Show : Start;

    public static bool ShowsMenu(string? action) => Normalize(action) == Show;

    /// <summary>Closing the menu keeps its configured controller shortcut available in the tray.</summary>
    public static bool KeepInTray(string? action, bool hasShortcut, bool isConsoleActive) =>
        isConsoleActive || ShowsMenu(action) && hasShortcut;

    public static bool ShouldWatch(string? action, bool hasShortcut, bool isCapturingShortcut, bool isConsoleActive) =>
        hasShortcut && !isCapturingShortcut && (ShowsMenu(action) || !isConsoleActive);
}
