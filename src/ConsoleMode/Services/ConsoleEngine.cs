using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    public ConsoleRuntimeState State { get; } = new();
    public MonitorService Monitors { get; } = new();
    public AudioService Audio { get; } = new();
    public RtssService Rtss { get; } = new();
    public LaunchService Launch { get; } = new();
    public VideoFeaturesService Video { get; } = new();
    public TvControlService Tv { get; } = new();
    public Rdr2DisplayService Rdr2 { get; } = new();
    public FocusModeService FocusMode { get; } = new();
    private SessionRecovery? _recovery;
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
    public Action<Action>? UiInvoker { get; set; }

    private void OnUi(Action action)
    {
        if (UiInvoker is null) action();
        else UiInvoker(action);
    }

    /// <param name="confirmScreen">
    /// Optional safety net, called once the screens are switched and before anything is launched.
    /// Receives the game screen bounds and returns false when nobody confirmed they can see it;
    /// Start then throws <see cref="OperationCanceledException"/> so the caller restores the setup.
    /// </param>
    public void Start(AppConfig config, Func<ScreenRect?, bool>? confirmScreen = null)
    {
        if (State.IsActive) throw new InvalidOperationException(LocalizationService.Get("AlreadyConsoleActive"));
        if (!Recovery.CanStart())
            throw new InvalidOperationException(LocalizationService.Get("DesktopRestorePending", LocalizationService.Get("RestoreSetup")));
        // Before anything changes on screen: a custom app that can't be launched blocks the start.
        if (config.FullscreenMode == CustomApp.Mode && CustomApp.ProblemText(config.CustomAppPath) is { } problem)
            throw new InvalidOperationException(problem);
        if (config.Rdr2DisplaySyncEnabled) Rdr2.ValidateForStart();
        var saved = config;
        config = DesktopSnapshot.Resolve(config, Monitors.CurrentLayout());
        AppLog.Write($"Start: foco={config.FocusMonitor}, esconder={string.Join('+', config.HideMonitors)}, estratégia={config.HideStrategy}, modo={config.FullscreenMode}");

        State.FocusMonitor = config.FocusMonitor;
        State.FocusMonitorRect = null;
        State.HideMonitors = [.. config.HideMonitors];
        State.HideStrategy = config.HideStrategy;
        State.FullscreenMode = config.FullscreenMode;
        State.NativeMenuSession = config.FullscreenMode == ConsoleMenuSession.Mode;
        State.CloseSteamOnRestore = config.CloseSteamOnRestore;
        State.AudioDeviceId = config.AudioAutoSwitch ? null : config.AudioDeviceId;
        State.AudioAutoSwitch = config.AudioAutoSwitch;
        State.AudioDeviceHint = config.AudioDeviceName;
        State.LastAudioSwitchName = null;
        State.AudioPendingTarget = false;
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
        State.AudioWatchComplete = false;
        State.BigPictureWatchActive = false;
        State.FpsLimit = 0;
        State.RtssBackup = null;
        State.RtssLimitApplied = false;
        State.GameProfiles = [.. config.GameProfiles];
        ResetGameProfileState();
        OnUi(NativeWindows.StopBigPictureExitWatch);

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

        // Wake the TV and switch it to the PC first, so the game screen shows up in the fresh
        // read below (or in EnsureActive's wait). Samsung preparation errors abort the start.
        State.Tv = config.Tv;
        config.Tv.SamsungMonitorId = saved.FocusMonitor;
        if (config.Tv is { IsEnabled: true } tv) Tv.TurnOn(tv);
        // A pre-wake UI row can be stale. Use one fresh inventory for the backup and its metadata.
        var desktop = Monitors.SaveBackup();
        config = FollowFocusRename(saved, config, desktop.Screens);
        var focusInfo = desktop.Screens.FirstOrDefault(m => m.Name == config.FocusMonitor);
        State.FocusWasInactive = focusInfo is null || !focusInfo.IsActive;
        State.OriginalPrimary = desktop.Primary;
        Monitors.SaveBackupMeta(new MonitorBackupMeta
        {
            OriginalPrimary = State.OriginalPrimary,
            FocusWasInactive = State.FocusWasInactive,
            FocusMonitor = config.FocusMonitor,
            HideMonitors = [.. config.HideMonitors],
            HideStrategy = config.HideStrategy
        });

        // Before the desk changes: if the app dies before the restore, the next start undoes the session from this
        // file. Without it there would be no way back after a crash, so the session doesn't start at all.
        try
        {
            SessionJournal.Write(AppPaths.SessionJournalFile, new SessionJournal
            {
                StartedAt = DateTime.Now,
                FullscreenMode = config.FullscreenMode,
                BackupAudioId = audioBefore?.DefaultId,
                BackupAudioDefaults = audioBefore?.Defaults,
                DesktopIcons = State.DesktopIcons,
                DesktopIconsHidden = State.DesktopIconsHidden,
                PointerX = State.PointerBefore?.X,
                PointerY = State.PointerBefore?.Y
            });
        }
        catch (Exception ex)
        {
            AppLog.Write($"Diário da sessão: não foi possível gravar: {ex.Message}; a sessão não começa");
            throw new InvalidOperationException(LocalizationService.Get("SessionJournalFailed", ex.Message));
        }

        State.BackupAudioId = audioBefore?.DefaultId;
        State.BackupAudioDefaults = audioBefore?.Defaults;
        State.IsActive = true;

        if (State.DesktopIconsHidden)
            AppLog.Write(DesktopIcons.SetHidden(true) is null
                ? "Ícones da área de trabalho: não foi possível esconder"
                : "Ícones da área de trabalho: escondidos durante a sessão");

        if (!string.IsNullOrWhiteSpace(State.BackupAudioId))
            AtomicFile.WriteText(AppPaths.BackupAudioFile, State.BackupAudioId);

        if (focusInfo is null || !focusInfo.IsActive)
        {
            Monitors.EnableMonitors([config.FocusMonitor], windowsEnable: true);
            // Never hide the other screens while the game screen is still dark.
            if (!Monitors.EnsureActive(saved.FocusMonitor))
            {
                AppLog.Write($"Start: {config.FocusMonitor} não ativou; restaurando");
                throw new InvalidOperationException(LocalizationService.Get("GameScreenDidNotTurnOn"));
            }
            config = FollowFocusRename(saved, config);
            focusInfo = Monitors.GetMonitors(true).FirstOrDefault(m => m.Name == config.FocusMonitor);
            // The refreshed inventory already read the native modes for this display.
            Monitors.GetDisplayModes(config.FocusMonitor, focusInfo);
        }

        Monitors.SetPrimary(config.FocusMonitor);
        Thread.Sleep(400);

        RequireGameScreen(saved.FocusMonitor);
        config = FollowFocusRename(saved, config);

        if (config.HideMonitors.Count > 0)
        {
            switch (config.HideStrategy)
            {
                case "disconnect":
                    Monitors.DisableWindows(config.HideMonitors);
                    Thread.Sleep(500);
                    break;
                case "blackCurtain":
                    ShowCurtains(config.HideMonitors);
                    break;
                case "turnOff":
                    Monitors.DisableDdc(config.HideMonitors);
                    Thread.Sleep(400);
                    break;
            }
            config = FollowFocusRename(saved, config);
        }

        Monitors.SetPrimary(config.FocusMonitor);
        Thread.Sleep(500);

        if (config.MonitorModes.TryGetValue(config.FocusMonitor, out var mode))
            Monitors.ApplyFocusMode(config.FocusMonitor, mode);

        // A disconnected TV may only be available for a pending restore after it wakes.
        if (Video.HdrRestorePending) Video.RestoreHdr(State);
        if (config.HdrEnable && !Video.HdrRestorePending) Video.EnableHdr(config.FocusMonitor, State);
        if (config.VrrEnable) Video.EnableVrr(State);

        Monitors.ClearCache();
        Audio.ClearCache();
        Monitors.UpdateFocusRect(config.FocusMonitor, State, allowListFallback: true);

        if (!string.IsNullOrWhiteSpace(config.AudioDeviceId) && !config.AudioAutoSwitch)
        {
            var devices = Audio.GetDevices(true);
            var target = devices.FirstOrDefault(d => d.FriendlyId == config.AudioDeviceId);
            if (target is { IsActive: true })
            {
                TrySetOutput(config.AudioDeviceId);
                CompleteAudioWatch();
            }
            else
            {
                State.AudioPendingTarget = true;
            }
        }

        InitializeAudioWatch();
        if (!config.AudioAutoSwitch && !State.AudioPendingTarget && string.IsNullOrWhiteSpace(config.AudioDeviceId))
            CompleteAudioWatch();

        if (confirmScreen is not null)
        {
            // Never confirm a cached rectangle on a different screen during a mode change.
            if (!Monitors.UpdateFocusRect(config.FocusMonitor, State, allowListFallback: false))
            {
                RequireGameScreen(saved.FocusMonitor);
                config = FollowFocusRename(saved, config);
                if (!Monitors.UpdateFocusRect(config.FocusMonitor, State, allowListFallback: false))
                    throw new InvalidOperationException(LocalizationService.Get("GameScreenDidNotTurnOn"));
            }
            if (State.FocusMonitorRect is not { Width: > 0, Height: > 0 } || !confirmScreen(State.FocusMonitorRect))
            {
                AppLog.Write("Start: tela de jogo não confirmada; restaurando");
                throw new OperationCanceledException(LocalizationService.Get("GameScreenNotConfirmed"));
            }
        }

        if (config.FpsLimit > 0 && Rtss.IsReady)
        {
            var rtss = Rtss.SetLimit(config.FpsLimit, State);
            if (!rtss.Success && !string.IsNullOrWhiteSpace(rtss.Message))
                AppLog.Write(rtss.Message);
        }

        if (RtssOverlay.HidesOthers(config.FpsOverlay) && Rtss.IsInstalled
            && !Rtss.ApplyOverlay(config.FpsOverlay, config.FpsOverlayLayout))
            AppLog.Write("RTSS: o contador de FPS não pôde ser exibido");

        RequireGameScreen(saved.FocusMonitor);
        config = FollowFocusRename(saved, config);
        Monitors.UpdateFocusRect(config.FocusMonitor, State, allowListFallback: false);
        if (config.Rdr2DisplaySyncEnabled)
            Rdr2.Prepare(config.FocusMonitor, GameProfiles.Find(config.GameProfiles, 1174180)?.Mode);
        if (config.FocusModeEnabled) OnUi(() => FocusMode.Prepare());

        if (State.NativeMenuSession)
            AppLog.Write("Start: menu do Console Mode na tela de jogo; aguardando escolha do launcher");
        else
            StartLauncher(config);
        Monitors.ClearCache();
    }

    public string Tick()
    {
        if (!State.IsActive) return "inactive";
        if (State.ShouldExit) return "exit";

        var mode = State.FullscreenMode;
        if (mode == ConsoleMenuSession.Mode)
        {
            TickAudio();
            TickGameProfile();
            return "running";
        }
        if (mode == "xboxMode")
        {
            TickAudio();
            TickGameProfile();
            TickPointer();
            return "running";
        }

        if (mode == CustomApp.Mode)
        {
            if (IsCustomAppExit()) return LauncherExitResult();
            TickAudio();
            TickGameProfile();
            TickPointer();
            return "running";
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
                Monitors.UpdateFocusRect(State.FocusMonitor, State, true);
                var focusRect = Monitors.GetMonitorRect(State.FocusMonitor, State);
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
        TickGameProfile();
        TickPointer();
        return "running";
    }

    public int PollDelayMs()
    {
        if (State.FullscreenMode is ConsoleMenuSession.Mode or "xboxMode") return 5000;
        if (!State.HasAppeared) return 1500;
        if (AudioWatchNeeded()) return 4000;
        return 2000;
    }

    public void Stop()
    {
        if (State.RestoreInProgress) return;
        if (!State.IsActive)
        {
            RecoverInterruptedSession(automatic: false);
            return;
        }
        RestoreActiveSession(interrupted: false);
    }

    private void RestoreActiveSession(bool interrupted)
    {
        State.RestoreInProgress = true;
        Recovery.BeginRestore();
        RestoreHadErrors = false;
        var steps = new RestoreSteps(AppLog.Write);
        AppLog.Write("Stop-ConsoleMode: iniciando restauração");
        try
        {
            steps.Run("RDR2", () => Rdr2.RequestRestore());
            if (!interrupted)
            {
                steps.Run("Steam", CloseSteamForRestore);
                steps.Run("JoyChromium", ReturnJoyChromiumToWindow);
            }
            steps.Run("cortinas", () => OnUi(BlackCurtain.Close));
            steps.Run("HDR", () => Video.RestoreHdr(State));
            steps.Run("VRR", Video.RestoreVrr);
            // No pending launcher animation during a retry or after a restart.
            if (!interrupted && State.ModeLaunched) Thread.Sleep(800);
            steps.RestoreDisplays(() => Monitors.RestoreBackup(State));
            var audioRestored = steps.Run("áudio", () => Audio.Restore(State.BackupAudioId, State.BackupAudioDefaults));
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
            steps.Run("sobreposição", () => Rtss.SetOverlay("", hideOthers: false));
            Monitors.ClearCache();
            Audio.ClearCache();
            if (State.Tv is { IsEnabled: true, HasRestoreStep: true } tv) steps.RestoreTv(() => Tv.Restore(tv));
            steps.Run("diário", () => Recovery.Finish(steps.ScreensRestored && iconsRestored && audioRestored));
            AppLog.Write(DesktopRestorePending
                ? "Diário da sessão: mantido, a restauração não foi confirmada"
                : "Stop-ConsoleMode: restauração da mesa concluída");
        }
        finally
        {
            steps.Run("notificações", () => OnUi(() => FocusMode.Restore()));
            State.RestoreInProgress = false;
            State.IsActive = false;
            State.NativeMenuSession = false;
            State.ShouldExit = false;
            State.Tv = null;
            State.SteamMoved = false;
            State.MoveCount = 0;
            State.HasAppeared = false;
            State.ModeLaunched = false;
            State.LaunchTime = null;
            State.AbsenceCount = 0;
            State.FocusMonitorRect = null;
            State.OriginalPrimary = null;
            State.BackupAudioId = null;
            State.BackupAudioDefaults = null;
            State.FocusWasInactive = false;
            State.AudioDeviceId = null;
            State.AudioAutoSwitch = false;
            State.AudioDeviceHint = null;
            State.AudioBaselineActiveIds.Clear();
            State.LastAudioPoll = null;
            State.LastAudioSwitchName = null;
            State.AudioPendingTarget = false;
            State.CachedBigPictureHandle = 0;
            State.CachedLauncherProcessId = 0;
            State.PlayniteLastHiddenCheck = null;
            State.PlayniteWindow = 0;
            State.PlayniteWindowPutAway = false;
            State.PlayniteWindowMissingSince = null;
            State.CustomAppWatchName = "";
            State.CustomAppGoneSince = null;
            State.CustomAppTimeoutLogged = false;
            State.CustomAppLaunchPid = null;
            State.CustomAppFollowChildren = false;
            State.CustomAppHandedOff = false;
            State.CachedXboxHandle = 0;
            State.AudioWatchComplete = false;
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
            steps.Run("monitoramento do Steam", () => OnUi(NativeWindows.StopBigPictureExitWatch));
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

        var rect = State.FocusMonitorRect
                   ?? (State.FocusMonitor is { Length: > 0 } name ? Monitors.GetMonitorRect(name, State) : null);
        if (rect is null) return;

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
    public bool RecoverInterruptedSession() => RecoverInterruptedSession(automatic: true);

    private bool RecoverInterruptedSession(bool automatic)
    {
        if (State.IsActive || State.RestoreInProgress) return false;
        var steps = new RestoreSteps(AppLog.Write);
        SessionJournal? journal = null;
        steps.Run("diário", () => journal = Recovery.Prepare(automatic));
        if (journal is null)
        {
            if (DesktopRestorePending) AppLog.Write("Recuperação: diário indisponível, inválido ou com tentativas esgotadas. Cópia preservada.");
            steps.Run("notificações", () => OnUi(() => FocusMode.Recover()));
            steps.Run("RDR2", () => Rdr2.RequestRestore());
            steps.Run("HDR", () => Video.RestoreHdr(State));
            steps.Run("VRR", Video.RestoreVrr);
            steps.Run("RTSS", () => Rtss.Restore(State));
            if (!automatic)
            {
                steps.Run("cortinas", () => OnUi(BlackCurtain.Close));
                steps.Run("sobreposição", () => Rtss.SetOverlay("", hideOthers: false));
            }
            RestoreHadErrors = steps.HadError;
            return false;
        }

        AppLog.Write($"Recuperação: sessão de {journal.StartedAt:dd/MM HH:mm}, automática={automatic}, tentativas={journal.RecoveryAttempts}");
        var meta = Monitors.GetRestoreContext(State);
        State.FullscreenMode = journal.FullscreenMode;
        State.FocusMonitor = meta.FocusMonitor ?? "";
        State.HideMonitors = [.. meta.HideMonitors];
        State.HideStrategy = meta.HideStrategy;
        State.OriginalPrimary = meta.OriginalPrimary;
        State.FocusWasInactive = meta.FocusWasInactive;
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
        if (automatic && journal.RecoveryAttempts == 1) CloseSteamForRestore();
        RestoreActiveSession(interrupted: true);
        return !DesktopRestorePending && !RestoreHadErrors;
    }

    public void RequestExit() => State.ShouldExit = true;

    private void ShowCurtains(IReadOnlyList<string> names)
    {
        var rects = new List<ScreenRect>();
        foreach (var name in names)
        {
            var bounds = DisplayScreens.GetBounds(name);
            if (bounds is not null) rects.Add(bounds);
        }
        OnUi(() =>
        {
            BlackCurtain.Close();
            if (rects.Count > 0) BlackCurtain.Show(rects, RequestExit);
        });
    }

    /// <summary>
    /// Turning screens on and off can give the game screen another \\.\DISPLAYn (the TV went in as DISPLAY3 and came
    /// out as DISPLAY1 once the desk screens were detached): it is looked up again by its id, so the mode, HDR and
    /// the window placement land on it and not on a name that is now another screen's, or nobody's.
    /// </summary>
    private AppConfig FollowFocusRename(AppConfig saved, AppConfig resolved, IReadOnlyList<MonitorInfo>? screens = null)
    {
        Monitors.ClearCache();
        var now = DesktopSnapshot.Resolve(saved, screens ?? Monitors.CurrentLayout());
        State.HideMonitors = [.. now.HideMonitors];
        if (string.Equals(now.FocusMonitor, resolved.FocusMonitor, StringComparison.OrdinalIgnoreCase)) return now;
        AppLog.Write($"Telas: a tela de jogo passou de {resolved.FocusMonitor} para {now.FocusMonitor}");
        State.FocusMonitor = now.FocusMonitor;
        State.FocusMonitorRect = null;
        return now;
    }

    private void RequireGameScreen(string stableId)
    {
        if (Monitors.WaitForGameScreen(stableId)) return;
        AppLog.Write($"Start: tela de jogo {stableId} sem modo ativo, limites ou primário; cancelando antes de iniciar o launcher");
        throw new InvalidOperationException(LocalizationService.Get("GameScreenDidNotTurnOn"));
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
        var running = LaunchService.IsProcessRunning(name);
        if (!running && FollowHandOff()) return false;
        if (running)
        {
            State.CustomAppGoneSince = null;
            if (!State.HasAppeared) AppLog.Write($"Loop: processo {name} apareceu");
            State.HasAppeared = true;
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
        try { target = CustomApp.HandOffTarget(ProcessTree.Snapshot(), pid); }
        catch (Exception ex) { AppLog.Write($"Loop: árvore de processos: {ex.Message}"); return false; }
        if (target is null || target.Equals(State.CustomAppWatchName, StringComparison.OrdinalIgnoreCase)) return false;
        AppLog.Write($"Loop: {State.CustomAppWatchName} abriu {target} e fechou; a sessão passa a acompanhar {target}");
        State.CustomAppHandedOff = true;
        State.CustomAppWatchName = target;
        State.CustomAppGoneSince = null;
        State.HasAppeared = false;
        State.SteamMoved = false;
        State.MoveCount = 0;
        return true;
    }

    /// <summary>Once its main window shows: moves it to the game screen (a few tries) and brings it to the front.</summary>
    private void PlaceCustomAppWindow(string name)
    {
        if (State.SteamMoved || string.IsNullOrWhiteSpace(State.FocusMonitor)) return;
        var handles = LaunchService.GetProcessWindows(name);
        if (handles.Length == 0) return;

        Monitors.UpdateFocusRect(State.FocusMonitor, State, true);
        var rect = Monitors.GetMonitorRect(State.FocusMonitor, State);
        var handle = handles[0];
        if (rect is not null && !NativeWindows.IsWindowCenterOnRect(handle, rect.X, rect.Y, rect.Width, rect.Height))
        {
            if (State.MoveCount < 8)
            {
                // Only the app's own window (the largest): a tooltip reported as "main" must not be stretched over the TV.
                NativeWindows.MoveWindowToRect(handle, rect.X, rect.Y, rect.Width, rect.Height);
                State.MoveCount++;
                return;
            }
            AppLog.Write($"Loop: janela de {name} não chegou na tela de jogo; deixando onde está");
        }

        State.SteamMoved = true;
        if (!WindowSwitcher.Activate(handle)) AppLog.Write($"Loop: janela de {name} não veio para frente");
    }

    private bool AudioWatchNeeded()
    {
        if (State.AudioWatchComplete) return false;
        return State.AudioAutoSwitch || State.AudioPendingTarget;
    }

    private void CompleteAudioWatch()
    {
        State.AudioWatchComplete = true;
        State.AudioPendingTarget = false;
    }

    private void InitializeAudioWatch()
    {
        var devices = Audio.GetDevices(true);
        State.AudioBaselineActiveIds = devices.Where(d => d.IsActive).Select(d => d.FriendlyId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        State.LastAudioPoll = DateTime.Now;
    }

    private void TickAudio()
    {
        if (!AudioWatchNeeded()) return;
        if (State.AudioAutoSwitch) UpdateAutoSwitch();
        else UpdatePendingTarget();
    }

    private void UpdateAutoSwitch()
    {
        var now = DateTime.Now;
        if (State.LastAudioPoll is not null)
        {
            var min = State.HasAppeared ? 8 : 3;
            if ((now - State.LastAudioPoll.Value).TotalSeconds < min) return;
        }
        State.LastAudioPoll = now;

        var devices = Audio.GetDevices(true);
        var newly = devices.Where(d => d.IsActive && !State.AudioBaselineActiveIds.Contains(d.FriendlyId)).ToList();
        if (newly.Count == 0)
        {
            UseGameScreenOutputAlreadyOn(devices, now);
            return;
        }

        var focus = FocusMonitorInfo();
        var pick = Audio.PickNewDevice(newly, State.AudioDeviceHint, focus);
        if (pick is null) return;
        if (TrySetOutput(pick.FriendlyId))
        {
            State.AudioDeviceId = pick.FriendlyId;
            State.LastAudioSwitchName = pick.Name;
        }
        CompleteAudioWatch();
    }

    private MonitorInfo? FocusMonitorInfo()
    {
        if (string.IsNullOrWhiteSpace(State.FocusMonitor)) return null;
        return Monitors.GetMonitors().FirstOrDefault(m => m.Name == State.FocusMonitor)
               ?? Monitors.GetMonitors(true).FirstOrDefault(m => m.Name == State.FocusMonitor);
    }

    /// <summary>
    /// "The one that shows up when connecting" with nothing new showing up: the TV's own output was already on
    /// before the session (issue #149), so it never "appeared". After a while, that one is used.
    /// </summary>
    private void UseGameScreenOutputAlreadyOn(IReadOnlyList<AudioDevice> devices, DateTime now)
    {
        if (State.LaunchTime is not { } launched || now - launched < AudioNaming.ActiveOutputFallbackAfter) return;
        var focus = FocusMonitorInfo();
        var own = devices.FirstOrDefault(d => d.IsActive && AudioNaming.BelongsToScreen(d.Name, focus?.MonitorName));
        if (own is null) return;

        if (own.IsDefault)
        {
            AppLog.Write($"Áudio: a saída da tela de jogo já é a padrão: {own.Name}");
        }
        else
        {
            AppLog.Write($"Áudio: nenhuma saída nova; usando a saída já ativa da tela de jogo: {own.Name}");
            if (!TrySetOutput(own.FriendlyId)) return;
        }
        State.AudioDeviceId = own.FriendlyId;
        State.LastAudioSwitchName = own.Name;
        CompleteAudioWatch();
    }

    private void UpdatePendingTarget()
    {
        if (!State.AudioPendingTarget || string.IsNullOrWhiteSpace(State.AudioDeviceId)) return;
        var devices = Audio.GetDevices(true);
        var target = devices.FirstOrDefault(d => d.FriendlyId == State.AudioDeviceId);
        if (target is not { IsActive: true }) return;
        if (TrySetOutput(target.FriendlyId)) State.LastAudioSwitchName = target.Name;
        CompleteAudioWatch();
    }

    /// <summary>
    /// Switching the output is best effort: a Core Audio error is logged and the session goes on,
    /// instead of rolling back the whole start after the screens were already switched.
    /// </summary>
    private bool TrySetOutput(string friendlyId)
    {
        try
        {
            Audio.SetOutput(friendlyId);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Áudio: não foi possível trocar para {friendlyId}: {ex.Message}");
            return false;
        }
    }
}
