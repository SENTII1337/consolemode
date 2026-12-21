using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    public ConsoleRuntimeState State { get; } = new();
    private readonly SessionLifecycle _session = new(AppLog.Write);
    public MonitorService Monitors { get; } = new();
    public AudioService Audio { get; } = new();
    private AudioWatch? _audioWatch;
    private CustomProcessWatch? _customWatch;
    private bool _libraryProgram;
    public RtssService Rtss { get; } = new();
    internal PlayHistory History { get; } = new(Path.Combine(AppPaths.DataDir, "library-history.json"),
        ex => AppLog.Write($"evento=historico falha={ex.GetType().Name}"));
    public LaunchService Launch { get; } = new();
    public VideoFeaturesService Video { get; } = new();
    public TvControlService Tv { get; } = new();
    public Rdr2DisplayService Rdr2 { get; } = new(() => new Rdr2DisplaySync(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Rockstar Games", "Red Dead Redemption 2", "Settings", "system.xml"),
        Path.Combine(AppPaths.DataDir, "rdr2_video_backup.json"), () => ProcessCatalog.IsRunning("RDR2")));
    public FocusModeService FocusMode { get; } = new();
    internal PowerPlanSession PowerPlan { get; } = new(Path.Combine(AppPaths.DataDir, "power-plan.json"),
        PowerSchemes.Read, PowerSchemes.SwitchIfCurrent, ex => AppLog.Write($"evento=energia falha={ex.GetType().Name}"));
    private SessionRecovery? _recovery;
    private SessionJournal? _journal;
    private SessionRecovery Recovery => _recovery ??= new SessionRecovery(AppPaths.SessionJournalFile,
        AppPaths.BackupMonitorConfig, AppPaths.BackupMonitorMeta, AppPaths.BackupAudioFile);
    public bool DesktopRestorePending => Recovery.Pending;
    public bool RestoreHadErrors { get; private set; }
    private readonly object _iconGate = new();
    private long _iconGeneration;

    public void ArchivePendingDesktop()
    {
        if (State.IsActive || State.RestoreInProgress) throw new InvalidOperationException(LocalizationService.Get("AlreadyConsoleActive"));
        if (Recovery.Archive() is { } folder) AppLog.Write($"Recuperação: cópia anterior preservada em {folder}");
    }

    public const string AudioOnConnectId = "__on_connect__";

    /// <summary>
    /// Runs an action on the UI thread and waits for it. The black curtain windows and the
    /// Big Picture SetWinEventHook both need a thread that pumps messages; Start/Tick don't.
    /// </summary>
    internal Func<Action, bool, bool>? UiInvoker { get; set; }

    private bool OnUi(Action action, bool cleanup = false)
    {
        if (!WindowsSession.IsInteractive) return false;
        if (UiInvoker is not null) return UiInvoker(action, cleanup);
        action();
        return true;
    }

    // Cleanup can outlive a temporarily blocked UI queue. Report a missed deadline
    // to the restore steps while keeping the cleanup queued for when the UI resumes.
    private void CleanupOnUi(Action action)
    {
        if (!OnUi(action, cleanup: true))
            throw new InvalidOperationException("A interface não confirmou a restauração a tempo.");
    }

    /// <param name="confirmScreen">
    /// Optional safety net, called once the screens are switched and before anything is launched.
    /// Receives the game screen bounds and returns false when nobody confirmed they can see it;
    /// Start then throws <see cref="OperationCanceledException"/> so the caller restores the setup.
    /// </param>
    public void Start(AppConfig config, Func<ScreenRect?, bool>? confirmScreen = null, CancellationToken token = default)
    {
        if (!WindowsSession.Refresh()) throw new OperationCanceledException();
        if (State.IsActive) throw new InvalidOperationException(LocalizationService.Get("AlreadyConsoleActive"));
        _session.MoveTo(SessionPhase.Preparing);
        try
        {
            Prepare(config, confirmScreen, token);
            History.Configure(config.Library.HistoryEnabled);
            _session.MoveTo(SessionPhase.Active);
        }
        catch
        {
            _session.MoveTo(SessionPhase.Failed);
            throw;
        }
    }

    private void Prepare(AppConfig config, Func<ScreenRect?, bool>? confirmScreen, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (DisplayTrialPending)
            throw new InvalidOperationException(LocalizationService.Get("VideoRestorePending", LocalizationService.Get("RestoreSetup")));
        if (!Recovery.CanStart())
            throw new InvalidOperationException(LocalizationService.Get("DesktopRestorePending", LocalizationService.Get("RestoreSetup")));
        // Before anything changes on screen: a custom app that can't be launched blocks the start.
        CustomApp.RequireAvailable(config);
        // Even a failed pairing can make the TV appear as an active display.
        // Take the backup before any command that can wake the HDMI sink.
        var desktop = Monitors.SaveBackup();
        var saved = desktop.PinIdentities(config);
        config = DesktopSnapshot.Resolve(saved, desktop.Screens);
        AppLog.Write($"Start: foco={config.FocusMonitor}, esconder={string.Join('+', config.HideMonitors)}, estratégia={config.HideStrategy}, modo={config.FullscreenMode}");

        State.FocusMonitor = config.FocusMonitor;
        State.FocusMonitorId = saved.FocusMonitor;
        State.FocusMonitorRect = null;
        State.HideMonitors = [.. config.HideMonitors];
        State.HideStrategy = config.HideStrategy;
        State.FullscreenMode = config.FullscreenMode;
        State.NativeMenuSession = config.FullscreenMode == ConsoleMenuSession.Mode;
        State.CloseSteamOnRestore = config.CloseSteamOnRestore;
        State.AudioDeviceId = null; // Only a switch that actually succeeded belongs here.
        State.AudioAutoSwitch = config.AudioAutoSwitch;
        _audioWatch = null;
        State.ShouldExit = false;
        State.SteamMoved = false;
        State.MoveCount = 0;
        State.HasAppeared = false;
        State.ModeLaunched = false;
        State.LaunchTime = null;
        State.AbsenceCount = 0;
        State.CachedBigPictureHandle = 0;
        State.CachedLauncherProcessId = 0;
        State.PlayniteLastHiddenCheck = null;
        State.PlayniteWindowMissingSince = null;
        State.PlayniteWindow = 0;
        State.PlayniteWindowPutAway = false;
        State.CustomAppWatchName = "";
        State.CustomAppGoneSince = null;
        State.CustomAppTimeoutLogged = false;
        State.CustomAppLaunchPid = null;
        State.CustomAppFollowChildren = false;
        State.CustomAppHandedOff = false;
        State.CachedXboxHandle = 0;
        State.BigPictureWatchActive = false;
        State.FpsLimit = 0;
        State.RtssBackup = null;
        State.RtssLimitApplied = false;
        State.GameProfiles = [.. config.GameProfiles];
        ResetGameProfileState();
        OnUi(NativeWindows.StopBigPictureExitWatch, cleanup: true);

        // Before any screen changes: Windows may reshuffle the icons once the primary moves.
        lock (_iconGate) _iconGeneration++;
        State.DesktopIcons = config.RestoreDesktopIcons ? DesktopIcons.Read() : null;
        if (State.DesktopIcons is not null) AppLog.Write($"Ícones da área de trabalho: {State.DesktopIcons.Count} posições salvas");
        // The clean look of a console (issue #210): only icons that are showing get hidden, so only those come back.
        // Decided here, hidden only once the journal says so (below): a crash in between can never leave them hidden
        // with nothing to bring them back, and showing icons that are already showing changes nothing.
        State.DesktopIconsHidden = config.HideDesktopIcons && DesktopIcons.IsHidden() == false;

        // Also before the screens change: where the pointer goes back to (issue #172).
        State.ParkPointer = config.ParkPointer;
        State.PointerParks = 0;
        State.LastPointerPark = null;
        State.PointerBefore = config.ParkPointer ? MousePointer.Position() : null;

        // Even waking the TV can make HDMI the default. The settings page may have an old snapshot.
        var audioBefore = Audio.Snapshot(includeAllRoles: true);

        var meta = desktop.Metadata(config);
        var displays = new SessionDisplays(desktop.Layout, desktop.Entries.Count, meta);
        if (displays.ReadLayout().Count == 0)
            throw new InvalidOperationException(LocalizationService.Get("DesktopSnapshotUnavailable"));
        State.FocusWasInactive = meta.FocusWasInactive;
        State.OriginalPrimary = meta.OriginalPrimary;
        Monitors.SaveBackupMeta(meta);

        // Before the desk changes: if the app dies before the restore, the next start undoes the session from this
        // file. Without it there would be no way back after a crash, so the session doesn't start at all.
        var journal = new SessionJournal
        {
            StartedAt = DateTime.Now,
            FullscreenMode = config.FullscreenMode,
            Displays = displays,
            BigPictureLaunched = false,
            BackupAudioId = audioBefore?.DefaultId,
            BackupAudioDefaults = audioBefore?.Defaults,
            DesktopIcons = State.DesktopIcons,
            DesktopIconsHidden = State.DesktopIconsHidden,
            PointerX = State.PointerBefore?.X,
            PointerY = State.PointerBefore?.Y
        };
        token.ThrowIfCancellationRequested();
        try { SessionJournal.Write(AppPaths.SessionJournalFile, journal); }
        catch (Exception ex)
        {
            AppLog.Write($"Diário da sessão: não foi possível gravar: {ex.Message}; a sessão não começa");
            throw new InvalidOperationException(LocalizationService.Get("SessionJournalFailed", ex.Message));
        }

        State.BackupAudioId = audioBefore?.DefaultId;
        State.BackupAudioDefaults = audioBefore?.Defaults;
        _journal = journal;
        State.Tv = null;
        State.IsActive = true;

        token.ThrowIfCancellationRequested();
        // From here a failed wake or pairing rolls the desktop back too. Never
        // send a standby command to a device that failed preparation.
        var screens = desktop.Screens;
        if (config.Tv is { IsEnabled: true } tv)
        {
            tv.SamsungMonitorId = saved.FocusMonitor;
            Tv.TurnOn(tv, token);
            State.Tv = tv;
            screens = Monitors.CurrentLayout();
            config = FollowFocusRename(saved, config, screens);
        }
        token.ThrowIfCancellationRequested();
        var focusInfo = GameScreenReadiness.Unique(screens, saved.FocusMonitor);

        if (State.DesktopIconsHidden)
            AppLog.Write(DesktopIcons.SetHidden(true) is null
                ? "Ícones da área de trabalho: não foi possível esconder"
                : "Ícones da área de trabalho: escondidos durante a sessão");

        if (!string.IsNullOrWhiteSpace(State.BackupAudioId))
            AtomicFile.WriteText(AppPaths.BackupAudioFile, State.BackupAudioId);

        if (focusInfo is not { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } })
        {
            // Never hide the other screens while the game screen is still dark.
            if (!Monitors.EnsureActive(saved.FocusMonitor, token))
            {
                AppLog.Write($"Start: {config.FocusMonitor} não ativou; restaurando");
                throw new InvalidOperationException(LocalizationService.Get("GameScreenDidNotTurnOn"));
            }
        }

        var ready = RequireGameScreen(saved.FocusMonitor, makePrimary: true, token: token);
        config = FollowFocusRename(saved, config, ready.Screens);
        // Keep the offline picker populated for a newly attached TV. Don't
        // enumerate every resolution of every other desktop screen at launch.
        if (State.FocusWasInactive) Monitors.RememberDisplayModes(ready.Monitor);

        var hideNow = DisplayPreferences.ActiveToHide(saved, ready);
        token.ThrowIfCancellationRequested();
        if (hideNow.Count > 0 && config.HideStrategy != "blackCurtain")
        {
            switch (config.HideStrategy)
            {
                case "disconnect":
                    Monitors.DisableWindows(hideNow);
                    break;
                case "turnOff":
                    Monitors.DisableDdc(hideNow);
                    MonitorService.WaitForDisplay(400, token);
                    break;
            }
            ready = RequireGameScreen(saved.FocusMonitor, makePrimary: true,
                disconnecting: config.HideStrategy == "disconnect" ? saved.HideMonitors : null, token: token);
            config = FollowFocusRename(saved, config, ready.Screens);
        }

        if (config.MonitorModes.TryGetValue(config.FocusMonitor, out var mode))
        {
            Monitors.ApplyFocusMode(saved.FocusMonitor, mode, token: token, expectedPath: ready.Monitor.DevicePath);
            ready = RequireGameScreen(saved.FocusMonitor, makePrimary: true, token: token);
            config = FollowFocusRename(saved, config, ready.Screens);
        }

        token.ThrowIfCancellationRequested();
        // A disconnected TV may only be available for a pending restore after it wakes.
        if (Video.HdrRestorePending) Video.RestoreHdr(State);
        if (config.HdrEnable && !Video.HdrRestorePending)
            Video.SetHdr(ready.Monitor.Name, true, State, ready.Monitor.DevicePath);
        if (config.VrrEnable) Video.EnableVrr(State);

        Monitors.ClearCache();
        Audio.ClearCache();

        token.ThrowIfCancellationRequested();
        _audioWatch = !CanSwitchAudio ? null : AudioWatch.Create(audioBefore, State.AudioAutoSwitch, config.AudioDeviceId,
            config.AudioDeviceName, ready.Monitor.MonitorName, Environment.TickCount64);
        TickAudio();
        // Windows itself may have switched roles during wake or HDMI negotiation.
        // Record its settled choice when no explicit output was set.
        if (journal.SessionAudio is null && journal.BackupAudioDefaults is not null)
            RememberSessionAudio(AudioService.ReadRoles());

        // Build curtains only after mode and HDR changes have settled, using
        // fresh physical IDs and bounds. Earlier positions may now cover the TV.
        var curtains = config.HideStrategy == "blackCurtain" && saved.HideMonitors.Count > 0;
        if (confirmScreen is not null || curtains)
        {
            // HDR and HDMI changes can cause another renumbering.
            ready = RequireGameScreen(saved.FocusMonitor, token: token);
            if (mode is not null && !GameDisplayMode.Matches(ready.Monitor, mode))
                throw MonitorService.ModeUnavailable(mode);
            if (curtains) ShowCurtains(saved, ready);
            token.ThrowIfCancellationRequested();
            if (confirmScreen is not null) _session.MoveTo(SessionPhase.Confirming);
            if (confirmScreen is not null && !confirmScreen(ready.Bounds))
            {
                AppLog.Write("Start: tela de jogo não confirmada; restaurando");
                throw new OperationCanceledException(LocalizationService.Get("GameScreenNotConfirmed"));
            }
        }

        token.ThrowIfCancellationRequested();
        if (config.FpsLimit > 0 && Rtss.IsReady)
        {
            var rtss = Rtss.SetLimit(config.FpsLimit, State);
            if (!rtss.Success && !string.IsNullOrWhiteSpace(rtss.Message))
                AppLog.Write(rtss.Message);
        }

        token.ThrowIfCancellationRequested();
        PowerPlan.Begin(config.SessionPowerPlan);
        if (PowerPlan.Skipped) AppLog.Write("evento=energia acao=alteracao_nao_confirmada");
        token.ThrowIfCancellationRequested();
        Rtss.BeginOverlay(config.FpsOverlay, config.FpsOverlayLayout, config.LowResourceMode);

        if (config.FocusModeEnabled) OnUi(() => FocusMode.Prepare());
        ready = RequireGameScreen(saved.FocusMonitor, token: token);
        config = FollowFocusRename(saved, config, ready.Screens);
        if (mode is not null && !GameDisplayMode.Matches(ready.Monitor, mode))
            throw MonitorService.ModeUnavailable(mode);
        // Big Picture may launch RDR2 later, without a game selection in Console Mode.
        token.ThrowIfCancellationRequested();
        Rdr2.Prepare(ready.Monitor.ActiveLayout, GameProfiles.Find(config.GameProfiles, 1174180)?.Mode);

        token.ThrowIfCancellationRequested();
        if (State.NativeMenuSession)
            AppLog.Write("Start: menu do Console Mode na tela de jogo; aguardando escolha do launcher");
        else
        {
            StartLauncher(config);
            if (config.FullscreenMode == "bigPicture")
            {
                journal.BigPictureLaunched = true;
                try { SessionJournal.Write(AppPaths.SessionJournalFile, journal); }
                catch (Exception ex) { AppLog.Write($"Diário da sessão: não foi possível registrar a abertura do Steam: {ex.Message}"); }
            }
        }
        Monitors.ClearCache();
        if (!token.IsCancellationRequested) State.Tv?.SamsungWake?.Arm(ready.Monitor);
    }

    public string Tick(CancellationToken token = default)
    {
        if (!WindowsSession.IsInteractive) return "running";
        if (!State.IsActive) return "inactive";
        if (State.ShouldExit) return "exit";

        RefreshSteamLauncherPointer();

        _placementChecked = false;
        var mode = State.FullscreenMode;
        if (mode == ConsoleMenuSession.Mode)
        {
            TickAudio();
            var current = TickGameProfile(token);
            if (LibraryBusy && Playback is { } launch)
            {
                var previous = launch.Phase;
                var now = launch.Observe(current?.SteamAppId, Environment.TickCount64);
                if (previous != now)
                {
                    AppLog.Write($"evento=biblioteca fase={now}");
                    return "library";
                }
            }
            return "running";
        }
        if (mode == "xboxMode")
        {
            TickAudio();
            TickGameProfile(token);
            TickPointer();
            return "running";
        }

        if (mode == CustomApp.Mode)
        {
            if (IsCustomAppExit()) return LauncherExitResult();
            TickAudio();
            TickGameProfile(token);
            TickPointer();
            return "running";
        }

        if (ConsoleMenuSession.LostBeforeWindow(State, DateTime.Now,
            mode == "playnite" ? PlayniteRunning : SteamSession.IsRunning))
        {
            AppLog.Write($"evento=launcher modo={mode} estado=encerrado_antes_da_janela");
            return LauncherExitResult() == "menu" ? "menuLost" : "launcherLost";
        }
        if (IsExitSignaled())
        {
            AppLog.Write("Loop: saída do modo tela cheia detectada");
            return LauncherExitResult();
        }

        if (!State.HasAppeared && !string.IsNullOrWhiteSpace(State.FocusMonitor))
        {
            var handles = Launch.GetFullscreenHandles(mode);
            if (handles.Length > 0)
            {
                var focusRect = PlacementBounds();
                var bpHandle = handles[0];
                var bpArea = NativeWindows.GetWindowArea(bpHandle);
                var onFocus = focusRect is not null &&
                              NativeWindows.IsWindowCenterOnRect(bpHandle, focusRect.X, focusRect.Y, focusRect.Width, focusRect.Height);

                if (!onFocus && State.MoveCount < 8)
                {
                    MoveToFocus(handles, focusRect);
                    State.MoveCount++;
                    State.SteamMoved = true;
                    if (focusRect is not null)
                        onFocus = NativeWindows.IsWindowCenterOnRect(bpHandle, focusRect.X, focusRect.Y, focusRect.Width, focusRect.Height);
                }

                // Out of move attempts: watch the window where it is, or closing it would never restore.
                if (!onFocus && State.MoveCount >= 8)
                {
                    if (State.MoveCount == 8)
                    {
                        AppLog.Write("Loop: janela do modo tela cheia não chegou na tela de jogo; acompanhando mesmo assim");
                        State.MoveCount++;
                    }
                    onFocus = true;
                }

                if (bpArea > 200000 && onFocus)
                {
                    foreach (var h in handles)
                    {
                        if (NativeWindows.GetWindowArea(h) <= 200000) continue;
                        if (!LaunchService.TrackLauncher(State, h)) continue;
                        if (mode == "playnite") State.PlayniteWindow = h;
                        State.HasAppeared = true;
                        OnUi(() => State.BigPictureWatchActive = NativeWindows.StartBigPictureExitWatch(h));
                        break;
                    }
                }
            }
        }

        TickAudio();
        TickGameProfile(token);
        TickPointer();
        return "running";
    }

    private static bool PlayniteRunning() => ProcessCatalog.IsRunning("Playnite.FullscreenApp");

    public int PollDelayMs()
    {
        if (Playback?.Phase == GamePhase.Launching) return 1500;
        if (State.FullscreenMode is ConsoleMenuSession.Mode or "xboxMode") return 5000;
        if (State.FullscreenMode == CustomApp.Mode && State.CustomAppTimeoutLogged && !State.HasAppeared) return 5000;
        if (!State.HasAppeared) return 1500;
        if (_audioWatch is not null) return 4000;
        return 2000;
    }

    public void Stop()
    {
        if (State.RestoreInProgress) return;
        Restore(automatic: false);
    }

    private bool Restore(bool automatic)
    {
        if (!WindowsSession.Refresh()) return false;
        ResetLauncherPointer();
        _session.MoveTo(SessionPhase.Restoring);
        var finished = false;
        try
        {
            bool restored;
            if (State.IsActive)
            {
                RestoreActiveSession(interrupted: false);
                restored = !DesktopRestorePending && !RestoreHadErrors;
            }
            else restored = RecoverInterruptedSession(automatic);
            finished = !DesktopRestorePending && !RestoreHadErrors;
            return restored;
        }
        finally { _session.MoveTo(finished ? SessionPhase.Desktop : SessionPhase.Failed); }
    }

    private void RestoreActiveSession(bool interrupted)
    {
        State.RestoreInProgress = true;
        Recovery.BeginRestore();
        RestoreHadErrors = false;
        var steps = new RestoreSteps(AppLog.Write, WindowsSession.Refresh);
        AppLog.Write("Stop-ConsoleMode: iniciando restauração");
        try
        {
            steps.Run("sobreposição", Rtss.StopOverlay);
            steps.Run("histórico", History.Stop);
            steps.Run("RDR2", () => Rdr2.RequestRestore());
            if (!interrupted)
            {
                if (State.ModeLaunched) steps.Run("Steam", CloseSteamForRestore);
                steps.Run("JoyChromium", ReturnJoyChromiumToWindow);
            }
            steps.Run("cortinas", () => CleanupOnUi(BlackCurtain.Close));
            steps.Run("HDR", () => Video.RestoreHdr(State));
            steps.Run("VRR", Video.RestoreVrr);
            // Steam already waits for its own window. The display backend verifies
            // the actual layout and waits only for outstanding changes.
            var targets = _journal?.AudioRestoreTargets ?? State.BackupAudioDefaults;
            if (_journal is { SessionAudio: not null } journal && targets is not null)
            {
                var filtered = targets.RestoreTargets(journal.SessionAudio, Audio.Snapshot(includeAllRoles: true),
                    journal.PendingAudio);
                if (filtered != targets)
                {
                    targets = journal.AudioRestoreTargets = filtered;
                    steps.Run("diário de áudio", () => SessionJournal.Write(AppPaths.SessionJournalFile, journal));
                    AppLog.Write("evento=audio acao=preservar_escolha_externa");
                }
            }
            steps.RestoreDisplays(() => Monitors.RestoreBackup(State, _journal?.Displays));
            var audioRestored = steps.Run("áudio", () => Audio.Restore(State.BackupAudioId, targets));
            var iconsRestored = !State.DesktopIconsHidden || steps.Run("ícones", () =>
            {
                if (DesktopIcons.SetHidden(false) is null)
                    throw new InvalidOperationException("não foi possível mostrar os ícones de novo");
                AppLog.Write("Ícones da área de trabalho: visíveis de novo");
            });
            if (steps.ScreensRestored && State.DesktopIcons is { Count: > 0 } icons)
                _ = RestoreDesktopIconsLaterAsync(icons);
            steps.Run("ponteiro", ReturnPointer);
            steps.Run("RTSS", () => Rtss.Restore(State));
            steps.Run("plano de energia", PowerPlan.Restore);
            Monitors.ClearCache();
            Audio.ClearCache();
            if (State.Tv is { IsEnabled: true, HasRestoreStep: true, Provider: not TvControlConfig.Samsung } tv)
                steps.RestoreTv(() => Tv.Restore(tv));
            steps.Run("diário", () => Recovery.Finish(steps.ScreensRestored && iconsRestored && audioRestored));
            AppLog.Write(DesktopRestorePending
                ? "Diário da sessão: mantido, a restauração não foi confirmada"
                : "Stop-ConsoleMode: restauração da mesa concluída");
        }
        finally
        {
            steps.Run("notificações", () => CleanupOnUi(() => FocusMode.Restore()));
            // The independent restore services also report failures through pending flags.
            // Wait for their results and for the desktop journal to close before standby.
            if (State.Tv is { HasRestoreStep: true, Provider: TvControlConfig.Samsung } samsung)
                steps.RestoreTv(() =>
                {
                    if (interrupted || steps.HadError || DesktopRestorePending || DisplayTrialPending
                        || Video.RestorePending || Rtss.RestorePending || PowerPlan.Pending
                        || Rdr2.IsRestorePending || FocusMode.LastErrorKey == "FocusModeRestoreFailed"
                        || samsung.SamsungWake?.HasRestoredDesktop(Monitors.CurrentLayout()) != true)
                    {
                        AppLog.Write("evento=tv acao=manter_ligada motivo=mesa_nao_confirmada");
                        return;
                    }
                    Tv.Restore(samsung);
                });
            State.RestoreInProgress = false;
            State.IsActive = false;
            State.NativeMenuSession = false;
            Playback = null;
            State.ShouldExit = false;
            State.Tv = null;
            State.SteamMoved = false;
            State.MoveCount = 0;
            State.HasAppeared = false;
            State.ModeLaunched = false;
            State.LaunchTime = null;
            State.AbsenceCount = 0;
            State.FocusMonitorRect = null;
            State.FocusMonitorId = null;
            State.OriginalPrimary = null;
            State.BackupAudioId = null;
            State.BackupAudioDefaults = null;
            _journal = null;
            State.FocusWasInactive = false;
            State.AudioDeviceId = null;
            State.AudioAutoSwitch = false;
            _audioWatch = null;
            State.CachedBigPictureHandle = 0;
            State.CachedLauncherProcessId = 0;
            State.PlayniteLastHiddenCheck = null;
            State.PlayniteWindow = 0;
            State.PlayniteWindowPutAway = false;
            State.PlayniteWindowMissingSince = null;
            State.CustomAppWatchName = "";
            ReleaseCustomWatch();
            State.CustomAppGoneSince = null;
            State.CustomAppTimeoutLogged = false;
            State.CustomAppLaunchPid = null;
            State.CustomAppFollowChildren = false;
            State.CustomAppHandedOff = false;
            State.CachedXboxHandle = 0;
            State.BigPictureWatchActive = false;
            State.FpsLimit = 0;
            State.RtssBackup = null;
            State.RtssLimitApplied = false;
            State.HdrApplied = false;
            State.HdrTurnedOffByUser = false;
            State.HdrMonitor = null;
            State.VrrApplied = false;
            State.DesktopIcons = null;
            State.DesktopIconsHidden = false;
            State.JoyChromiumOpened = false;
            State.ParkPointer = false;
            State.PointerParks = 0;
            State.LastPointerPark = null;
            State.PointerBefore = null;
            // The restore above already put the screen, HDR, FPS and audio back as before the session.
            ResetGameProfileState();
            steps.Run("monitoramento do Steam", () => CleanupOnUi(NativeWindows.StopBigPictureExitWatch));
            RestoreHadErrors = steps.HadError;
        }
    }

    /// <summary>
    /// "Park the pointer" (issue #172): once the launcher is up, moves the mouse pointer to the bottom-right corner of
    /// the game screen, twice (Steam and others recenter it while their window opens). Xbox mode has no window to
    /// watch, so it goes by the time since the launch. Based on @JarJarShinks' version in #173.
    /// </summary>
    private void TickPointer()
    {
        var now = DateTime.Now;
        var ready = State.FullscreenMode == "xboxMode"
            ? State.LaunchTime is { } launched && now - launched >= PointerParking.XboxDelay
            : State.HasAppeared;
        if (!PointerParking.IsDue(State.ParkPointer, State.PointerParks, ready, State.LastPointerPark, now)) return;

        var rect = PlacementBounds();
        if (rect is null)
        {
            // Avoid a late pointer jump after a disconnect, or probing every tick during play.
            State.ParkPointer = false;
            return;
        }

        var (x, y) = PointerParking.BottomRight(rect);
        if (MousePointer.MoveTo(x, y)) AppLog.Write($"Ponteiro: estacionado em {x},{y}");
        else AppLog.Write($"Ponteiro: não foi possível mover para {x},{y}");
        State.PointerParks++;
        State.LastPointerPark = now;
    }

    /// <summary>Going back to the PC: the pointer returns to where it was before the session, once the desk is back.</summary>
    private void ReturnPointer()
    {
        if (State.PointerBefore is not { } before) return;
        if (!PointerParking.ShouldReturn(before, State.PointerParks, MousePointer.IsOnScreen(before.X, before.Y))) return;
        if (MousePointer.MoveTo(before.X, before.Y)) AppLog.Write($"Ponteiro: de volta a {before.X},{before.Y}");
    }

    /// <summary>Explorer can rearrange icons for several seconds after a change. Never
    /// apply a delayed correction after a new session has begun capturing its desktop.</summary>
    private async Task RestoreDesktopIconsLaterAsync(List<DesktopIcon> saved)
    {
        long generation;
        lock (_iconGate) generation = ++_iconGeneration;
        try
        {
            var total = 0;
            foreach (var delay in new[] { 1500, 2500, 4000 })
            {
                await Task.Delay(delay).ConfigureAwait(false);
                lock (_iconGate) if (generation != _iconGeneration) return;
                var current = DesktopIcons.Read();
                if (current is null) break;
                var moves = DesktopIconLayout.Moves(saved, current);
                if (moves.Count == 0) continue;
                lock (_iconGate)
                {
                    if (generation != _iconGeneration) return;
                    var moved = DesktopIcons.Move(moves);
                    if (moved < 0) break;
                    total += moved;
                }
            }
            AppLog.Write($"Ícones da área de trabalho: {total} reposicionados");
        }
        catch (Exception ex) { AppLog.Write($"Ícones da área de trabalho: {ex.Message}"); }
    }

    /// <summary>
    /// Going back to the PC closes Big Picture and Steam's client window to the tray; the process remains running.
    /// </summary>
    private void CloseSteamForRestore()
    {
        if (State.FullscreenMode != "bigPicture") return;
        try
        {
            var closed = Launch.CloseBigPicture(State);
            AppLog.Write($"Steam: Big Picture {(closed ? "fechado" : "ainda aberto")}");
            var appId = SteamSession.RunningAppId();
            var decision = SteamShutdown.Decide(State.FullscreenMode, State.CloseSteamOnRestore, SteamSession.IsRunning(), appId);
            AppLog.Write(SteamShutdown.Describe(decision, appId));
            if (decision == SteamShutdown.Decision.CloseToTray) SteamSession.CloseWindowToTray();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Steam: fechar ao voltar: {ex.Message}");
        }
    }

    /// <summary>Going back to the PC with JoyChromium (opened from the session menu) still open: it leaves full screen and stays as a window, tabs and all.</summary>
    private void ReturnJoyChromiumToWindow()
    {
        var running = State.JoyChromiumOpened && LaunchService.IsProcessRunning(JoyChromium.ProcessName);
        if (!JoyChromium.ShouldReturnToWindow(State.JoyChromiumOpened, running)) return;
        try
        {
            Launch.ReturnJoyChromiumToWindow();
            AppLog.Write("JoyChromium: pedido para sair da tela cheia ao voltar ao PC");
        }
        catch (Exception ex)
        {
            AppLog.Write($"JoyChromium: sair da tela cheia: {ex.Message}");
        }
    }

    /// <summary>
    /// Automatic retries are limited. The tray can retry after the user reconnects a monitor.
    /// The other backups are independent and may outlive the display journal.
    /// </summary>
    public bool RecoverInterruptedSession() => !State.IsActive && !State.RestoreInProgress && Restore(automatic: true);

    private bool RecoverInterruptedSession(bool automatic)
    {
        if (State.IsActive || State.RestoreInProgress) return false;
        var steps = new RestoreSteps(AppLog.Write, WindowsSession.Refresh);
        SessionJournal? journal = null;
        steps.Run("diário", () => journal = Recovery.Prepare(automatic));
        if (journal is null)
        {
            var recoveredTrial = false;
            if (DisplayTrialPending && !DesktopRestorePending)
                steps.Run("teste de vídeo", () => recoveredTrial = RecoverDisplayTrial());
            if (DesktopRestorePending) AppLog.Write("Recuperação: diário indisponível, inválido ou com tentativas esgotadas. Cópia preservada.");
            steps.Run("notificações", () => CleanupOnUi(() => FocusMode.Recover()));
            steps.Run("RDR2", () => Rdr2.RequestRestore());
            steps.Run("HDR", () => Video.RestoreHdr(State));
            steps.Run("VRR", Video.RestoreVrr);
            steps.Run("RTSS", () => Rtss.Restore(State));
            steps.Run("plano de energia", PowerPlan.Restore);
            if (!automatic)
            {
                steps.Run("cortinas", () => CleanupOnUi(BlackCurtain.Close));
                steps.Run("sobreposição", Rtss.StopOverlay);
            }
            RestoreHadErrors = steps.HadError || DisplayTrialPending;
            return recoveredTrial;
        }

        AppLog.Write($"Recuperação: sessão de {journal.StartedAt:dd/MM HH:mm}, automática={automatic}, tentativas={journal.RecoveryAttempts}");
        _journal = journal;
        State.FullscreenMode = journal.FullscreenMode;
        // A null output is intentional. backup_audio.txt may belong to a different session.
        State.BackupAudioId = journal.BackupAudioId;
        State.BackupAudioDefaults = journal.BackupAudioDefaults;
        State.DesktopIcons = journal.DesktopIcons;
        State.DesktopIconsHidden = journal.DesktopIconsHidden;
        State.PointerBefore = journal.PointerBefore;
        State.PointerParks = journal.PointerBefore is null ? 0 : 1;
        State.CloseSteamOnRestore = false;
        State.IsActive = true;
        // A later manual retry must not close a newly launched Big Picture window.
        if (journal.ShouldCloseSteamOnRecovery(automatic)) CloseSteamForRestore();
        RestoreActiveSession(interrupted: true);
        return !DesktopRestorePending && !RestoreHadErrors;
    }

    public void RequestExit() => State.ShouldExit = true;

    private void ShowCurtains(AppConfig saved, ReadyGameScreen ready)
    {
        var covered = false;
        var completed = OnUi(() =>
        {
            var rects = DisplayPreferences.CurtainBounds(saved, ready, DisplayScreens.GetBounds);
            covered = rects is not null && (rects.Count == 0 || BlackCurtain.Show(rects, RequestExit));
        });
        if (!completed || !covered)
            throw new InvalidOperationException(LocalizationService.Get("CurtainsUnavailable"));
    }

    /// <summary>
    /// Turning screens on and off can give the game screen another \\.\DISPLAYn (the TV went in as DISPLAY3 and came
    /// out as DISPLAY1 once the desk screens were detached): it is looked up again by its id, so the mode, HDR and
    /// the window placement land on it and not on a name that is now another screen's, or nobody's.
    /// </summary>
    private AppConfig FollowFocusRename(AppConfig saved, AppConfig resolved, IReadOnlyList<MonitorInfo> screens)
    {
        Monitors.ClearCache();
        var now = DesktopSnapshot.Resolve(saved, screens);
        State.HideMonitors = [.. now.HideMonitors];
        if (string.Equals(now.FocusMonitor, resolved.FocusMonitor, StringComparison.OrdinalIgnoreCase)) return now;
        AppLog.Write($"Telas: a tela de jogo passou de {resolved.FocusMonitor} para {now.FocusMonitor}");
        if (State.FocusMonitor != now.FocusMonitor) State.FocusMonitorRect = null;
        State.FocusMonitor = now.FocusMonitor;
        return now;
    }

    private ReadyGameScreen RequireGameScreen(string stableId, bool makePrimary = false,
        IReadOnlyList<string>? disconnecting = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (Monitors.WaitForGameScreen(stableId, makePrimary, disconnecting, token) is { } ready)
        {
            token.ThrowIfCancellationRequested();
            State.FocusMonitorId = ready.Monitor.StableId;
            State.FocusMonitor = ready.Monitor.Name;
            State.FocusMonitorRect = ready.Bounds;
            return ready;
        }
        AppLog.Write($"Start: tela de jogo {stableId} sem modo ativo, limites ou primário; cancelando antes de iniciar o launcher");
        throw new InvalidOperationException(LocalizationService.Get("GameScreenDidNotTurnOn"));
    }

    // Both the launcher and the first pointer park can need the same fresh rectangle.
    // Only read the active layout when one of those actions is due, once per engine tick.
    private bool _placementChecked;
    private ScreenRect? PlacementBounds()
    {
        if (_placementChecked) return State.FocusMonitorRect;
        _placementChecked = true;
        try { return GameScreenReadiness.Placement(State, Monitors.CurrentLayout(), DisplayScreens.GetBounds); }
        catch (Exception ex)
        {
            // A transient driver error must not prevent exit tracking or audio recovery.
            AppLog.Write($"Telas: posição da tela de jogo indisponível ({ex.GetType().Name})");
            return State.FocusMonitorRect = null;
        }
    }

    private void MoveToFocus(nint[] handles, ScreenRect? rect)
    {
        if (rect is null) return;
        foreach (var handle in handles)
        {
            if (handle == 0 || !LaunchService.BelongsToLauncher(State.FullscreenMode, handle, out _)) continue;
            NativeWindows.MoveWindowToRect(handle, rect.X, rect.Y, rect.Width, rect.Height);
        }
    }

    private bool IsExitSignaled()
    {
        var lostWindow = NativeWindows.ConsumeBigPictureExitRequest();
        if (State.FullscreenMode == "playnite" && State.HasAppeared) return IsPlayniteExitSignaled(lostWindow);
        if (lostWindow || (State.CachedBigPictureHandle != 0 && !NativeWindows.IsWindowStillVisible(State.CachedBigPictureHandle)))
            return true;
        if (!State.HasAppeared) return false;
        if (Launch.IsFullscreenActive(State.FullscreenMode, State))
        {
            State.AbsenceCount = 0;
            return false;
        }
        State.AbsenceCount++;
        return State.AbsenceCount >= 2;
    }

    /// <summary>
    /// Playnite may replace the window being watched (loading screen → main window). Follow the new
    /// window while the process runs, and end the session only when it exits or stays windowless.
    /// </summary>
    private bool IsPlayniteExitSignaled(bool watchedGone)
    {
        var (showing, putAway, running) = LaunchService.ObservePlaynite(State);
        var handle = State.CachedBigPictureHandle;
        if (showing && (watchedGone || State.PlayniteWindowPutAway || handle != State.PlayniteWindow))
        {
            // The same window back from a game is not a new one; it is watched again all the same.
            if (handle != State.PlayniteWindow) AppLog.Write("Loop: Playnite trocou de janela; acompanhando a nova");
            OnUi(() => State.BigPictureWatchActive = NativeWindows.StartBigPictureExitWatch(handle));
        }
        if (showing) State.PlayniteWindow = handle;

        // A game started from Playnite: it hides its window until the game ends. That is not leaving the session.
        if (putAway != State.PlayniteWindowPutAway)
        {
            State.PlayniteWindowPutAway = putAway;
            AppLog.Write(putAway ? "Loop: Playnite escondeu a janela (jogo aberto); a sessão continua" : "Loop: Playnite voltou a mostrar a janela");
        }

        if (showing || putAway) State.PlayniteWindowMissingSince = null;
        else State.PlayniteWindowMissingSince ??= DateTime.Now;
        var exit = PlayniteExitPolicy.IsExit(running, showing, State.PlayniteWindowMissingSince, DateTime.Now, putAway);
        if (exit) AppLog.Write(running ? $"Loop: Playnite sem janela há {PlayniteExitPolicy.WindowGrace.TotalSeconds:0} s" : "Loop: Playnite fechou");
        return exit;
    }

    /// <summary>
    /// "customApp": the session lasts while the watched process runs. It ends once that process has
    /// appeared and stayed gone for a grace period; one that never shows up keeps the session until ended by hand.
    /// </summary>
    private bool IsCustomAppExit()
    {
        var name = State.CustomAppWatchName;
        var now = DateTime.Now;
        var preferred = State.CustomAppFollowChildren && !State.CustomAppHandedOff ? State.CustomAppLaunchPid : null;
        var previous = _customWatch?.Current;
        var running = _customWatch?.Observe(name, preferred) ?? LaunchService.IsProcessRunning(name);
        if (!running && !CustomApp.HasTimedOut(State.HasAppeared, State.LaunchTime, now) && FollowHandOff()) return false;
        if (running)
        {
            if (_customWatch?.Current is { } ownedGame)
            {
                name = CustomApp.NormalizeProcessName(ownedGame.Image);
                State.CustomAppWatchName = name;
            }
            State.CustomAppGoneSince = null;
            if (!State.HasAppeared) AppLog.Write($"Loop: processo {name} apareceu");
            State.HasAppeared = true;
            if (_customWatch?.Current is { } current && current != previous)
            {
                State.SteamMoved = false;
                State.MoveCount = 0;
            }
            PlaceCustomAppWindow(name);
        }
        else if (State.HasAppeared)
        {
            State.CustomAppGoneSince ??= now;
        }
        else if (!State.CustomAppTimeoutLogged && CustomApp.HasTimedOut(State.HasAppeared, State.LaunchTime, now))
        {
            State.CustomAppTimeoutLogged = true;
            AppLog.Write($"Loop: processo {name} não apareceu em {CustomApp.AppearTimeout.TotalSeconds:0} s; a sessão continua até ser encerrada manualmente");
        }

        var exit = CustomApp.IsExit(State.HasAppeared, running, State.CustomAppGoneSince, now);
        if (exit) AppLog.Write($"Loop: processo {name} fechou");
        return exit;
    }

    /// <summary>
    /// The launched exe is gone, but it may only have been a launcher (a stub, a script) that started the real program
    /// and quit: then that program is what the session follows, its window goes to the game screen, and nobody had to
    /// name it in "Process to watch". Once per session, and only when no process was named.
    /// </summary>
    private bool FollowHandOff()
    {
        if (!State.CustomAppFollowChildren || State.CustomAppHandedOff || State.CustomAppLaunchPid is not { } pid) return false;
        string? target;
        try { target = _customWatch?.Follow(pid, State.CustomAppWatchName, Environment.TickCount64); }
        catch (Exception ex) { AppLog.Write($"Loop: árvore de processos indisponível ({ex.GetType().Name})"); return false; }
        if (target is null) return false;
        AppLog.Write($"Loop: {State.CustomAppWatchName} abriu {target} e fechou; a sessão passa a acompanhar {target}");
        State.CustomAppHandedOff = true;
        State.CustomAppWatchName = target;
        State.CustomAppGoneSince = null;
        State.HasAppeared = true;
        State.SteamMoved = false;
        State.MoveCount = 0;
        return true;
    }

    /// <summary>Once its main window shows: moves it to the game screen (a few tries) and brings it to the front.</summary>
    private void PlaceCustomAppWindow(string name)
    {
        if (State.SteamMoved || string.IsNullOrWhiteSpace(State.FocusMonitor) || _customWatch?.Current is not { } process) return;
        if (!_customWatch.ShouldFindWindow(Environment.TickCount64)) return;
        var window = WindowSwitcher.Read(ProcessCatalog.MainWindow(process.Id));
        if (window is null || !_customWatch.Owns(window)) return;
        _customWatch.WindowFound();

        var rect = PlacementBounds();
        if (rect is null)
        {
            if (++State.MoveCount >= 8) State.SteamMoved = true;
            return;
        }
        var handle = window.Handle;
        if (!NativeWindows.IsWindowCenterOnRect(handle, rect.X, rect.Y, rect.Width, rect.Height))
        {
            if (State.MoveCount < 8)
            {
                if (!_customWatch.Owns(window) || !window.Matches(WindowSwitcher.Read(handle))) return;
                NativeWindows.MoveWindowToRect(handle, rect.X, rect.Y, rect.Width, rect.Height);
                State.MoveCount++;
                return;
            }
            AppLog.Write($"Loop: janela de {name} não chegou na tela de jogo; deixando onde está");
        }

        State.SteamMoved = true;
        if (!WindowSwitcher.Activate(window)) AppLog.Write($"Loop: janela de {name} não veio para frente");
    }

    private void ReleaseCustomWatch()
    {
        _customWatch?.Dispose();
        _customWatch = null;
        _libraryProgram = false;
    }

    private void TickAudio()
    {
        if (_audioWatch is null) return;
        var selected = _audioWatch.Poll(Environment.TickCount64, Audio.ActiveSnapshot, TrySetActiveOutput);
        if (selected is null) return;
        if (_audioWatch.SelectedEndpoint is { } endpoint)
            RememberSessionAudio(AudioService.ReadRoles() ?? AudioDefaults.All(endpoint));
        State.AudioDeviceId = selected.FriendlyId;
        _audioWatch = null;
    }

    /// <summary>A manual or profile choice supersedes any pending automatic switch.</summary>
    internal void SelectMenuOutput(string endpointId)
    {
        var friendlyId = Audio.ActiveSnapshot()?.ActiveFriendlyId(endpointId)
            ?? throw new InvalidOperationException("A saída escolhida não está mais disponível.");
        ApplyAudioChoice(AudioDefaults.All(endpointId));
        OutputSelected(friendlyId);
    }

    private void SelectOutput(string friendlyId)
    {
        if (Audio.ActiveSnapshot()?.Find(friendlyId) is not { Device.IsActive: true } output)
            throw new InvalidOperationException("Saída indisponível.");
        ApplyAudioChoice(AudioDefaults.All(output.Id));
        OutputSelected(friendlyId);
    }

    internal bool CanSwitchAudio => !State.IsActive || State.BackupAudioDefaults?.Console is { Length: > 0 };

    private void ApplyAudioChoice(AudioDefaults choice)
    {
        if (!State.IsActive)
        {
            Audio.ApplyDefaults(choice); // explicit desktop menu change
            return;
        }
        if (!CanSwitchAudio || _journal is not { } journal)
            throw new InvalidOperationException("Saídas anteriores indisponíveis.");
        journal.ApplyAudioChoice(choice, AudioService.ReadRoles,
            () => SessionJournal.Write(AppPaths.SessionJournalFile, journal), Audio.ApplyDefaults);
        SaveAudioReceipt(journal);
    }

    private void RememberSessionAudio(AudioDefaults? expected)
    {
        if (_journal is not { PendingAudio: null } journal || expected is null || journal.SessionAudio == expected) return;
        journal.SessionAudio = expected;
        SaveAudioReceipt(journal);
    }

    private static void SaveAudioReceipt(SessionJournal journal)
    {
        try { SessionJournal.Write(AppPaths.SessionJournalFile, journal); }
        catch (Exception ex) { AppLog.Write($"Diário de áudio: falha ao registrar a saída ({ex.GetType().Name})"); }
    }

    private void OutputSelected(string friendlyId)
    {
        if (!State.IsActive) return;
        State.AudioDeviceId = friendlyId;
        _audioWatch = null;
    }

    /// <summary>
    /// Switching the output is best effort: a Core Audio error is logged and the session goes on,
    /// instead of rolling back the whole start after the screens were already switched.
    /// </summary>
    private bool TrySetActiveOutput(string endpointId)
    {
        try
        {
            ApplyAudioChoice(AudioDefaults.All(endpointId));
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Áudio: não foi possível trocar a saída ativa ({ex.GetType().Name})");
            return false;
        }
    }
}
