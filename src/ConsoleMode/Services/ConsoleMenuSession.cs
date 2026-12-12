using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Pure native-menu transitions: launcher bookkeeping changes, session restore data does not.</summary>
public static class ConsoleMenuSession
{
    public const string Mode = "consoleMenu";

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
