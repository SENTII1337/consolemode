using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public ConsoleEngine Engine { get; } = new();

    public ObservableCollection<MonitorRowViewModel> Monitors { get; } = [];
    public ObservableCollection<ComboOption> HideStrategies { get; } = [];
    public ObservableCollection<ComboOption> LaunchOptions { get; } = [];
    public ObservableCollection<ComboOption> FpsOptions { get; } = [];
    public ObservableCollection<ComboOption> AudioOptions { get; } = [];
    public ObservableCollection<ComboOption> LanguageOptions { get; } = [];
    public ObservableCollection<string> SummaryItems { get; } = [];
    public LocalizedStrings Texts => LocalizationService.Texts;

    private static readonly int[] FpsPresets = [30, 48, 50, 59, 60, 72, 75, 90, 120, 144];
    private const int FpsCustomValue = -1;
    private const double LayoutMaxWidth = 1100;
    private const double LayoutMaxHeight = 300;
    private const double TileInset = 6;

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private CancellationTokenSource? _loopCts;
    private readonly SessionOperations _operations = new();
    public bool SessionInProgress => IsConsoleActive || IsStarting || IsRestoring || _operations.Busy;
    private bool _applying;
    private bool _settingsLoaded;
    private bool _emptyDisplayWarning;

    /// <summary>Last config read from disk; monitor fields survive a failed monitor listing.</summary>
    private ConfigRead _currentConfig = new(new AppConfig());
    private AppConfig _loadedConfig => _currentConfig.Settings;
    internal string SavedFullscreenMode => _loadedConfig.FullscreenMode;
    internal bool RestorePending => !IsConsoleActive && !IsRestoring &&
        (Engine.DesktopRestorePending || Engine.DisplayTrialPending || Engine.Video.RestorePending || Engine.Rtss.RestorePending || Engine.PowerPlan.Pending
            || Engine.RestoreHadErrors || Engine.FocusMode.LastErrorKey == "FocusModeRestoreFailed");
    public bool CanEmergencyRestore => !IsRestoring && (IsStarting || IsConsoleActive || RestorePending);
    public bool ShowRecoveryAction => CanEmergencyRestore && !IsConsoleActive;
    internal bool AcceptStartCancellation => IsStarting && IsMainWindowActive && ActiveDialog is null && !_confirmingDisplay;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmergencyHint))]
    private bool _emergencyKeyRegistered;
    public string EmergencyHint => EmergencyKeyRegistered
        ? LocalizationService.Get("EmergencyKey", "Ctrl + Alt + Shift + R")
        : LocalizationService.Get("EmergencyKeyUnavailable", LocalizationService.Get("RestoreSetup"));
    private List<AudioDevice> _availableAudioDevices = [];

    public MainViewModel() => LocalizationService.LanguageChanged += OnLanguageChanged;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _hasMonitors;
    [ObservableProperty] private bool _isConsoleActive;
    [ObservableProperty] private bool _isStarting;
    [ObservableProperty] private bool _isRestoring;
    [ObservableProperty] private bool _isStatusOpen;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private InfoBarSeverity _statusSeverity = InfoBarSeverity.Informational;
    [ObservableProperty] private string _summaryTitle = "";
    [ObservableProperty] private string _activeDescText = "";
    [ObservableProperty] private bool _isPlayniteAvailable = true;
    [ObservableProperty] private string _fpsStatusText = "";
    [ObservableProperty] private string _audioHintText = LocalizationService.Get("AudioHint");
    [ObservableProperty] private ComboOption? _selectedHideStrategy;
    [ObservableProperty] private ComboOption? _selectedLaunch;
    [ObservableProperty] private ComboOption? _selectedFps;
    [ObservableProperty] private ComboOption? _selectedAudio;
    [ObservableProperty] private ComboOption? _selectedLanguage;
    [ObservableProperty] private string _customFpsText = "60";
    [ObservableProperty] private bool _showCustomFps;
    [ObservableProperty] private bool _isFpsAvailable;
    [ObservableProperty] private bool _hdrEnable;
    [ObservableProperty] private bool _vrrEnable;
    [ObservableProperty] private bool _lowResourceMode;
    private GamingResources GamingPolicy => new(LowResourceMode);
    [ObservableProperty] private bool _focusModeEnabled = true;
    [ObservableProperty] private MonitorRowViewModel? _selectedMonitor;
    [ObservableProperty] private MonitorRowViewModel? _focusRow;

    public string AppVersion => UpdateService.CurrentVersion;

    public bool HasSelectedMonitor => SelectedMonitor is not null;
    public bool HasFocusRow => FocusRow is not null;
    public bool CanRefresh => !_rtssBusy && !IsLoading && !IsStarting && !IsRestoring && !IsConsoleActive
        && !IsUpdating && !IsDiscoveringSamsungTv && !IsTestingTv && !IsSessionMenuOpen;
    public bool IsNativeConsoleMenu => IsConsoleActive && Engine.State.NativeMenuSession;
    public bool ShowActiveSession => IsConsoleActive && !IsNativeConsoleMenu;
    public bool IsIdle => !IsConsoleActive || IsNativeConsoleMenu;
    private bool CanPrepareDisplay => DisplayPreferences.CanPrepare(FocusRow?.Monitor, IsTvEnabled);
    public bool CanStart => HasMonitors && CanPrepareDisplay && CanDiscoverSamsungTv && !IsLoading && !IsStarting && !IsRestoring && !IsUpdating
        && (!IsConsoleActive || IsNativeConsoleMenu && Engine.State.FullscreenMode == ConsoleMenuSession.Mode
            && !Engine.LibraryBusy && SelectedLaunch?.Value != ConsoleMenuSession.Mode);
    public bool ShowTiles => HasMonitors && IsIdle;
    public bool ShowEmpty => !HasMonitors && !IsLoading && !IsConsoleActive;
    public string StartButtonText => LocalizationService.Get(IsStarting ? "StartEntering" : IsNativeConsoleMenu ? "ConsoleMenuLaunch" : "StartNow");
    public string LaunchDescription => SelectedLaunch?.Value switch
    {
        ConsoleMenuSession.Mode => LocalizationService.Get("LaunchConsoleMenuDescription"),
        "playnite" => LocalizationService.Get("LaunchPlayniteDescription"),
        "xboxMode" => LocalizationService.Get("LaunchXboxDescription"),
        var custom when CustomApp.IsEntryMode(custom) => LocalizationService.Get("LaunchCustomAppDescription"),
        _ => LocalizationService.Get("LaunchSteamDescription")
    };
    public string FocusModeDescription => FocusRow is null
        ? LocalizationService.Get("FocusChoose")
        : LocalizationService.Get("FocusApplied", FocusRow.Name);

    partial void OnHasMonitorsChanged(bool value) => NotifyStartState();
    partial void OnIsRestoringChanged(bool value)
    {
        if (value) CancelPendingMenu();
        NotifyStartState();
    }
    partial void OnIsLoadingChanged(bool value)
    {
        if (value) CancelPendingMenu();
        NotifyStartState();
        ScheduleLaunchLogos();
    }

    partial void OnIsStartingChanged(bool value)
    {
        if (value) CancelPendingMenu();
        NotifyStartState();
        ScheduleLaunchLogos();
    }
    partial void OnIsConsoleActiveChanged(bool value)
    {
        UpdateHomeArt();
        if (!value) ClearResumeGameTarget();
        UpdateBatteryPolling();
        OnPropertyChanged(nameof(IsIdle));
        NotifyStartState();
        ResetSessionPointer();
        if (value) _ = ShowSessionHintAsync();
    }
    partial void OnFocusRowChanged(MonitorRowViewModel? value)
    {
        OnPropertyChanged(nameof(HasFocusRow));
        OnPropertyChanged(nameof(FocusScreenName));
        OnPropertyChanged(nameof(FocusModeDescription));
        OnPropertyChanged(nameof(TvSamsungInputStatus));
        NotifyStartState();
    }

    private void NotifyStartState()
    {
        OnPropertyChanged(nameof(CanEditSamsung));
        OnPropertyChanged(nameof(CanRequestSamsungStandby));
        OnPropertyChanged(nameof(CanCancelTv));
        OnPropertyChanged(nameof(CanEmergencyRestore));
        OnPropertyChanged(nameof(ShowRecoveryAction));
        OnPropertyChanged(nameof(CanManageRtss));
        OnPropertyChanged(nameof(IsNativeConsoleMenu));
        OnPropertyChanged(nameof(ShowActiveSession));
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanRefresh));
        OnPropertyChanged(nameof(ShowTiles));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(StartButtonText));
        OnPropertyChanged(nameof(CanLaunchLibraryGame));
    }

    /// <param name="interactive">False for --start: no tour while the window stays hidden.</param>
    internal Task InitializeAsync(ConfigRead initial, bool interactive = true) =>
        _operations.RunAsync(() => InitializeCoreAsync(initial, interactive));

    private async Task InitializeCoreAsync(ConfigRead initial, bool interactive)
    {
        Engine.UiInvoker = TryRunOnUi;
        Engine.ConfirmDisplay = ConfirmOnGameScreen;
        Engine.DisplayResult = decision => _dispatcher.TryEnqueue(() => ShowDisplayDecision(decision));
        IsLoading = true;
        // A session that never got to its restore (the app died, the PC lost power): undo it before anything else.
        var recovered = false;
        try
        {
            recovered = await Task.Run(() =>
            {
                if (File.Exists(AppPaths.BackupRtssFpsFile)) Engine.Rtss.Discover(initial.Settings.RtssPath);
                return Engine.RecoverInterruptedSession();
            });
        }
        catch (Exception ex) { AppLog.Write($"Recuperação: {ex.Message}"); }
        await ReloadAsync(initial);
        if (!ShowRestoreWarning() && recovered && !_currentConfig.RequiresReview)
            SetStatus(LocalizationService.Get("SessionRecovered"), InfoBarSeverity.Warning);
        // Save the detected defaults so the tray/shortcut work right away.
        if (initial.FirstRun && HasMonitors) TrySave(BuildConfig());
        InitializeAppSettings();
        if (Activity.Hints)
        {
            DetectController();
            _ = RecheckControllerAsync();
        }
        StartBatteryPolling();
        if (interactive || IsMainWindowActive) _ = EnsureBackgroundAsync();
        // App offers setup once the opening is gone and the window's XamlRoot is ready.
        _ = CheckForUpdatesOnStartupAsync();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (IsSessionMenuOpen)
        {
            RefreshSessionController();
            RefreshSessionHeader();
        }
        OnPropertyChanged(nameof(StartButtonText));
        OnPropertyChanged(nameof(LaunchDescription));
        OnPropertyChanged(nameof(CustomAppName));
        OnPropertyChanged(nameof(CustomAppPathText));
        OnPropertyChanged(nameof(FocusModeDescription));
        OnPropertyChanged(nameof(TvSamsungInputStatus));
        OnPropertyChanged(nameof(InstallKindText));
        RefreshSamsungOptions();
        OnPropertyChanged(nameof(UpdateActionText));
        if (IsConsoleActive) ActiveDescText = DescribeActive(_loadedConfig);
        if (IsStatusOpen) IsStatusOpen = false;
        if (!_applying) BuildLocalizedOptions();
        foreach (var monitor in Monitors) monitor.RefreshLocalizedText();
        UpdateSummary();
        RefreshUpdateStrings();
        // WinUI observes the x:Bind function name as well as each boolean argument.
        OnPropertyChanged(nameof(OnOff));
        RefreshHomeButtonHint();
        RefreshControllerWakeText();
        RefreshGameProfileTexts();
        OnPropertyChanged(nameof(StartPageText));
        NotifyPowerPlan();
        OnPropertyChanged(nameof(EmergencyHint));
        if (IsLibraryTab) FilterLibrary(reset: false);
        RefreshConsoleTexts();
    }

    private void BuildLocalizedOptions(AppConfig? saved = null)
    {
        var hideValue = saved?.HideStrategy ?? SelectedHideStrategy?.Value ?? "disconnect";
        var launchValue = saved is null ? SelectedLaunch?.Value ?? "bigPicture" : CustomApp.LaunchValue(saved, _customApps);
        var fpsValue = SelectedFps?.Value ?? "0";
        var audioValue = saved is null ? SelectedAudio?.Value ?? ""
            : saved.AudioAutoSwitch ? ConsoleEngine.AudioOnConnectId : saved.AudioDeviceId ?? "";
        var wasApplying = _applying;
        _applying = true;
        try
        {
            HideStrategies.Clear();
            HideStrategies.Add(new ComboOption { Text = LocalizationService.Get("StrategyDisconnect"), Value = "disconnect" });
            HideStrategies.Add(new ComboOption { Text = LocalizationService.Get("StrategyBlack"), Value = "blackCurtain" });
            HideStrategies.Add(new ComboOption { Text = LocalizationService.Get("StrategyTurnOff"), Value = "turnOff" });
            SelectedHideStrategy = HideStrategies.FirstOrDefault(x => x.Value == hideValue) ?? HideStrategies[0];

            RebuildLaunchOptions(launchValue);

            FpsOptions.Clear();
            FpsOptions.Add(new ComboOption { Text = LocalizationService.Get("FpsNoLimit"), Value = "0" });
            foreach (var fps in FpsPresets)
                FpsOptions.Add(new ComboOption { Text = $"{fps} FPS", Value = fps.ToString() });
            FpsOptions.Add(new ComboOption { Text = LocalizationService.Get("FpsCustom"), Value = FpsCustomValue.ToString() });
            SelectedFps = FpsOptions.FirstOrDefault(x => x.Value == fpsValue) ?? FpsOptions[0];
            ShowCustomFps = SelectedFps.Value == FpsCustomValue.ToString();

            if (LanguageOptions.Count == 0)
            {
                foreach (var language in LocalizationService.SupportedLanguages)
                    LanguageOptions.Add(new ComboOption { Text = language.NativeName, Value = language.Code });
            }

            BuildFpsOverlayOptions();
            BuildAudioOptions(audioValue);
            BuildControllerLayoutOptions();
            BuildIntroStyleOptions();
            BuildTvOptions();
            NotifyRtss();
        }
        finally
        {
            _applying = wasApplying;
        }
    }

    /// <summary>
    /// The launchers: Steam, Playnite (when installed), Xbox and each custom app by its exe's name; then the Home tiles.
    /// Keeps the one in use, or picks the given one.
    /// </summary>
    private void RebuildLaunchOptions(string? select = null)
    {
        var value = select ?? SelectedLaunch?.Value ?? "bigPicture";
        var wasApplying = _applying;
        _applying = true;
        try
        {
            LaunchOptions.Clear();
            LaunchOptions.Add(new ComboOption { Text = LocalizationService.Get("LaunchConsoleMenu"), Value = ConsoleMenuSession.Mode });
            LaunchOptions.Add(new ComboOption { Text = LocalizationService.Get("LaunchSteam"), Value = "bigPicture" });
            if (IsPlayniteAvailable)
                LaunchOptions.Add(new ComboOption { Text = LocalizationService.Get("LaunchPlaynite"), Value = "playnite" });
            LaunchOptions.Add(new ComboOption { Text = LocalizationService.Get("LaunchXbox"), Value = "xboxMode" });
            foreach (var app in _customApps)
                LaunchOptions.Add(new ComboOption { Text = DetailsFor(app.Path).Name, Value = CustomApp.EntryMode(app.Id) });
            SelectedLaunch = LaunchOptions.FirstOrDefault(x => x.Value == value) ?? LaunchOptions[0];
            RebuildLaunchTiles();
        }
        finally
        {
            _applying = wasApplying;
        }
        OnPropertyChanged(nameof(IsCustomApp));
        OnPropertyChanged(nameof(LaunchDescription));
    }

    private void BuildAudioOptions(string selectedValue)
    {
        AudioOptions.Clear();
        AudioOptions.Add(new ComboOption { Text = LocalizationService.Get("AudioNoChange"), Value = "" });
        AudioOptions.Add(new ComboOption { Text = LocalizationService.Get("AudioOnConnect"), Value = ConsoleEngine.AudioOnConnectId });
        foreach (var device in _availableAudioDevices)
            AudioOptions.Add(new ComboOption
            {
                Text = device.IsActive ? device.Name : $"{device.Name}{LocalizationService.Get("AudioDisabledSuffix")}",
                Value = device.FriendlyId
            });
        AudioHintText = LocalizationService.Get("AudioHint");
        var selected = AudioOptions.FirstOrDefault(x => string.Equals(x.Value, selectedValue, StringComparison.OrdinalIgnoreCase));
        if (selected is null && !string.IsNullOrWhiteSpace(selectedValue))
        {
            var name = AudioNaming.SavedName(_availableAudioDevices, selectedValue, _loadedConfig.AudioDeviceName);
            selected = new ComboOption { Text = LocalizationService.Get("AudioUnavailable", name), Value = selectedValue };
            AudioOptions.Add(selected);
        }
        SelectedAudio = selected ?? AudioOptions[0];
    }

    /// <summary>--start / tray: enter console mode with the saved config.</summary>
    public async Task<bool> TryAutoStartAsync()
    {
        await RetryMissingDisplaysAsync();
        if (_currentConfig.WarningKey is { } warning)
        {
            // A previous backup can point at a different TV, launcher or custom executable.
            // Leave all of them alone until the user reviews the settings in the main window.
            SetStatus(LocalizationService.Get(warning), InfoBarSeverity.Warning);
            return false;
        }
        if (!HasMonitors || !CanPrepareDisplay)
        {
            var message = !HasMonitors ? "NoDisplayTryRefresh"
                : FocusRow?.Monitor.IsSavedOnly == true ? "SetupCheckDisplayMissing" : "NoGameDisplayConfigured";
            SetStatus(LocalizationService.Get(message), InfoBarSeverity.Warning, emptyDisplays: !HasMonitors);
            return false;
        }
        await _operations.StartAsync(token => StartCoreAsync(interactive: false, token));
        return IsConsoleActive;
    }

    private sealed record LoadedMonitor(MonitorInfo Info, List<DisplayModeOption> Modes);

    private static List<LoadedMonitor> LoadMonitorModes(MonitorService service, IReadOnlyList<MonitorInfo> monitors)
    {
        using var batch = service.BeginModeCacheBatch();
        return monitors.Select(m => new LoadedMonitor(m, service.GetDisplayModes(m))).ToList();
    }

    // While Windows is locked, CCD can report success with zero paths. Retry
    // on demand only. Keep the current edits, warning state and other devices.
    private bool NeedsDisplayRetry => _settingsLoaded && !HasMonitors && CanRefresh
        && !IsSetupWizardOpen && ActiveDialog is null && !_applying;

    private Task RetryMissingDisplaysAsync() => NeedsDisplayRetry
        ? _operations.RetryDisplaysAsync(RetryMissingDisplaysCoreAsync)
        : Task.CompletedTask;

    private async Task RetryMissingDisplaysCoreAsync()
    {
        if (!NeedsDisplayRetry) return;
        try
        {
            var service = Engine.Monitors;
            var loaded = await Task.Run(() => LoadMonitorModes(service, service.GetMonitors(forceRefresh: true)));
            if (loaded.Count == 0 || !NeedsDisplayRetry) return;
            _applying = true;
            try { ApplyMonitors(_loadedConfig, loaded); }
            finally { _applying = false; }
            UpdateSummary();
            if (IsStatusOpen && _emptyDisplayWarning)
            {
                IsStatusOpen = false;
                if (!ShowRestoreWarning())
                {
                    if (_currentConfig.WarningKey is { } warning)
                        SetStatus(LocalizationService.Get(warning), InfoBarSeverity.Warning);
                    else if (FocusRow?.Monitor.IsSavedOnly == true && !CanPrepareDisplay)
                        SetStatus(LocalizationService.Get("SetupCheckDisplayMissing"), InfoBarSeverity.Warning);
                }
            }
            AppLog.Write($"Monitores: {loaded.Count} telas encontradas após uma lista vazia");
        }
        catch (Exception ex) { AppLog.Write($"Monitores: nova consulta falhou ({ex.Message})"); }
    }

    private sealed record LoadResult(ConfigRead Read, List<LoadedMonitor> Monitors, List<AudioDevice> Audio,
        PlayniteLocation Playnite, RtssStatus Rtss, string? Warning);

    private static async Task<LoadResult> LoadDataAsync(ConsoleEngine engine, ConfigRead? initial)
    {
        var read = initial ?? ConfigService.Read();
        var config = read.Settings;
        string? error = read.WarningKey is { } warning ? LocalizationService.Get(warning) : null;
        // Recovery is complete. These probes are independent of display enumeration.
        // Pass immutable paths to the worker before monitor migration can update config.
        var playnitePath = config.PlaynitePath;
        var rtssPath = config.RtssPath;
        var devices = Task.Run(() => LoadAudioAndApps(engine, playnitePath, rtssPath));
        var monitors = new List<LoadedMonitor>();
        try
        {
            var list = engine.Monitors.GetMonitors(true);
            // Keep legacy monitor IDs usable in memory, but leave a damaged file intact.
            if (!read.FirstRun && ConfigService.Migrate(config, list) && read.CanSaveMigration)
            {
                try { ConfigService.Save(config); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AppLog.Write($"Configuração: falha ao salvar a migração ({ex.GetType().Name})");
                    error = LocalizationService.Get("ConfigSaveFailure", ex.Message);
                }
            }
            monitors = LoadMonitorModes(engine.Monitors, list);
            if (list.Count == 0)
            {
                error = LocalizationService.Get("NoDisplayTryRefresh");
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"Monitores: {ex}");
            error = LocalizationService.Get("ListDisplaysError", ex.Message);
        }

        var (audio, playnite, rtss) = await devices.ConfigureAwait(false);
        AppLog.Write($"Carregado: {monitors.Count} telas ({string.Join(", ", monitors.Select(m => $"{m.Info.Name}={m.Info.FriendlyName}{(m.Info.IsActive ? "" : " [off]")}"))}), {audio.Count} saídas de áudio");
        return new LoadResult(read, monitors, audio, playnite, rtss, error);
    }

    private static (List<AudioDevice> Audio, PlayniteLocation Playnite, RtssStatus Rtss) LoadAudioAndApps(
        ConsoleEngine engine, string? playnitePath, string? rtssPath)
    {
        List<AudioDevice> audio = [];
        try
        {
            audio = [.. engine.Audio.GetDevices(true)];
        }
        catch (Exception ex)
        {
            AppLog.Write($"Áudio: {ex}");
        }

        return (audio, LaunchService.LocatePlaynite(playnitePath), engine.Rtss.Discover(rtssPath));
    }

    private async Task ReloadAsync(ConfigRead? initial = null)
    {
        IsLoading = true;
        try
        {
            var data = await Task.Run(() => LoadDataAsync(Engine, initial));
            Apply(data);
            _settingsLoaded = true;
        }
        finally
        {
            IsLoading = false;
            if (IsLibraryTab && IsMainWindowActive) _ = RefreshLibraryAsync();
        }
    }

    private void Apply(LoadResult data)
    {
        _applying = true;
        try
        {
            _currentConfig = data.Read;
            OnPropertyChanged(nameof(StartPageText));
            NotifyPowerPlan();
            var config = _loadedConfig;
            if (!string.IsNullOrWhiteSpace(config.AppLanguage)) LocalizationService.SetLanguage(config.AppLanguage);
            _playnite = data.Playnite;
            IsPlayniteAvailable = _playnite.Executable is not null;
            PlaynitePath = config.PlaynitePath ?? "";
            OnPropertyChanged(nameof(PlaynitePathText));
            _rtssPath = config.RtssPath ?? "";
            ApplyRtss(data.Rtss);
            _availableAudioDevices = data.Audio;
            LoadCustomApps(config);
            BuildLocalizedOptions(config);
            // No saved choice: show the language the app resolved at startup, not the first option.
            SelectedLanguage = LanguageOptions.FirstOrDefault(x => x.Value == config.AppLanguage)
                               ?? LanguageOptions.FirstOrDefault(x => x.Value == LocalizationService.Language);
            ApplyMonitors(config, data.Monitors);
            ApplyTv(config.Tv);
            HdrEnable = config.HdrEnable;
            VrrEnable = config.VrrEnable;
            LowResourceMode = config.LowResourceMode;
            FocusModeEnabled = config.FocusModeEnabled;
            CheckUpdates = config.CheckUpdates;
            BetaUpdates = config.BetaUpdates;
            LoadShortcuts(config);
            HomeShortcutShowsMenu = ControllerHomeAction.ShowsMenu(config.HomeShortcutAction);
            HomeButtonShortPress = config.HomeButtonShortPress;
            AutoStartOnController = config.AutoStartOnController;
            InterfaceSounds = config.InterfaceSounds;
            IntroAnimation = config.IntroAnimation;
            IntroSound = config.IntroSound;
            SelectedIntroStyle = IntroStyleOption(config.IntroAnimation ? config.IntroStyle : BootIntro.NoOpening);
            // Turning the opening off (before "None" was in the picker too) was a choice as well.
            _introStyleChosen = !string.IsNullOrWhiteSpace(config.IntroStyle) || !config.IntroAnimation;
            MinimizeToTray = config.MinimizeToTray;
            MenuOutsideSession = config.MenuOutsideSession;
            _taskViewHintsShown = config.TaskViewHintsShown;
            TaskViewPlayStation = config.TaskViewPlayStation;
            ConsoleBackgroundMode = ConsoleBackgroundService.NormalizeMode(config.ConsoleBackground);
            ConsoleBackgroundImage = config.ConsoleBackgroundImage ?? "";
            CloseSteamOnRestore = config.CloseSteamOnRestore;
            RestoreDesktopIcons = config.RestoreDesktopIcons;
            HideDesktopIcons = config.HideDesktopIcons;
            ParkPointer = config.ParkPointer;
            LoadGameProfiles(config.GameProfiles);
            RefreshHomeButtonHint();
            SelectedControllerLayout = ControllerLayoutOptions.FirstOrDefault(o => o.Value == config.ControllerLayout) ?? ControllerLayoutOptions[0];

            LoadFpsOverlay(config);

            if (config.FpsLimit > 0 && FpsPresets.Contains(config.FpsLimit))
            {
                SelectedFps = FpsOptions.FirstOrDefault(o => o.Value == config.FpsLimit.ToString());
            }
            else if (config.FpsLimit > 0)
            {
                SelectedFps = FpsOptions.FirstOrDefault(o => o.Value == FpsCustomValue.ToString());
                CustomFpsText = config.FpsLimit.ToString();
            }
            else
            {
                SelectedFps = FpsOptions[0];
            }
        }
        finally
        {
            _applying = false;
        }

        if (data.Warning is not null) SetStatus(data.Warning, InfoBarSeverity.Warning, emptyDisplays: !HasMonitors);
        else if (FocusRow?.Monitor.IsSavedOnly == true && !CanPrepareDisplay)
            SetStatus(LocalizationService.Get("SetupCheckDisplayMissing"), InfoBarSeverity.Warning);
        UpdateSummary();
    }

    private void ApplyMonitors(AppConfig config, List<LoadedMonitor> loaded)
    {
        foreach (var row in Monitors) row.PropertyChanged -= OnRowPropertyChanged;
        SelectedMonitor = null;
        Monitors.Clear();
        HasMonitors = loaded.Count > 0;
        if (loaded.Count == 0)
        {
            FocusRow = null;
            return;
        }

        var ordered = loaded.OrderBy(m => ParseLeft(m.Info.LeftTop)).ThenBy(m => m.Info.WindowsDisplayNumber).ToList();

        var focus = DisplayPreferences.Focus(ordered.Select(m => m.Info).ToList(), config.FocusMonitor);
        var firstRun = string.IsNullOrWhiteSpace(config.FocusMonitor);
        if (focus is { IsSavedOnly: true }) ordered.Add(new LoadedMonitor(focus, []));

        foreach (var (monitor, monitorModes) in ordered)
        {
            var modes = new List<DisplayModeOption>
            {
                new DisplayModeOption { Key = "current", UseCurrent = true, TextKey = "DisplayNoChange" }.RefreshText()
            };
            modes.AddRange(monitorModes);

            if (!config.MonitorModes.TryGetValue(monitor.StableId, out var saved))
                config.MonitorModes.TryGetValue(monitor.Name, out saved);
            var selected = DisplayPreferences.SelectMode(modes, saved);

            MonitorRole role;
            if (ReferenceEquals(monitor, focus)) role = MonitorRole.Focus;
            else if (firstRun || config.HideMonitors.Any(monitor.Matches)) role = MonitorRole.Hide;
            else role = MonitorRole.Keep;

            var row = new MonitorRowViewModel(monitor, role, selected, modes, OnRoleChanged, OnMonitorSelected);
            row.PropertyChanged += OnRowPropertyChanged;
            Monitors.Add(row);
        }

        LayoutTiles();
        FocusRow = Monitors.FirstOrDefault(m => m.IsFocus);
        SelectedMonitor = FocusRow ?? Monitors[0];
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MonitorRowViewModel.SelectedMode)) SaveQuietly();
    }

    private readonly record struct DesktopRect(double X, double Y, double W, double H)
    {
        public double Right => X + W;
        public double Bottom => Y + H;
        public bool Overlaps(DesktopRect o) => X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
    }

    /// <summary>
    /// Maps each screen to its desktop position (like Windows display settings), scaled to fit.
    /// Screens that are off keep a stale position that often overlaps the live ones, so those
    /// are parked to the right of the arrangement instead.
    /// </summary>
    private void LayoutTiles()
    {
        if (Monitors.Count == 0) return;

        var rects = new Dictionary<MonitorRowViewModel, DesktopRect>();
        var parked = new List<MonitorRowViewModel>();
        foreach (var row in Monitors.OrderBy(r => r.IsOff))
        {
            var (w, h) = DesktopSize(row.Monitor);
            if (TryParsePoint(row.Monitor.LeftTop, out var x, out var y))
            {
                var rect = new DesktopRect(x, y, w, h);
                if (!row.IsOff || !rects.Values.Any(rect.Overlaps))
                {
                    rects[row] = rect;
                    continue;
                }
            }
            parked.Add(row);
        }

        foreach (var row in parked)
        {
            var (w, h) = DesktopSize(row.Monitor);
            var right = rects.Count > 0 ? rects.Values.Max(r => r.Right) : 0;
            var top = rects.Count > 0 ? rects.Values.Min(r => r.Y) : 0;
            rects[row] = new DesktopRect(right + 240, top, w, h);
        }

        var left = rects.Values.Min(r => r.X);
        var minY = rects.Values.Min(r => r.Y);
        var width = rects.Values.Max(r => r.Right) - left;
        var height = rects.Values.Max(r => r.Bottom) - minY;
        var scale = Math.Min(LayoutMaxWidth / width, LayoutMaxHeight / height);

        foreach (var (row, rect) in rects)
        {
            // Small inset so neighbouring screens read as separate tiles.
            row.LayoutX = (rect.X - left) * scale + TileInset;
            row.LayoutY = (rect.Y - minY) * scale + TileInset;
            row.TileWidth = Math.Max(24, rect.W * scale - TileInset * 2);
            row.TileHeight = Math.Max(24, rect.H * scale - TileInset * 2);
        }
    }

    private static (double W, double H) DesktopSize(MonitorInfo m)
    {
        var w = m.Width > 0 ? m.Width : m.MaxWidth;
        var h = m.Height > 0 ? m.Height : m.MaxHeight;
        return (w > 0 ? w : 1920, h > 0 ? h : 1080);
    }

    private static bool TryParsePoint(string? text, out double x, out double y)
    {
        x = y = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var m = Regex.Match(text, @"(-?\d+)\s*,\s*(-?\d+)");
        if (!m.Success) return false;
        x = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        y = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        return true;
    }

    private void OnMonitorSelected(MonitorRowViewModel row) => SelectedMonitor = row;

    partial void OnSelectedMonitorChanged(MonitorRowViewModel? oldValue, MonitorRowViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
        OnPropertyChanged(nameof(HasSelectedMonitor));
    }

    private void OnRoleChanged(MonitorRowViewModel source)
    {
        if (_applying) return;
        if (source.IsFocus)
        {
            // One game screen; the previous one goes back to being hidden.
            foreach (var row in Monitors)
            {
                if (!ReferenceEquals(row, source) && row.IsFocus)
                    row.Role = MonitorRole.Hide;
            }
        }

        FocusRow = Monitors.FirstOrDefault(m => m.IsFocus);
        UpdateSummary();
        SaveQuietly();
    }

    // Every setting saves as soon as it changes; there is no Save button.
    partial void OnSelectedFpsChanged(ComboOption? value)
    {
        ShowCustomFps = value?.Value == FpsCustomValue.ToString();
        SettingChanged();
    }

    partial void OnCustomFpsTextChanged(string value) => SettingChanged();
    partial void OnSelectedAudioChanged(ComboOption? value) => SettingChanged();
    partial void OnSelectedLanguageChanged(ComboOption? value)
    {
        if (_applying || value is null) return;
        LocalizationService.SetLanguage(value.Value);
        SettingChanged();
    }
    partial void OnSelectedHideStrategyChanged(ComboOption? value) => SettingChanged();
    partial void OnHdrEnableChanged(bool value) { SettingChanged(); OnPropertyChanged(nameof(HdrText)); }
    partial void OnVrrEnableChanged(bool value) { SettingChanged(); OnPropertyChanged(nameof(VrrText)); }
    partial void OnLowResourceModeChanged(bool value)
    {
        if (_applying || IsLoading) return;
        SettingChanged();
        UpdateBatteryPolling();
        UpdateHomeArt();
        if (!IsConsoleActive || !IsRtssInstalled) return;
        var layout = ReadFpsOverlayLayout();
        if (RtssOverlay.NeedsHardware(FpsOverlayStyle, layout))
            _ = Engine.Rtss.ChangeOverlayAsync(FpsOverlayStyle, layout, value);
    }
    partial void OnFocusModeEnabledChanged(bool value) => SettingChanged();
    partial void OnSelectedLaunchChanged(ComboOption? value)
    {
        OnCustomAppPicked(value?.Value);
        OnPropertyChanged(nameof(LaunchDescription));
        SyncLaunchTiles();
        OnPropertyChanged(nameof(IsCustomApp));
        NotifyStartState();
        SettingChanged();
    }

    private void SettingChanged()
    {
        UpdateSummary();
        SaveQuietly();
    }

    [RelayCommand]
    private Task RefreshAsync() => _operations.RunAsync(RefreshCoreAsync);

    private async Task RefreshCoreAsync()
    {
        if (!CanRefresh || IsSetupWizardOpen || ActiveDialog is not null) return;
        // Settings save on edit. Refresh must be able to pick up a file edited elsewhere.
        Engine.Monitors.ClearCache();
        Engine.Audio.ClearCache();
        IsStatusOpen = false;
        await ReloadAsync();
        if (!ShowRestoreWarning() && !IsStatusOpen)
            SetStatus(LocalizationService.Get("SettingsRefreshed"), InfoBarSeverity.Success);
        if (IsMainWindowActive) _ = EnsureBackgroundAsync();
    }

    [RelayCommand]
    private void CreateShortcut()
    {
        try
        {
            TrySave(BuildConfig());
            ShortcutService.CreateDesktopShortcut();
            SetStatus(LocalizationService.Get("ShortcutCreated"), InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Atalho: {ex}");
            SetStatus(LocalizationService.Get("ShortcutCreateError", ex.Message), InfoBarSeverity.Error);
        }
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = AppPaths.DataDir, UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            SetStatus(LocalizationService.Get("OpenFolderError", ex.Message), InfoBarSeverity.Error);
        }
    }

    [RelayCommand]
    private void OpenFeedback()
    {
        var environment = FeedbackService.BuildEnvironment(
            UpdateService.CurrentVersion, AppPaths.IsInstalled,
            Environment.OSVersion.Version.ToString(),
            System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString(),
            LocalizationService.Language);
        var url = FeedbackService.BuildIssueUrl(UpdateService.Repository, environment);
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { SetStatus(LocalizationService.Get("BrowserOpenFailure", ex.Message), InfoBarSeverity.Error); }
    }

    [RelayCommand]
    public Task StartAsync() => _operations.StartAsync(token => StartCoreAsync(interactive: true, token));

    private async Task StartCoreAsync(bool interactive, CancellationToken token, bool forLibrary = false)
    {
        token.ThrowIfCancellationRequested();
        if (IsUpdating || IsLoading || ActiveDialog is not null) return;
        if (IsNativeConsoleMenu) { await OpenLauncherFromMenuAsync(token); return; }
        if (IsConsoleActive || !CanDiscoverSamsungTv || IsSetupWizardOpen) return;
        if (!CanPrepareDisplay)
        {
            SetStatus(LocalizationService.Get(FocusRow?.Monitor.IsSavedOnly == true
                ? "SetupCheckDisplayMissing" : "ChooseGameScreen"), InfoBarSeverity.Warning);
            return;
        }
        var replacingDesktop = Engine.DesktopRestorePending;
        if (replacingDesktop && !await ResolvePreviousSessionAsync(interactive)) return;
        token.ThrowIfCancellationRequested();
        if (IsTvSamsung && string.IsNullOrEmpty(ConsoleMode.Services.Tv.SamsungDiscovery.NormalizeMac(TvMacAddress)))
        {
            IsStarting = true;
            try { await DiscoverSamsungTvAsync(token); }
            finally { IsStarting = false; }
            token.ThrowIfCancellationRequested();
            if (!IsTvSamsung || string.IsNullOrEmpty(ConsoleMode.Services.Tv.SamsungDiscovery.NormalizeMac(TvMacAddress)))
            {
                SetStatus(SamsungDiscoveryStatus, InfoBarSeverity.Warning);
                return;
            }
        }
        var config = BuildConfig();
        if (replacingDesktop) config.ConfirmedSetup = "";
        if (string.IsNullOrWhiteSpace(config.FocusMonitor))
        {
            SetStatus(LocalizationService.Get("ChooseGameScreen"), InfoBarSeverity.Warning);
            return;
        }
        if (!TrySave(config)) return;
        var sessionConfig = forLibrary ? config.ForLauncher(ConsoleMenuSession.Mode) : config;
        var previousTvConnection = SamsungConnection();
        if (sessionConfig.FullscreenMode == ConsoleMenuSession.Mode) App.MainWindowInstance?.CaptureDesktopPlacement();
        IsStarting = true;
        IsStatusOpen = false;

        // Safety net: a game screen/mode never seen working must be confirmed on the TV,
        // otherwise the desk screens come back by themselves.
        var setup = config.SetupKey;
        Func<ScreenRect?, bool>? confirm = config.ConfirmedSetup == setup ? null : screen => ConfirmOnGameScreen(screen, token);
        var rolledBack = false;
        try
        {
            await Task.Run(() => Engine.Start(sessionConfig, confirm, token), token);
            token.ThrowIfCancellationRequested();
            _currentConfig = _currentConfig with { WarningKey = null };
            Engine.State.SessionStartedAt = DateTime.Now;
            IsConsoleActive = true;
            ActiveDescText = DescribeActive(sessionConfig);
            if (IsNativeConsoleMenu)
            {
                if (forLibrary) ConsoleTabIndex = LibraryTabIndex;
                else SelectStartPage(nativeSession: true);
                App.MainWindowInstance?.ShowConsoleMenuOnTv(Engine.State.FocusMonitorRect);
            }
            StartLoop();
            if (confirm is not null)
            {
                config.ConfirmedSetup = setup;
                TrySave(config);
            }
            if (Engine.FocusMode.LastErrorKey is { } focusWarning)
                SetStatus(LocalizationService.Get(focusWarning), InfoBarSeverity.Warning);
            else if (Engine.PowerPlan.Skipped)
                SetStatus(LocalizationService.Get("PowerPlanSkipped"), InfoBarSeverity.Warning);
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            // The shared restore owns rollback, including a half-applied layout.
            AppLog.Write("Sessão: preparação cancelada pelo pedido de restauração");
        }
        catch (CustomApp.UnavailableException ex) when (!Engine.State.IsActive)
        {
            ShowUnavailableApp(config, ex);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Start: {ex}");
            SetStatus(ex is OperationCanceledException
                    ? LocalizationService.Get("UnconfirmedSetup")
                    : LocalizationService.Get("StartFailure", ex.Message),
                ex is OperationCanceledException ? InfoBarSeverity.Warning : InfoBarSeverity.Error);
            if (Engine.State.IsActive)
            {
                // Half-applied setup: put the desktop back instead of leaving it broken.
                try { await Task.Run(() => Engine.Stop()); }
                catch (Exception stopEx) { AppLog.Write($"Start rollback: {stopEx}"); }
                IsConsoleActive = Engine.State.IsActive;
                rolledBack = true;
            }
        }
        finally
        {
            SaveRecoveredSamsung(config.Tv, previousTvConnection);
            if (!IsConsoleActive && !Engine.State.IsActive) App.MainWindowInstance?.RestoreDesktopPlacement();
            IsStarting = false;
        }

        if (rolledBack)
        {
            Engine.Monitors.ClearCache();
            await ReloadAsync();
            ShowRestoreWarning();
        }
    }

    private const int ConfirmSeconds = 15;

    private bool _confirmingDisplay;

    /// <summary>Runs on a session worker. Give the prompt exclusive access to the controller.</summary>
    private bool ConfirmOnGameScreen(ScreenRect? gameScreen, CancellationToken token = default)
    {
        ConfirmWindow? window = null;
        var shown = TryRunOnUi(() =>
        {
            if (token.IsCancellationRequested) return;
            var menu = _sessionMenu;
            window = new ConfirmWindow(gameScreen, ConfirmSeconds);
            _confirmingDisplay = true;
            void OnPromptClosed(object sender, Microsoft.UI.Xaml.WindowEventArgs args)
            {
                ((ConfirmWindow)sender).Closed -= OnPromptClosed;
                _confirmingDisplay = false;
                if (!token.IsCancellationRequested && menu is not null && IsCurrentMenu(menu))
                    menu.ResumeAfterDisplayPrompt();
            }
            window.Closed += OnPromptClosed;
            try
            {
                menu?.PauseForDisplayPrompt();
                window.ShowPrompt();
            }
            catch { window.Close(); throw; }
        });
        var answer = window?.Result;
        var answered = false;
        try { answered = shown && answer?.Wait(TimeSpan.FromSeconds(ConfirmSeconds + 10), token) == true; }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        if (!answered || window is null || answer is null)
        {
            // The UI can resume midway through ShowPrompt after the worker has given up.
            _dispatcher.TryEnqueue(() =>
            {
                if (window is { Result.IsCompleted: false }) window.Close();
            });
            token.ThrowIfCancellationRequested();
            AppLog.Write("Confirmação na tela de jogo: janela indisponível ou sem resposta; restaurando");
            return false;
        }
        var confirmed = answer.Result;
        AppLog.Write($"Confirmação na tela de jogo: {(confirmed ? "sim" : "não")} ({window.AnsweredBy})");
        return confirmed;
    }

    /// <summary>Settings: show the prompt over this window without touching any screen.</summary>
    [RelayCommand]
    private async Task TestConfirmAsync()
    {
        ScreenRect? here = null;
        if (App.MainWindowInstance is { } main)
        {
            var appWindow = main.AppWindow;
            here = new ScreenRect
            {
                X = appWindow.Position.X,
                Y = appWindow.Position.Y,
                Width = appWindow.Size.Width,
                Height = appWindow.Size.Height
            };
        }

        var window = new ConfirmWindow(here, ConfirmSeconds);
        window.ShowPrompt();
        var confirmed = await window.Result;
        var family = ControllerInput.DetectFamily() switch
        {
            ControllerFamily.Xbox => LocalizationService.Get("ControllerXbox"),
            ControllerFamily.PlayStation => LocalizationService.Get("ControllerPlaystation"),
            ControllerFamily.Other => LocalizationService.Get("ControllerOther"),
            _ => LocalizationService.Get("ControllerNone")
        };
        AppLog.Write($"Teste de confirmação: {(confirmed ? "sim" : "não")} ({window.AnsweredBy}; {family})");
        var answerSource = window.AnsweredBy switch
        {
            "controle" => LocalizationService.Get("SourceController"),
            "teclado" => LocalizationService.Get("SourceKeyboard"),
            "mouse/teclado" => LocalizationService.Get("SourceMouseKeyboard"),
            _ => LocalizationService.Get("SourceTimeout")
        };
        SetStatus(LocalizationService.Get("ConfirmationResult",
                LocalizationService.Get(confirmed ? "ConfirmationAccepted" : "ConfirmationWillRevert"), answerSource, family),
            confirmed ? InfoBarSeverity.Success : InfoBarSeverity.Informational);
    }

    private async Task<bool> ResolvePreviousSessionAsync(bool interactive)
    {
        ShowRestoreWarning();
        if (!interactive || !IsMainWindowActive || App.MainWindowInstance?.Content?.XamlRoot is not { } root) return false;
        try
        {
            var answer = await ShowDialogAsync(new ContentDialog
            {
                XamlRoot = root,
                Title = LocalizationService.Get("RestoreSetup"),
                Content = LocalizationService.Get("PendingDesktopChoice"),
                PrimaryButtonText = LocalizationService.Get("RestoreSetup"),
                SecondaryButtonText = LocalizationService.Get("UseCurrentDesktop"),
                CloseButtonText = LocalizationService.Get("Cancel"),
                DefaultButton = ContentDialogButton.Primary
            });
            if (answer == ContentDialogResult.Primary)
            {
                // Start already holds the session lock.
                await RestoreCoreAsync();
                return false;
            }
            if (answer != ContentDialogResult.Secondary) return false;
            await Task.Run(Engine.ArchivePendingDesktop);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Recuperação da sessão anterior: {ex.Message}");
            SetStatus(LocalizationService.Get("RestoreFailure", ex.Message), InfoBarSeverity.Error);
            return false;
        }
    }

    private bool ShowRestoreWarning()
    {
        var message = Engine.DesktopRestorePending
            ? LocalizationService.Get("DesktopRestorePending", LocalizationService.Get("RestoreSetup"))
            : Engine.DisplayTrialPending || Engine.Video.RestorePending ? LocalizationService.Get("VideoRestorePending", LocalizationService.Get("RestoreSetup"))
            : Engine.PowerPlan.Pending ? LocalizationService.Get("PowerPlanPending", LocalizationService.Get("RestoreSetup"))
            : Engine.Rtss.RestorePending ? LocalizationService.Get("RtssRestorePending")
            : Engine.FocusMode.LastErrorKey is { } key ? LocalizationService.Get(key)
            : Engine.RestoreHadErrors ? LocalizationService.Get("PartialRestore")
            : Engine.Rdr2.IsRestorePending ? LocalizationService.Get("Rdr2RestorePending")
            : null;
        if (message is null) return false;
        SetStatus(message, InfoBarSeverity.Warning);
        return true;
    }

    [RelayCommand]
    public Task RestoreNowAsync()
    {
        // A profile may be waiting for confirmation inside the currently locked tick.
        // Interrupt that wait before queueing the restore behind it.
        if (_loopCts is { } loop) _ = loop.CancelAsync();
        if (_menuChange is { } change) _ = change.CancelAsync();
        return _operations.RestoreAsync(RestoreCoreAsync);
    }

    private async Task RestoreCoreAsync()
    {
        var restored = false;
        StopLoop();
        LibraryLaunchText = "";
        _libraryCustomName = null;
        IsRestoring = true;
        if (IsSessionMenuOpen) CloseSessionMenu();
        try
        {
            await Task.Run(() => Engine.Stop());
            restored = true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Restore: {ex}");
            SetStatus(LocalizationService.Get("RestoreFailure", ex.Message), InfoBarSeverity.Error);
        }
        finally
        {
            IsRestoring = false;
            IsConsoleActive = Engine.State.IsActive;
            if (!IsConsoleActive) App.MainWindowInstance?.RestoreDesktopPlacement();
        }

        // Screens were renumbered/re-enabled; refresh names and resolutions.
        Engine.Monitors.ClearCache();
        await ReloadAsync();
        if (restored && !ShowRestoreWarning() && !_currentConfig.RequiresReview)
            SetStatus(LocalizationService.Get("RestoreSuccess"), InfoBarSeverity.Success);
    }

    public bool TryCloseToTray() => IsStarting || IsRestoring || ControllerHomeAction.KeepInTray(
        HomeShortcutShowsMenu ? ControllerHomeAction.Show : ControllerHomeAction.Start, HomeShortcutSet, IsConsoleActive);

    private void StartLoop()
    {
        StopLoop();
        var cts = new CancellationTokenSource();
        var token = cts.Token;
        _loopCts = cts;
        // A tick can apply a game profile or call the UI while the user requests a restore.
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try { await Task.Delay(Engine.PollDelayMs(), token); }
                catch (OperationCanceledException) { return; }

                string? result;
                var previousGame = Engine.State.RunningGame;
                var previousOutput = Engine.State.AudioDeviceId;
                var appeared = Engine.State.HasAppeared;
                try { result = _operations.TryTick(() => token.IsCancellationRequested ? "inactive" : Engine.Tick(token)); }
                catch (Exception ex)
                {
                    AppLog.Write($"Loop: {ex.Message}");
                    continue;
                }

                if (result is "launcherLost" or "menuLost")
                {
                    _dispatcher.TryEnqueue(async () =>
                    {
                        if (_loopCts != cts) return;
                        if (result == "menuLost") await ReopenConsoleMenuAsync();
                        else await RestoreNowAsync();
                        if (!RestorePending && !_currentConfig.RequiresReview)
                            SetStatus(LocalizationService.Get("LauncherLost"), InfoBarSeverity.Warning);
                    });
                    if (result == "launcherLost") return;
                }
                if (result == "exit")
                {
                    _dispatcher.TryEnqueue(() =>
                    {
                        if (_loopCts == cts) _ = RestoreNowAsync();
                    });
                    return;
                }
                if (result is "library" or "menu" || !appeared && Engine.State.HasAppeared && _libraryCustomName is not null)
                    _dispatcher.TryEnqueue(() => { if (_loopCts == cts) UpdateLibraryPlayback(result); });
                if (result is "running" or "menu" or "library" && (previousGame != Engine.State.RunningGame
                    || previousOutput != Engine.State.AudioDeviceId))
                    _dispatcher.TryEnqueue(() => { if (_loopCts == cts) RefreshChangedSession(); });
            }
        });
    }

    private void StopLoop()
    {
        _displayCheck?.Cancel();
        _loopCts?.Cancel();
        _loopCts?.Dispose();
        _loopCts = null;
    }

    private CancellationTokenSource? _displayCheck;

    // Let HDMI settle after resume. Never treat a locked desktop, an empty
    // inventory or a single transient mode change as a disconnect.
    internal async void OnDisplayChanged()
    {
        if (!IsConsoleActive || IsRestoring || IsStarting || _loopCts is null) return;
        _displayCheck?.Cancel();
        using var check = _displayCheck = new CancellationTokenSource();
        var id = RequestedMenuDisplayId;
        try
        {
            var target = await SessionMenuTarget.CheckDisconnectAsync(
                () => Task.Run(() => SessionMenuTarget.Select(Engine.Monitors.CurrentLayout(), id, false,
                    Native.DisplayScreens.GetBounds), check.Token), Task.Delay, check.Token);
            if (target is null || check.IsCancellationRequested || !IsConsoleActive || id != RequestedMenuDisplayId) return;
            AppLog.Write("evento=tela estado=indisponivel acao=oferecer_restauracao");
            if (IsSessionMenuOpen) _sessionMenu?.Close();
            if (CanOpenSessionMenu) TryShowSessionMenu(target, preview: false);
        }
        catch (OperationCanceledException) when (check.IsCancellationRequested) { }
        catch (Exception ex) { AppLog.Write($"Telas: falha ao rever a conexão ({ex.GetType().Name})"); }
        finally { if (_displayCheck == check) _displayCheck = null; }
    }

    private bool TryRunOnUi(Action action, bool keepQueued = false)
    {
        try
        {
            if (_dispatcher.HasThreadAccess)
            {
                action();
                return true;
            }
            if (UiDispatch.TryRun(callback => _dispatcher.TryEnqueue(() => callback()), action, TimeSpan.FromSeconds(10), keepQueued))
                return true;
            AppLog.Write("UI: fila indisponível ou ação não concluída em 10 s");
        }
        catch (Exception ex) { AppLog.Write($"UI: {ex}"); }
        return false;
    }

    private AppConfig BuildConfig()
    {
        var audioId = SelectedAudio?.Value ?? "";
        var auto = audioId == ConsoleEngine.AudioOnConnectId;
        var config = new AppConfig
        {
            OtherSettings = _loadedConfig.OtherSettings,
            AppLanguage = SelectedLanguage?.Value ?? LocalizationService.Language,
            // Listing failed: keep the saved screens instead of wiping them.
            FocusMonitor = _loadedConfig.FocusMonitor,
            HideMonitors = [.. _loadedConfig.HideMonitors],
            MonitorModes = new Dictionary<string, SavedDisplayMode>(_loadedConfig.MonitorModes, StringComparer.OrdinalIgnoreCase),
            HideStrategy = SelectedHideStrategy?.Value ?? "disconnect",
            // The engine knows one "customApp" mode: the selected app's values go in the CustomApp* fields.
            FullscreenMode = IsNativeConsoleMenu ? _loadedConfig.FullscreenMode
                : CustomApp.IsEntryMode(SelectedLaunch?.Value) ? CustomApp.Mode : SelectedLaunch?.Value ?? "bigPicture",
            CustomApps = CustomAppsToSave(),
            Library = _loadedConfig.Library,
            CustomAppId = _customAppId,
            RtssPath = _rtssPath,
            PlaynitePath = PlaynitePath,
            CustomAppPath = CustomApp.CleanPath(CustomAppPath),
            CustomAppArguments = CustomAppArguments.Trim(),
            CustomAppWatchProcess = CustomAppWatchProcess.Trim(),
            AudioDeviceId = auto ? "" : audioId,
            AudioDeviceName = auto ? "" : AudioNaming.SavedName(_availableAudioDevices, audioId, _loadedConfig.AudioDeviceName),
            AudioAutoSwitch = auto,
            FpsLimit = ReadFpsLimit(),
            FpsOverlay = FpsOverlayStyle,
            FpsOverlayLayout = ReadFpsOverlayLayout(),
            HdrEnable = HdrEnable,
            VrrEnable = VrrEnable,
            LowResourceMode = LowResourceMode,
            SessionPowerPlan = _loadedConfig.SessionPowerPlan,
            FocusModeEnabled = FocusModeEnabled,
            ConsoleTourDone = _loadedConfig.ConsoleTourDone,
            SetupWizardDone = _loadedConfig.SetupWizardDone,
            SessionMenuTourDone = _loadedConfig.SessionMenuTourDone,
            ConfirmedSetup = _loadedConfig.ConfirmedSetup,
            CheckUpdates = CheckUpdates,
            BetaUpdates = BetaUpdates,
            HomeShortcut = _shortcuts[(int)ShortcutSlot.Home],
            HomeShortcutAction = HomeShortcutShowsMenu ? ControllerHomeAction.Show : ControllerHomeAction.Start,
            MenuShortcut = _shortcuts[(int)ShortcutSlot.Menu],
            MenuShortcutOffered = _loadedConfig.MenuShortcutOffered || _loadedConfig.MenuShortcut != 0 || MenuShortcutSet,
            ExitShortcut = _shortcuts[(int)ShortcutSlot.Exit],
            TaskViewShortcut = _shortcuts[(int)ShortcutSlot.TaskView],
            TaskViewHintsShown = _taskViewHintsShown,
            TaskViewPlayStation = TaskViewPlayStation,
            ShortcutsOnboardingDone = _loadedConfig.ShortcutsOnboardingDone,
            HomeButtonShortPress = HomeButtonShortPress,
            AutoStartOnController = AutoStartOnController,
            InterfaceSounds = InterfaceSounds,
            IntroAnimation = IntroAnimation,
            IntroSound = IntroSound,
            IntroStyle = IntroStyleToSave,
            MinimizeToTray = MinimizeToTray,
            MenuOutsideSession = MenuOutsideSession,
            ConsoleBackground = ConsoleBackgroundMode,
            ConsoleBackgroundImage = ConsoleBackgroundImage,
            CloseSteamOnRestore = CloseSteamOnRestore,
            RestoreDesktopIcons = RestoreDesktopIcons,
            HideDesktopIcons = HideDesktopIcons,
            ParkPointer = ParkPointer,
            GameProfiles = [.. _gameProfiles],
            ControllerLayout = SelectedControllerLayout?.Value ?? _loadedConfig.ControllerLayout,
            SkippedUpdateVersion = _loadedConfig.SkippedUpdateVersion,
            Tv = BuildTvConfig()
        };

        if (Monitors.Count == 0) return config;

        DisplayPreferences.Update(config, Monitors.Select(row =>
            (row.Monitor, row.IsFocus, row.IsHide, row.SelectedMode)));
        return config;
    }

    private void SaveQuietly()
    {
        if (_applying || IsLoading) return;
        TrySave(BuildConfig());
    }

    private bool TrySave(AppConfig config)
    {
        try
        {
            ConfigService.Save(config);
            if (ShortcutDiagnostics.Enabled && (_loadedConfig.MenuShortcut != config.MenuShortcut
                || _loadedConfig.MenuShortcutOffered != config.MenuShortcutOffered))
                AppLog.Write($"Controle: atalho do menu salvo, máscara=0x{config.MenuShortcut:X4}, fora da sessão={config.MenuOutsideSession}");
            _currentConfig = _currentConfig.AfterEdit(config);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Configuração: falha ao salvar: {ex}");
            SetStatus(LocalizationService.Get("ConfigSaveFailure", ex.Message), InfoBarSeverity.Error);
            return false;
        }
    }

    private int ReadFpsLimit()
    {
        if (SelectedFps is null) return 0;
        if (SelectedFps.Value == FpsCustomValue.ToString())
            return int.TryParse(CustomFpsText, out var custom) && custom > 0 ? custom : 0;
        return int.TryParse(SelectedFps.Value, out var fps) ? fps : 0;
    }

    private void UpdateSummary()
    {
        if (_applying) return;
        var hidden = Monitors.Where(m => m.IsHide).Select(m => m.Name).ToList();
        SummaryTitle = FocusRow is null
            ? LocalizationService.Get("SummaryChooseScreen")
            : hidden.Count > 0
                ? LocalizationService.Get("SummaryFocusAndHide", FocusRow.Name, JoinLocalized(hidden))
                : LocalizationService.Get("SummaryFocusOnly", FocusRow.Name);

        SummaryItems.Clear();
        SummaryItems.Add(LaunchSummaryText);
        switch (SelectedAudio?.Value)
        {
            case null or "":
                break;
            case ConsoleEngine.AudioOnConnectId:
                SummaryItems.Add(LocalizationService.Get("SummaryAudioOnConnect"));
                break;
            default:
                SummaryItems.Add(LocalizationService.Get("SummaryAudio", SelectedAudio.Text));
                break;
        }
        var fps = ReadFpsLimit();
        if (IsFpsAvailable && fps > 0) SummaryItems.Add(LocalizationService.Get("SummaryFps", fps));
        if (HdrEnable) SummaryItems.Add("HDR");
        if (VrrEnable) SummaryItems.Add("VRR");
        UpdateHomeMeta();
    }

    private static string JoinLocalized(IReadOnlyList<string> values)
    {
        if (values.Count < 2) return values.FirstOrDefault() ?? "";
        return string.Join(LocalizationService.Get("ListSeparator"), values.Take(values.Count - 1)) +
               LocalizationService.Get("ListConjunction") + values[^1];
    }

    private string DescribeActive(AppConfig config) => config.FullscreenMode switch
    {
        ConsoleMenuSession.Mode => LocalizationService.Get("ConsoleMenuReady"),
        "playnite" => LocalizationService.Get("ActivePlaynite"),
        "xboxMode" => LocalizationService.Get("ActiveXbox"),
        CustomApp.Mode => LocalizationService.Get("ActiveCustomApp", DetailsFor(config.CustomAppPath).Name),
        _ => LocalizationService.Get("ActiveSteam")
    };

    private void SetStatus(string text, InfoBarSeverity severity = InfoBarSeverity.Informational, bool emptyDisplays = false)
    {
        _emptyDisplayWarning = emptyDisplays;
        StatusText = text;
        StatusSeverity = severity;
        IsStatusOpen = true;
    }

    private static int ParseLeft(string? leftTop)
    {
        if (string.IsNullOrWhiteSpace(leftTop)) return int.MaxValue;
        var m = Regex.Match(leftTop, @"(-?\d+)");
        return m.Success && int.TryParse(m.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x) ? x : int.MaxValue;
    }
}
