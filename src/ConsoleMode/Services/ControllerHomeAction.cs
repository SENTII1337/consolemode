namespace ConsoleMode.Services;

/// <summary>Home-button behavior, independent from launchers and other ways to start a session.</summary>
public static class ControllerHomeAction
{
    public const string Start = "start";
    public const string Show = "show";

    // Unknown or missing settings retain the existing session-start behavior.
    public static string Normalize(string? action) => action == Show ? Show : Start;

    public static bool ShowsMenu(string? action) => Normalize(action) == Show;

    // Keep an explicit way to undo the Game Bar change after clearing or remapping Home.
    public static bool CanToggleShortPress(ushort home, bool enabled) => enabled || home == ControllerShortcuts.Guide;

    public static bool ShortPressActive(ushort home, bool enabled) => enabled && home == ControllerShortcuts.Guide;

    internal static bool SaveShortPress(bool enabled, bool guideOpensGameBar, Action<bool> setGameBar, Func<bool> save)
    {
        if (guideOpensGameBar == !enabled) return save();
        setGameBar(!enabled);
        var saved = false;
        try { return saved = save(); }
        finally
        {
            if (!saved) setGameBar(guideOpensGameBar);
        }
    }

    /// <summary>Closing the menu keeps its configured controller shortcut available in the tray.</summary>
    public static bool KeepInTray(string? action, bool hasShortcut, bool isConsoleActive) =>
        isConsoleActive || ShowsMenu(action) && hasShortcut;

    public static bool ShouldWatch(string? action, bool hasShortcut, bool isCapturingShortcut, bool isConsoleActive) =>
        hasShortcut && !isCapturingShortcut && (ShowsMenu(action) || !isConsoleActive);
}
