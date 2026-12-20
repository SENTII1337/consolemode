using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Pure native-menu transitions: launcher bookkeeping changes, session restore data does not.</summary>
public static class ConsoleMenuSession
{
    public const string Mode = "consoleMenu";

    // The full-screen native Home remains visible in a session. Live picture, sound and
    // limiter changes belong to the session panel, not to the next session's setup.
    internal static bool CanOpenPicker(string? key, bool active, bool native) =>
        !active || native && key is "launch" or "language" or "controllerlayout" or "introstyle" or "startpage";

    // A launcher that died before creating a window has no window-exit hook.
    // Allow slow updates and hand-offs, then require two absent process samples.
    internal static bool LostBeforeWindow(ConsoleRuntimeState state, DateTime now, Func<bool> launcherRunning)
    {
        if (state.HasAppeared || state.FullscreenMode is not ("bigPicture" or "playnite")
            || state.LaunchTime is not { } started || now - started < TimeSpan.FromSeconds(90)) return false;
        if (launcherRunning()) state.AbsenceCount = 0;
        else state.AbsenceCount++;
        return state.AbsenceCount >= 2;
    }

    public static bool CanLaunch(ConsoleRuntimeState state) =>
        state.IsActive && state.NativeMenuSession && !state.RestoreInProgress && state.FullscreenMode == Mode;

    public static bool IsExternalLauncher(string? mode) => mode is "bigPicture" or "playnite" or "xboxMode" or CustomApp.Mode;

    public static bool TryBeginLauncher(ConsoleRuntimeState state, string mode)
    {
        if (!CanLaunch(state) || !IsExternalLauncher(mode)) return false;
        ResetLauncher(state);
        state.FullscreenMode = mode;
        return true;
    }

    public static bool TryReturnToMenu(ConsoleRuntimeState state)
    {
        if (!state.IsActive || !state.NativeMenuSession || state.RestoreInProgress) return false;
        ResetLauncher(state);
        state.FullscreenMode = Mode;
        return true;
    }

    private static void ResetLauncher(ConsoleRuntimeState state)
    {
        state.ShouldExit = false;
        state.SteamMoved = false;
        state.MoveCount = 0;
        state.HasAppeared = false;
        state.ModeLaunched = false;
        state.LaunchTime = null;
        state.AbsenceCount = 0;
        state.CachedBigPictureHandle = 0;
        state.CachedLauncherProcessId = 0;
        state.PlayniteLastHiddenCheck = null;
        state.BigPictureWatchActive = false;
        state.CachedXboxHandle = 0;
        state.PlayniteWindowMissingSince = null;
        state.PlayniteWindow = 0;
        state.PlayniteWindowPutAway = false;
        state.CustomAppWatchName = "";
        state.CustomAppGoneSince = null;
        state.CustomAppTimeoutLogged = false;
        state.CustomAppLaunchPid = null;
        state.CustomAppFollowChildren = false;
        state.CustomAppHandedOff = false;
    }
}
