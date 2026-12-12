using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    /// <summary>Starts a launcher within the existing TV session without taking another desktop backup.</summary>
    public void LaunchFromConsoleMenu(AppConfig config)
    {
        if (!ConsoleMenuSession.CanLaunch(State))
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuNotReady"));
        if (!ConsoleMenuSession.IsExternalLauncher(config.FullscreenMode))
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuLauncherInvalid"));
        if (config.FullscreenMode == CustomApp.Mode && CustomApp.ProblemText(config.CustomAppPath) is { } problem)
            throw new InvalidOperationException(problem);

        OnUi(NativeWindows.StopBigPictureExitWatch);
        if (!ConsoleMenuSession.TryBeginLauncher(State, config.FullscreenMode))
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuNotReady"));
        try
        {
            RequireGameScreen(State.FocusMonitorId ?? State.FocusMonitor ?? config.FocusMonitor);
            StartLauncher(config);
        }
        catch
        {
            ReturnToConsoleMenu();
            throw;
        }
    }

    /// <summary>Keeps the TV, display/audio layout and original restore journal while showing the native menu.</summary>
    public void ReturnToConsoleMenu()
    {
        if (!State.IsActive || !State.NativeMenuSession) return;
        OnUi(NativeWindows.StopBigPictureExitWatch);
        NativeWindows.ConsumeBigPictureExitRequest();
        if (!ConsoleMenuSession.TryReturnToMenu(State)) return;
        if (State.RunningGame.IsProgram)
        {
            EndGame(State.RunningGame);
            ResetGameProfileState();
        }
        ReleaseCustomWatch();
        AppLog.Write("Sessão: voltando ao menu do Console Mode sem restaurar a mesa");
    }

    private string LauncherExitResult()
    {
        if (!State.NativeMenuSession) return "exit";
        ReturnToConsoleMenu();
        return "menu";
    }

    private void StartLauncher(AppConfig config)
    {
        var focus = State.FocusMonitor ?? config.FocusMonitor;
        switch (config.FullscreenMode)
        {
            case "bigPicture":
                Thread.Sleep(400);
                Monitors.UpdateFocusRect(focus, State, true);
                Launch.StartBigPicture();
                break;
            case "xboxMode":
                Launch.StartXbox();
                break;
            case "playnite":
                Thread.Sleep(400);
                Monitors.UpdateFocusRect(focus, State, true);
                Launch.StartPlaynite();
                break;
            case CustomApp.Mode:
                Thread.Sleep(400);
                Monitors.UpdateFocusRect(focus, State, true);
                State.CustomAppWatchName = CustomApp.WatchedProcess(config.CustomAppPath, config.CustomAppWatchProcess);
                AppLog.Write($"Start: aplicativo personalizado {CustomApp.CleanPath(config.CustomAppPath)}, acompanhando o processo {State.CustomAppWatchName}");
                var started = DateTime.UtcNow.ToFileTimeUtc();
                State.CustomAppLaunchPid = Launch.StartCustomApp(config.CustomAppPath, config.CustomAppArguments);
                ReleaseCustomWatch();
                _customWatch = new CustomProcessWatch(started, ProcessCatalog.Ids, ProcessLifetime.Open, ProcessTree.Snapshot,
                    CustomApp.CleanPath(config.CustomAppPath));
                // A process named by hand is what counts; otherwise the app follows a launcher's hand-off by itself.
                State.CustomAppFollowChildren = CustomApp.NormalizeProcessName(config.CustomAppWatchProcess).Length == 0;
                State.CustomAppHandedOff = false;
                break;
        }

        State.ModeLaunched = true;
        State.LaunchTime = DateTime.Now;
    }
}
