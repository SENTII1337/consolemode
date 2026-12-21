using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace ConsoleMode.ViewModels;

// The in-session menu (Select + Y): a window over the game with volume, resolution, audio,
// FPS, HDR and the two ways out. It also opens outside a session (IsSessionMenuPreview), on the
// game screen or the primary one, to use the PC from the couch without console mode (System →
// Controller can turn that off for the shortcut): nothing that needs a restore afterwards (the FPS
// limit and counter) is offered there.
public partial class MainViewModel
{
    private SessionMenuWindow? _sessionHost;
    private SessionMenuView? _sessionMenu;
    private CancellationTokenSource? _menuChange;
    private readonly VolumeUpdates _volumeWrites = new(CoreAudio.WriteVolume);
    private string? _volumeEndpoint;
    private int _volumeRevision;
    private int _sessionRead;
    private DispatcherQueueTimer? _sessionClockTimer;
    private string _sessionPickerKey = "";
    private string _menuMonitorId = "";
    private readonly SessionMenuLookup _menuLookup = new();
    private ScreenRect? _menuBounds;
    public bool CanEditMenuDisplay => _menuMonitorId.Length > 0;
    internal void CancelPendingMenu() => _menuLookup.Cancel();

    [ObservableProperty] private IReadOnlyList<PickerItem> _sessionPickerOptions = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSessionNotice))] private string _sessionNotice = "";
    public bool HasSessionNotice => SessionNotice.Length > 0;

    /// <summary>Row the picker focuses when it opens or is rebuilt; -1 = the selected option.</summary>
    public int SessionPickerFocusIndex { get; private set; } = -1;
    /// <summary>The open picker was rebuilt in place (the FPS counter picker): focus SessionPickerFocusIndex again.</summary>
    public event Action? SessionPickerRefocus;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRefresh))] private bool _isSessionMenuOpen;
    [ObservableProperty] private bool _isSessionMenuBusy;
    /// <summary>The menu is open outside a session (the property name is from when that was an alpha preview).</summary>
    [ObservableProperty] private bool _isSessionMenuPreview;
    /// <summary>System → Controller: the menu shortcut also works outside console mode. On by default.</summary>
    [ObservableProperty] private bool _menuOutsideSession = true;
    [ObservableProperty] private bool _isSessionPickerOpen;
    [ObservableProperty] private string _sessionPickerTitle = "";
    [ObservableProperty] private string _sessionClock = "";
    [ObservableProperty] private string _sessionElapsed = "";
    [ObservableProperty] private string _sessionControllerText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMenuVolume))] private int _volumePercent = -1;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _sessionHdrOn;
    [ObservableProperty] private string _sessionModeText = "";
    [ObservableProperty] private string _sessionAudioText = "";
    [ObservableProperty] private string _sessionFpsText = "";
    [ObservableProperty] private string _sessionOverlayText = "";

    private SessionFpsOptions? _menuFps;
    public bool IsFpsMenuAvailable => !IsSessionMenuPreview && _menuFps is { Limit: true };
    /// <summary>The FPS counter only needs RTSS itself (no rtss-cli); like the limit, it is a session thing.</summary>
    public bool IsFpsOverlayAvailable => !IsSessionMenuPreview && IsFullMenu && _menuFps is { Overlay: true };
    public bool IsSessionMenuLive => !IsSessionMenuPreview;

    private void ApplyMenuFps(SessionFpsOptions options)
    {
        if (_menuFps == options) return;
        _menuFps = options;
        OnPropertyChanged(nameof(IsFpsMenuAvailable));
        OnPropertyChanged(nameof(IsFpsOverlayAvailable));
    }

    /// <summary>"Back to the PC" in a session; "Close menu" in the preview, where there is no desk to restore.</summary>
    public string BackToPcText => LocalizationService.Get(IsSessionMenuPreview ? "CloseMenu" : "BackToPc");

    /// <summary>The screen the menu acts on: the session's game screen, or in the preview the chosen game screen if it is on, else the primary one.</summary>
    private MonitorInfo? PreviewMonitor => FocusRow?.Monitor is { IsActive: true } game ? game
        // The chosen game screen is often the TV, which is off until a session starts: use a live one.
        : (Monitors.FirstOrDefault(m => m.Monitor.IsPrimary && m.Monitor.IsActive) ?? Monitors.FirstOrDefault(m => m.Monitor.IsActive))?.Monitor;

    private string RequestedMenuDisplayId => (IsConsoleActive ? Engine.State.FocusMonitorId : FocusRow?.Monitor.StableId) ?? "";
    private ScreenRect? SessionBounds => IsSessionMenuOpen ? _menuBounds : IsConsoleActive
        ? Engine.State.FocusMonitorRect : PreviewMonitor is { } preview ? DisplayScreens.GetBounds(preview.Name) : null;
    private bool CanOpenSessionMenu => WindowsSession.IsInteractive && !_confirmingDisplay && !_operations.Busy && !IsUpdating && !IsLoading && !IsStarting && !IsRestoring
        && !IsSetupWizardOpen && ActiveDialog is null && !IsSessionMenuBusy && !IsSessionMenuOpen;
    private bool IsCurrentMenu(SessionMenuView? menu) =>
        WindowsSession.IsInteractive && menu is { IsClosing: false } && menu == _sessionMenu && IsSessionMenuOpen
        && !IsStarting && !IsRestoring && !IsUpdating && IsSessionMenuPreview != Engine.State.IsActive;

    partial void OnMenuOutsideSessionChanged(bool value)
    {
        SaveQuietly();
        // Turned off from the couch: what the menu turned on outside a session goes back to off.
        if (!value && !IsConsoleActive) { IsControllerMouseOn = false; IsCursorHidden = false; }
    }

    partial void OnIsSessionMenuPreviewChanged(bool value)
    {
        OnPropertyChanged(nameof(IsFpsMenuAvailable));
        OnPropertyChanged(nameof(IsFpsOverlayAvailable));
        OnPropertyChanged(nameof(IsSessionMenuLive));
        OnPropertyChanged(nameof(BackToPcText));
    }
    public string VolumeText => VolumePercent < 0 ? "—" : IsMuted ? LocalizationService.Get("Muted") : $"{VolumePercent}%";

    partial void OnVolumePercentChanged(int value) => OnPropertyChanged(nameof(VolumeText));
    partial void OnIsMutedChanged(bool value) => OnPropertyChanged(nameof(VolumeText));

    /// <summary>Select + Y, the tray, or consolemode://menu.</summary>
    public void ToggleSessionMenu() => _ = ToggleSessionMenuAsync();

    internal bool ShortcutMenuRoot { get; private set; }

    internal async Task ToggleSessionMenuAsync(bool fromShortcut = false)
    {
        if (!WindowsSession.Refresh()) return;
        if (_confirmingDisplay)
        {
            if (ShortcutDiagnostics.Enabled) AppLog.Write("Menu da sessão: confirmação de tela em andamento");
            return;
        }
        if (IsSessionMenuOpen)
        {
            if (IsSessionMenuBusy)
            {
                if (ShortcutDiagnostics.Enabled) AppLog.Write("Menu da sessão: alteração em andamento");
                return;
            }
            if (!IsSessionMenuPreview && !GameResumeService.SteamOverlayInFront()) DismissToGame();
            else CloseSessionMenu();
            return;
        }
        if (!CanOpenSessionMenu)
        {
            if (ShortcutDiagnostics.Enabled) AppLog.Write("Menu da sessão: indisponível no contexto atual");
            return;
        }
        var preview = !IsConsoleActive;
        var quick = fromShortcut && !preview;
        if (quick && GameResumeService.SteamOverlayInFront())
        {
            AppLog.Write("Menu da sessão: sobreposição do Steam em primeiro plano");
            return;
        }
        var id = RequestedMenuDisplayId;
        var target = await LookupMenuTargetAsync(id, preview, home: false);
        if (target is null || !CanOpenSessionMenu || preview == IsConsoleActive || id != RequestedMenuDisplayId)
        {
            if (ShortcutDiagnostics.Enabled) AppLog.Write("Menu da sessão: pedido cancelado ou contexto alterado");
            return;
        }
        if (quick && GameResumeService.SteamOverlayInFront())
        {
            AppLog.Write("Menu da sessão: o Steam assumiu o primeiro plano durante a consulta");
            return;
        }
        TryShowSessionMenu(target, preview, quick);
    }

    private Task<SessionMenuTarget?> LookupMenuTargetAsync(string id, bool preview, bool home)
    {
        Task<SessionMenuTarget> Read() => Task.Run(() =>
            SessionMenuTarget.Select(Engine.Monitors.CurrentLayout(), id, preview, DisplayScreens.GetBounds));
        static void Report(Exception ex) => AppLog.Write($"Menu da sessão: tela indisponível ({ex.GetType().Name})");
        var timeout = TimeSpan.FromMilliseconds(750);
        return home ? _menuLookup.ShowHomeAsync(Read, timeout, Report) : _menuLookup.ToggleAsync(Read, timeout, Report);
    }

    private void TryShowSessionMenu(SessionMenuTarget target, bool preview, bool quick = false)
    {
        try
        {
            ShowSessionMenu(target, preview, quick);
        }
        catch (Exception ex)
        {
            // A menu that fails to build must never take the app (and the session) down with it.
            AppLog.Write($"Menu da sessão: não abriu: {ex}");
            var failed = _sessionMenu;
            ResetSessionMenu();
            try { failed?.Close(); }
            catch (Exception close) { AppLog.Write($"Menu da sessão: falha ao fechar ({close.GetType().Name})"); }
        }
    }

    private void ResetSessionMenu()
    {
        _menuChange?.Cancel();
        _sessionRead++;
        _sessionMenu = null;
        _menuFps = null;
        _menuBounds = null;
        _menuMonitorId = "";
        IsSessionMenuOpen = false;
        ShortcutMenuRoot = false;
        IsQuickMenu = false;
        _menuHasHdr = false;
        IsSessionPickerOpen = false;
        SessionPickerOptions = [];
        DropSwitcher();
        StopSessionClock();
        DropSessionTour();
    }

    internal SessionMenuView CreateSessionMenu(ScreenRect? bounds)
    {
        if (_sessionHost is null or { IsClosed: true }) _sessionHost = new SessionMenuWindow();
        return _sessionHost.Open(this, bounds);
    }

    internal void ReleaseSessionHost()
    {
        if (_sessionHost is { IsClosed: false }) _sessionHost.Close();
        _sessionHost = null;
    }

    private void ShowSessionMenu(SessionMenuTarget target, bool preview, bool quick)
    {
        if (!preview) CaptureResumeGameTarget();
        IsSessionMenuPreview = preview;
        ShortcutMenuRoot = quick && target.Display is not null && target.Bounds is { Width: > 0, Height: > 0 };
        IsQuickMenu = ShortcutMenuRoot;
        _menuMonitorId = target.Display?.StableId ?? "";
        _menuBounds = target.Bounds;
        var menu = _sessionMenu = CreateSessionMenu(target.Bounds);
        menu.Dismissed += dismissed =>
        {
            if (ReferenceEquals(dismissed, _sessionMenu)) ResetSessionMenu();
        };
        ResetMenuVolume();
        ClearSessionGame();
        SessionNotice = CanEditMenuDisplay ? "" : LocalizationService.Get("SessionDisplayUnavailable");
        SessionModeText = "";
        SessionHdrOn = false;
        IsSessionMenuOpen = true;
        IsSessionPickerOpen = false;
        ControlFsInstalled = ControlFsService.FindExe() is not null;
        // A failed install is offered again each time the menu opens (the connection may be back).
        if (!ControlFsInstalling) ControlFsInstallFailed = false;
        ControlFsJustInstalled = false;
        RefreshJoyChromiumRow();
        DetectController();
        RefreshSessionController();
        StartSessionClock();
        _ = RefreshBatteryAsync();
        menu.Activate();
        if (!IsCurrentMenu(menu)) return;
        menu.BringToFront();
        _ = LoadSessionValuesAsync(target);
        if (IsQuickMenu) _ = ReadQuickOptionsAsync();
        else _ = RefreshSwitcherAsync();
        AppLog.Write(IsSessionMenuPreview ? "Menu da sessão: aberto (prévia, fora da sessão)" : "Menu da sessão: aberto");
    }

    /// <summary>
    /// Once per session, a few seconds in (the game UI is up by then): a corner toast telling
    /// how to open this menu, with the combo written for the pad in use.
    /// </summary>
    private async Task ShowSessionHintAsync()
    {
        var started = Engine.State.SessionStartedAt;
        await Task.Delay(TimeSpan.FromSeconds(5));
        _dispatcher.TryEnqueue(() =>
        {
            if (!IsConsoleActive || IsSessionMenuOpen || Engine.State.SessionStartedAt != started) return;
            try
            {
                // A tray start can bypass the visible Home page and its controller detection.
                DetectController();
                _ = new SessionHintWindow(LocalizationService.Get("SessionMenuTitle"),
                    MenuSessionHint,
                    Engine.State.FocusMonitorRect, TimeSpan.FromSeconds(7));
                AppLog.Write("Menu da sessão: aviso exibido");
            }
            catch (Exception ex)
            {
                AppLog.Write($"Menu da sessão: aviso: {ex.Message}");
            }
        });
    }

    [RelayCommand]
    private void CloseSessionMenu()
    {
        _menuChange?.Cancel();
        IsSessionPickerOpen = false;
        _sessionMenu?.CloseAnimated();
    }

    /// <summary>B: closes the picker first, then the menu.</summary>
    public void SessionMenuBack()
    {
        if (IsSessionPickerOpen) IsSessionPickerOpen = false;
        else if (IsSessionMenuBusy) CloseSessionMenu(); // Cancels a pending display trial.
        else if (IsQuickMenu != ShortcutMenuRoot) IsQuickMenu = ShortcutMenuRoot;
        else if (IsSessionMenuPreview) CloseSessionMenu();
        else DismissToGame();
    }

    private void StartSessionClock()
    {
        _sessionClockTimer ??= _dispatcher.CreateTimer();
        _sessionClockTimer.IsRepeating = false;
        _sessionClockTimer.Tick -= OnSessionClockTick;
        _sessionClockTimer.Tick += OnSessionClockTick;
        RefreshSessionHeader();
    }

    private void StopSessionClock()
    {
        if (_sessionClockTimer is null) return;
        _sessionClockTimer.Stop();
        _sessionClockTimer.Tick -= OnSessionClockTick;
    }

    private void OnSessionClockTick(DispatcherQueueTimer sender, object args) => RefreshSessionHeader();

    private void RefreshSessionHeader()
    {
        if (!IsSessionMenuOpen || _sessionClockTimer is null) return;
        var now = DateTime.Now;
        SessionClock = now.ToString("HH:mm");
        var started = IsSessionMenuPreview ? null : Engine.State.SessionStartedAt;
        SessionElapsed = IsSessionMenuPreview ? "" : LocalizationService.Get("SessionElapsed", SessionMenuMath.FormatElapsed(now - (started ?? now)));
        _sessionClockTimer.Interval = SessionMenuMath.NextHeaderDelay(now, started);
        _sessionClockTimer.Start();
    }

    private void RefreshSessionController()
    {
        SessionControllerText = _detectedControllerFamily switch
        {
            ControllerFamily.Xbox => LocalizationService.Get("ControllerXbox"),
            ControllerFamily.PlayStation => LocalizationService.Get("ControllerPlaystation"),
            ControllerFamily.Other => LocalizationService.Get("ControllerOther"),
            _ => LocalizationService.Get("ControllerNone")
        };
    }

    private void ResetMenuVolume()
    {
        _volumeRevision++;
        _volumeEndpoint = null;
        VolumePercent = -1;
        IsMuted = false;
        SessionAudioText = "";
    }

    private async Task LoadSessionValuesAsync(SessionMenuTarget? initial = null)
    {
        var menu = _sessionMenu;
        if (!IsCurrentMenu(menu)) return;
        var read = ++_sessionRead;
        try { await ReadMenuValuesAsync(read, menu, initial); }
        catch (Exception ex)
        {
            if (read == _sessionRead && IsCurrentMenu(menu)) MenuActionFailed(ex);
        }
    }

    private async Task ReadMenuValuesAsync(int read, SessionMenuView? menu, SessionMenuTarget? initial)
    {
        var revision = _volumeRevision;
        var state = Engine.State;
        var displayId = _menuMonitorId;
        await _volumeWrites.Idle;
        if (read != _sessionRead || !IsCurrentMenu(menu)) return;
        var preview = IsSessionMenuPreview;
        var (mode, hdr, audio, bounds, fpsOptions) = await Task.Run(() =>
        {
            var screen = initial is not null ? initial.Display : displayId.Length > 0
                ? GameScreenReadiness.Unique(Engine.Monitors.CurrentLayout(), displayId) : null;
            var current = screen?.ActiveLayout;
            var modeText = current is null ? "—" : SavedDisplayMode.From(current).Label;
            var hdrOn = screen is { IsActive: true } ? Engine.Video.ReadHdrSetting(screen.Name, screen.DevicePath) : null;
            var rect = initial is not null ? initial.Bounds
                : screen is null ? null : GameScreenReadiness.VerifiedBounds(screen, DisplayScreens.GetBounds);
            return (modeText, hdrOn, Engine.Audio.ReadMenuVolume(), rect, Engine.Rtss.ReadMenuOptions(preview));
        });
        if (read != _sessionRead || !IsCurrentMenu(menu)) return;
        if (displayId.Length > 0)
        {
            _menuBounds = bounds;
            if (bounds is not null && initial is null) menu?.UpdateBounds(bounds);
        }
        SessionModeText = mode;
        _menuHasHdr = hdr.HasValue;
        SessionHdrOn = hdr == true;
        OnPropertyChanged(nameof(ShowMenuHdr));
        SessionAudioText = audio.Name ?? LocalizationService.Get("AudioNoChange");
        if (revision == _volumeRevision || _volumeEndpoint != audio.Endpoint)
        {
            _volumeEndpoint = audio.Endpoint;
            VolumePercent = audio.Percent;
            IsMuted = audio.Muted;
        }
        SessionFpsText = state.FpsLimit > 0 ? $"{state.FpsLimit} FPS" : LocalizationService.Get("FpsNoLimit");
        SessionOverlayText = FpsOverlayShortName;
        ApplyMenuFps(fpsOptions);
        await LoadSessionGameAsync(read);
    }

    /// <summary>Left/Right on the volume row.</summary>
    public void ChangeVolume(int direction)
    {
        if (!IsCurrentMenu(_sessionMenu) || IsSessionMenuBusy || VolumePercent < 0 || _volumeEndpoint is not { } id) return;
        var next = SessionMenuMath.StepVolume(VolumePercent, direction);
        if (next == VolumePercent && !IsMuted) return;
        VolumePercent = next;
        IsMuted = false;
        _ = WriteVolumeAsync(new(id, next, false));
    }

    [RelayCommand]
    private void ToggleMute()
    {
        if (!IsCurrentMenu(_sessionMenu) || IsSessionMenuBusy || _volumeEndpoint is not { } id) return;
        IsMuted = !IsMuted;
        _ = WriteVolumeAsync(new(id, null, IsMuted));
    }

    private async Task WriteVolumeAsync(VolumeChange change)
    {
        var revision = ++_volumeRevision;
        var error = await _volumeWrites.Schedule(change);
        if (error is null || revision != _volumeRevision) return;
        AppLog.Write($"Volume: falha ao ajustar a saída ({error.GetType().Name})");
        if (!IsCurrentMenu(_sessionMenu)) return;
        SessionNotice = LocalizationService.Get("SessionActionFailed");
        ResetMenuVolume();
        await LoadSessionValuesAsync();
    }

    private static PickerItem[] PickerRows(IEnumerable<(string Text, string Value, bool Selected)> options) =>
        options.Select(o => new PickerItem(o.Text, o.Value, o.Selected)).ToArray();

    private PickerItem[] ReadModeChoices(string displayId)
    {
        var modes = GameDisplayMode.ReadOptions(displayId, Engine.Monitors.CurrentLayout,
            DxgiDisplayModes.Supported, out var current);
        return modes.Select(m => new PickerItem(m.Label, m.Key, current is not null && m.Width == current.Width
            && m.Height == current.Height && DisplayRate.Matches(m, current.Frequency, current.ExactRate, false))
            { Mode = m }).ToArray();
    }

    private PickerItem[] ReadAudioChoices()
    {
        if (!Engine.CanSwitchAudio) return [];
        var inventory = Engine.Audio.ActiveSnapshot();
        if (inventory is null) return [];
        return inventory.Devices.Where(d => d.IsActive)
            .Select(d => new PickerItem(d.Name, inventory.Find(d.FriendlyId)!.Value.Id, d.IsDefault)).ToArray();
    }

    // Keep the initiating button focusable. The busy veil absorbs other input,
    // but closing the menu during device enumeration remains possible.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task OpenSessionPickerAsync(string key)
    {
        if (key == "mode" && !CanEditMenuDisplay) return;
        var menu = _sessionMenu;
        if (!IsCurrentMenu(menu) || IsSessionMenuBusy || IsSessionPickerOpen || IsSessionTourOpen) return;
        SessionNotice = "";
        var displayId = _menuMonitorId;
        PickerItem[] options;
        string title;
        try
        {
            switch (key)
            {
                case "mode":
                    IsSessionMenuBusy = true;
                    title = LocalizationService.Get("ResolutionRefreshCard");
                    options = await Task.Run(() => ReadModeChoices(displayId));
                    break;
                case "audio":
                    IsSessionMenuBusy = true;
                    title = LocalizationService.Get("AudioOutputCard");
                    options = await Task.Run(ReadAudioChoices);
                    break;
                case "overlay" when IsFpsOverlayAvailable:
                case "fps" when IsFpsMenuAvailable:
                    // RTSS or its helper may have disappeared while the menu was open.
                    IsSessionMenuBusy = true;
                    var read = _sessionRead;
                    var latest = await Task.Run(() => Engine.Rtss.ReadMenuOptions(preview: false));
                    if (!IsCurrentMenu(menu) || read != _sessionRead) return;
                    ApplyMenuFps(latest);
                    if (key == "overlay" ? !latest.Overlay : !latest.Limit)
                    {
                        SessionNotice = LocalizationService.Get("SessionOptionsUnavailable");
                        return;
                    }
                    if (key == "overlay")
                    {
                        title = LocalizationService.Get("FpsOverlayCard");
                        options = PickerRows(OverlayPickerOptions());
                        break;
                    }
                    var fps = Engine.State.FpsLimit;
                    title = LocalizationService.Get("FpsCard");
                    options = FpsLimits.Choices(fps, ReadFpsLimit(), Engine.State.GameBaseline?.AppliedLimit)
                        .Select(f => new PickerItem(FpsLimits.Label(f), f.ToString(), fps == f)).ToArray();
                    break;
                case "profile" when _sessionGameId != GameKey.None && !IsSessionMenuPreview:
                    title = LocalizationService.Get("GameProfileRow");
                    options = PickerRows(SessionProfileOptions());
                    break;
                default:
                    return;
            }
        }
        catch (Exception ex)
        {
            if (IsCurrentMenu(menu)) MenuActionFailed(ex);
            return;
        }
        finally { IsSessionMenuBusy = false; }

        if (!IsCurrentMenu(menu)) return;
        if (options.Length == 0)
        {
            SessionNotice = LocalizationService.Get("SessionOptionsUnavailable");
            return;
        }
        _sessionPickerKey = key;
        SessionPickerFocusIndex = key == "overlay" ? 0 : -1;
        SessionPickerTitle = title;
        SessionPickerOptions = options;
        IsSessionPickerOpen = true;
    }

    [RelayCommand]
    private async Task PickSessionOptionAsync(PickerItem? item)
    {
        if (item is null || !IsCurrentMenu(_sessionMenu) || !IsSessionPickerOpen || IsSessionMenuBusy
            || !SessionPickerOptions.Any(row => ReferenceEquals(row, item))) return;
        if (_sessionPickerKey == "overlay")
        {
            ChangeOverlaySetting(item.Value);   // the counter picker stays open
            return;
        }
        if (_sessionPickerKey == "profile")
        {
            IsSessionPickerOpen = false;
            var game = _sessionGameId;
            var name = _sessionGameName;
            await RunSessionActionAsync(() => PickSessionProfileAsync(item.Value, game, name));
            return;
        }
        IsSessionPickerOpen = false;
        var key = _sessionPickerKey;
        if (key == "audio") ResetMenuVolume();
        if (key == "mode")
        {
            if (item.Mode is { } mode) await ChangeSessionDisplayAsync(mode, null);
            return;
        }
        await RunSessionActionAsync(() => Task.Run(() =>
        {
            var state = Engine.State;
            switch (key)
            {
                case "audio":
                    Engine.SelectMenuOutput(item.Value);
                    break;
                case "fps":
                    var result = Engine.Rtss.SetLimit(int.Parse(item.Value), state);
                    if (!result.Success) throw new InvalidOperationException(result.Message);
                    break;
            }
        }));
    }

    [RelayCommand]
    private Task ToggleSessionHdrAsync() => ChangeSessionDisplayAsync(null, !SessionHdrOn);

    private async Task ChangeSessionDisplayAsync(SavedDisplayMode? mode, bool? hdr)
    {
        if (!CanEditMenuDisplay || _menuChange is not null || !IsCurrentMenu(_sessionMenu)) return;
        using var change = _menuChange = new CancellationTokenSource();
        var id = _menuMonitorId;
        try
        {
            await RunSessionActionAsync(async () =>
            {
                var decision = await Task.Run(() => Engine.PreviewDisplay(id, mode, hdr, change.Token));
                if (!change.IsCancellationRequested) ShowDisplayDecision(decision);
            });
        }
        finally
        {
            _menuChange = null;
            NotifyStartState();
        }
    }

    private void ShowDisplayDecision(DisplayDecision decision)
    {
        if (decision is DisplayDecision.Unchanged or DisplayDecision.Accepted) return;
        var text = decision switch
        {
            DisplayDecision.Reverted => LocalizationService.Get("DisplayReverted"),
            DisplayDecision.Pending => LocalizationService.Get("VideoRestorePending", LocalizationService.Get("RestoreSetup")),
            _ => LocalizationService.Get("SessionActionFailed")
        };
        if (IsCurrentMenu(_sessionMenu)) SessionNotice = text;
        else if (!IsRestoring) SetStatus(text, Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
    }

    private void MenuActionFailed(Exception ex)
    {
        AppLog.Write($"Menu da sessão: falha na operação ({ex.GetType().Name})");
        SessionNotice = LocalizationService.Get("SessionActionFailed");
    }

    /// <summary>Do not run a queued change from a closed menu after a tick or a restore.</summary>
    private async Task RunSessionActionAsync(Func<Task> action)
    {
        var menu = _sessionMenu;
        if (!IsCurrentMenu(menu) || IsSessionMenuBusy) return;
        SessionNotice = "";
        IsSessionMenuBusy = true;
        try
        {
            var accepted = false;
            await _operations.RunAsync(async () =>
            {
                if (!IsCurrentMenu(menu)) return;
                accepted = true;
                await action();
            });
            if (!accepted && IsCurrentMenu(menu)) SessionNotice = LocalizationService.Get("SessionActionFailed");
        }
        catch (Exception ex)
        {
            if (IsCurrentMenu(menu)) MenuActionFailed(ex);
        }
        finally { IsSessionMenuBusy = false; }
        if (IsCurrentMenu(menu)) await LoadSessionValuesAsync();
        if (IsQuickMenu && IsCurrentMenu(menu)) await ReadQuickOptionsAsync();
    }

    /// <summary>Whether ControlFS is installed; decides what the pinned row says. Read each time the menu opens.</summary>
    [ObservableProperty] private bool _controlFsInstalled;

    /// <summary>The install asked from the row is running (it goes on if the menu is closed meanwhile).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ControlFsRowText))] private bool _controlFsInstalling;
    /// <summary>Download of the setup, 0 to 100; 100 while the setup itself runs.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ControlFsRowText))] private double _controlFsProgress;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ControlFsRowText))] private bool _controlFsSetupRunning;
    /// <summary>The install failed: the row says so and the next press opens the download page instead.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ControlFsRowText))] private bool _controlFsInstallFailed;
    /// <summary>Installed from the row while this menu was open: the row says it is ready to open.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ControlFsRowText))] private bool _controlFsJustInstalled;

    public string ControlFsRowText =>
        ControlFsSetupRunning ? Texts.ControlFsInstalling
        : ControlFsInstalling ? LocalizationService.Get("ControlFsDownloading", (int)ControlFsProgress)
        : ControlFsJustInstalled ? Texts.ControlFsInstalled
        : ControlFsInstalled ? Texts.ControlFsOpen
        : ControlFsInstallFailed ? Texts.ControlFsInstallFailed
        : Texts.ControlFsMissing;
    partial void OnControlFsInstalledChanged(bool value) => OnPropertyChanged(nameof(ControlFsRowText));

    /// <summary>
    /// The pinned "File explorer (ControlFS)" row: the menu closes and ControlFS (a separate app, controller-first)
    /// opens or comes to the front. Without it installed, the same press downloads and installs it (the row shows
    /// the progress) and the next press opens it; if that fails, the next press opens its download page. Outside a session it
    /// works the same, so it can be tried in the preview.
    /// </summary>
    [RelayCommand]
    private void OpenControlFs()
    {
        if (ControlFsInstalling) return;
        var installed = ControlFsService.FindExe() is not null;
        ControlFsInstalled = installed;
        if (!installed && !ControlFsInstallFailed)
        {
            _ = InstallControlFsAsync();
            return;
        }
        var screen = SessionBounds;
        CloseSessionMenu();
        if (installed && ControlFsService.Open())
        {
            _ = Task.Run(() => ControlFsService.EnsureFullScreen(screen));
            return;
        }
        AppLog.Write("ControlFS: não instalado, abrindo a página de download");
        ControlFsService.OpenDownloadPage();
    }

    private async Task InstallControlFsAsync()
    {
        ControlFsProgress = 0;
        ControlFsInstalling = true;
        AppLog.Write("ControlFS: não instalado, baixando e instalando a pedido do menu");
        try
        {
            var progress = new Progress<double>(p =>
            {
                if (!ControlFsInstalling) return;   // a late report, after it ended
                if (double.IsPositiveInfinity(p)) ControlFsSetupRunning = true;
                else ControlFsProgress = p * 100;
            });
            await Task.Run(() => ControlFsInstaller.InstallAsync(progress));
            AppLog.Write("ControlFS: instalado");
            ControlFsInstalled = true;
            ControlFsJustInstalled = true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"ControlFS: instalar: {ex.Message}");
            ControlFsInstallFailed = true;
        }
        finally
        {
            ControlFsSetupRunning = false;
            ControlFsInstalling = false;
        }
        // Not opened from here: by now the menu may have lost the foreground (or be gone), and ControlFS would come up
        // behind the game. The row says it is installed; the next A opens it like any other time.
    }

    [RelayCommand]
    private async Task RestoreFromMenuAsync()
    {
        var preview = IsSessionMenuPreview;
        CloseSessionMenu();
        // In the preview there is no session and no backup: closing is all there is to do.
        if (!preview) await RestoreNowAsync();
    }

    [RelayCommand]
    private async Task ExitFromMenuAsync()
    {
        var preview = IsSessionMenuPreview;
        CloseSessionMenu();
        if (!preview || SessionInProgress) await RestoreNowAsync();
        Application.Current.Exit();
    }
}
