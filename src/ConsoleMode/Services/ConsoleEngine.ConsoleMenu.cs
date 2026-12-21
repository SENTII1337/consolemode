using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    /// <summary>Starts a launcher within the existing TV session without taking another desktop backup.</summary>
    public void LaunchFromConsoleMenu(AppConfig config, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!WindowsSession.Refresh()) throw new OperationCanceledException();
        if (!ConsoleMenuSession.CanLaunch(State))
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuNotReady"));
        if (!ConsoleMenuSession.IsExternalLauncher(config.FullscreenMode))
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuLauncherInvalid"));
        CustomApp.RequireAvailable(config);

        OnUi(NativeWindows.StopBigPictureExitWatch, cleanup: true);
        if (!ConsoleMenuSession.TryBeginLauncher(State, config.FullscreenMode))
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuNotReady"));
        try
        {
            RequireGameScreen(State.FocusMonitorId ?? State.FocusMonitor ?? config.FocusMonitor, token: token);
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
        ResetLauncherPointer();
        OnUi(NativeWindows.StopBigPictureExitWatch, cleanup: true);
        NativeWindows.ConsumeBigPictureExitRequest();
        if (!ConsoleMenuSession.TryReturnToMenu(State)) return;
        if (State.RunningGame.IsProgram)
        {
            if (History.Enabled) ObserveHistory(GameKey.None);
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
        ResetLauncherPointer();
        SetSteamLauncherMouse(config.SteamLauncherMouse);
        // Both entry points just obtained a verified primary and its bounds from
        // RequireGameScreen. A second lookup by GDI number could target another TV.
        switch (config.FullscreenMode)
        {
            case "bigPicture":
                _launcherPointer.BeginSteam(config.SteamLauncherMouse);
                Launch.StartBigPicture();
                break;
            case "xboxMode":
                Launch.StartXbox();
                break;
            case "playnite":
                Launch.StartPlaynite();
                break;
            case CustomApp.Mode:
                var recipe = LaunchService.PrepareCustomApp(config.CustomAppPath, config.CustomAppArguments, config.CustomAppWorkingDirectory);
                if (config.CustomAppLauncherMouse)
                    _launcherPointer.Direct(new(recipe.Executable, GogLaunchMetadata.PointerDirectory(recipe.Arguments, recipe.WorkingDirectory)));
                State.CustomAppWatchName = CustomApp.WatchedProcess(recipe.Executable, config.CustomAppWatchProcess);
                AppLog.Write("evento=aplicativo_personalizado acao=iniciar");
                var images = string.IsNullOrWhiteSpace(config.CustomAppWatchProcess)
                    ? GogLaunchMetadata.Discover(recipe.Executable, recipe.Arguments, recipe.WorkingDirectory) : [];
                var started = DateTime.UtcNow.ToFileTimeUtc();
                State.CustomAppLaunchPid = Launch.StartCustomApp(recipe);
                ReleaseCustomWatch();
                _customWatch = new CustomProcessWatch(started, ProcessCatalog.Ids, ProcessLifetime.Open, ProcessTree.Snapshot,
                    recipe.Executable, images);
                // A process named by hand is what counts; otherwise the app follows a launcher's hand-off by itself.
                State.CustomAppFollowChildren = images.Length == 0 && CustomApp.NormalizeProcessName(config.CustomAppWatchProcess).Length == 0;
                State.CustomAppHandedOff = false;
                break;
        }

        State.ModeLaunched = true;
        State.LaunchTime = DateTime.Now;
    }
}
