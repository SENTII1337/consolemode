using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    internal LibraryPlayback? Playback { get; private set; }
    internal bool LibraryBusy => Playback?.Phase is GamePhase.Launching or GamePhase.Running;

    internal void LaunchLibraryGame(LibraryGame game, AppConfig config, CancellationToken token)
    {
        if (!ConsoleMenuSession.CanLaunch(State) || LibraryBusy)
            throw new InvalidOperationException(LocalizationService.Get("NativeMenuNotReady"));
        if (game.CustomId is { } id)
        {
            var app = config.CustomApps.FirstOrDefault(entry => entry.Id == id);
            if (app is null || LibraryGame.Custom(app, game.Name)?.Key != game.Key)
                throw new InvalidOperationException(LocalizationService.Get("LibraryMissing"));
            config.FullscreenMode = CustomApp.Mode;
            config.CustomAppPath = app.Path;
            config.CustomAppWorkingDirectory = app.WorkingDirectory;
            config.CustomAppLauncherMouse = app.LauncherMouse;
            var profile = GameProfiles.Find(config.GameProfiles, GameKey.Program(CustomApp.CleanPath(app.Path)));
            config.CustomAppArguments = GameLaunchOptions.Arguments(profile?.LaunchArguments) ?? app.Arguments;
            config.CustomAppWatchProcess = app.WatchProcess;
            LaunchFromConsoleMenu(config, token);
            _libraryProgram = true;
            return;
        }

        RequireGameScreen(State.FocusMonitorId ?? State.FocusMonitor ?? config.FocusMonitor, token: token);
        if (!SteamLibrary.Installed(game) || GameLaunchOptions.Target(game,
                GameProfiles.Find(config.GameProfiles, game.AppId)) is not { } target)
            throw new InvalidOperationException(LocalizationService.Get("LibraryMissing"));
        token.ThrowIfCancellationRequested();
        ProcessRunner.StartDetached(target);
        // A Playnite protocol hand-off alone cannot identify the game's process.
        Playback = game.AppId > 0 ? new LibraryPlayback(game, Environment.TickCount64, () => ProcessCatalog.IsRunning("steam")) : null;
        AppLog.Write($"evento=biblioteca acao=enviar destino={(game.AppId > 0 ? "steam" : "playnite")}");
    }

    /// <summary>Starts a launcher within the existing TV session without taking another desktop backup.</summary>
    public void LaunchFromConsoleMenu(AppConfig config, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!WindowsSession.Refresh()) throw new OperationCanceledException();
        if (!ConsoleMenuSession.CanLaunch(State) || LibraryBusy)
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

    internal bool LauncherMouseEnabled { get; private set; }
    internal string LauncherExecutable { get; private set; } = "";
    internal string LauncherDirectory { get; private set; } = "";
    private void StartLauncher(AppConfig config)
    {
        LauncherMouseEnabled = config.CustomAppLauncherMouse && config.FullscreenMode == CustomApp.Mode;
        LauncherExecutable = config.CustomAppPath;
        LauncherDirectory = string.IsNullOrWhiteSpace(config.CustomAppWorkingDirectory)
            ? Path.GetDirectoryName(config.CustomAppPath) ?? "" : config.CustomAppWorkingDirectory;
        // Both entry points just obtained a verified primary and its bounds from
        // RequireGameScreen. A second lookup by GDI number could target another TV.
        switch (config.FullscreenMode)
        {
            case "bigPicture":
                Launch.StartBigPicture();
                break;
            case "xboxMode":
                Launch.StartXbox();
                break;
            case "playnite":
                Launch.StartPlaynite();
                break;
            case CustomApp.Mode:
                State.CustomAppWatchName = CustomApp.WatchedProcess(config.CustomAppPath, config.CustomAppWatchProcess);
                AppLog.Write("evento=aplicativo_personalizado acao=iniciar");
                var images = string.IsNullOrWhiteSpace(config.CustomAppWatchProcess)
                    ? GogLaunchMetadata.Discover(config.CustomAppPath, config.CustomAppArguments, LauncherDirectory) : [];
                var started = DateTime.UtcNow.ToFileTimeUtc();
                State.CustomAppLaunchPid = Launch.StartCustomApp(config.CustomAppPath, config.CustomAppArguments, config.CustomAppWorkingDirectory);
                ReleaseCustomWatch();
                _customWatch = new CustomProcessWatch(started, ProcessCatalog.Ids, ProcessLifetime.Open, ProcessTree.Snapshot,
                    CustomApp.CleanPath(config.CustomAppPath), images);
                // A process named by hand is what counts; otherwise the app follows a launcher's hand-off by itself.
                State.CustomAppFollowChildren = images.Length == 0 && CustomApp.NormalizeProcessName(config.CustomAppWatchProcess).Length == 0;
                State.CustomAppHandedOff = false;
                break;
        }

        State.ModeLaunched = true;
        State.LaunchTime = DateTime.Now;
    }
}
