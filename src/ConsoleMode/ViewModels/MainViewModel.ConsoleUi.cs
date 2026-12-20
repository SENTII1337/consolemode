using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

// The console (10-foot) interface, the app's only one: the quick-setting cards that cycle their
// value on A, the option picker and the role panel for a screen.
public partial class MainViewModel
{
    public ObservableCollection<ComboOption> ControllerLayoutOptions { get; } = [];

    [ObservableProperty] private bool _isRolePanelOpen;
    [ObservableProperty] private MonitorRowViewModel? _rolePanelMonitor;
    [ObservableProperty] private bool _isPlayStationHints;
    [ObservableProperty] private ComboOption? _selectedControllerLayout;
    private ControllerFamily _detectedControllerFamily;

    /// <summary>Set by App when the session was requested from the controller's Home button.</summary>
    public bool LaunchedByController { get; set; }

    public string FocusScreenName => FocusRow?.Name ?? "";
    public string RolePanelTitle => LocalizationService.Get("ChooseRoleFor", RolePanelMonitor?.Name ?? "");
    public string HdrText => LocalizationService.Get(HdrEnable ? "ToggleOn" : "ToggleOff");
    public string VrrText => LocalizationService.Get(VrrEnable ? "ToggleOn" : "ToggleOff");
    public string HintConfirm => IsPlayStationHints ? "✕" : "A";
    public string HintBack => IsPlayStationHints ? "○" : "B";
    public string HintAlt => IsPlayStationHints ? "△" : "Y";
    public string HintOption => IsPlayStationHints ? "□" : "X";
    public string HintMenu => IsPlayStationHints ? "OPTIONS" : "☰";
    public string ControllerLayoutPreview => IsPlayStationHints ? "✕  ·  ○  ·  □  ·  △  ·  L1/R1" : "A  ·  B  ·  X  ·  Y  ·  LB/RB";

    partial void OnSelectedControllerLayoutChanged(ComboOption? value)
    {
        if (value is null) return;
        RefreshControllerHints();
        SaveQuietly();
    }

    partial void OnRolePanelMonitorChanged(MonitorRowViewModel? value) => OnPropertyChanged(nameof(RolePanelTitle));
    partial void OnIsPlayStationHintsChanged(bool value)
    {
        OnPropertyChanged(nameof(HintConfirm));
        OnPropertyChanged(nameof(HintBack));
        OnPropertyChanged(nameof(HintAlt));
        OnPropertyChanged(nameof(HintOption));
        OnPropertyChanged(nameof(HintMenu));
        OnPropertyChanged(nameof(HintLb));
        OnPropertyChanged(nameof(HintRb));
        OnPropertyChanged(nameof(ControllerMouseHint));
        if (IsSessionTourOpen) OnPropertyChanged(nameof(SessionTourBody));
        NotifyShortcutTexts();
        RefreshConsoleTourTexts();
    }

    private void BuildControllerLayoutOptions()
    {
        var current = SelectedControllerLayout?.Value ?? _loadedConfig.ControllerLayout;
        ControllerLayoutOptions.Clear();
        ControllerLayoutOptions.Add(new ComboOption { Text = LocalizationService.Get("ControllerLayoutAuto"), Value = "auto" });
        ControllerLayoutOptions.Add(new ComboOption { Text = LocalizationService.Get("ControllerLayoutXbox"), Value = "xbox" });
        ControllerLayoutOptions.Add(new ComboOption { Text = LocalizationService.Get("ControllerLayoutPlaystation"), Value = "playstation" });
        SelectedControllerLayout = ControllerLayoutOptions.FirstOrDefault(o => o.Value == current) ?? ControllerLayoutOptions[0];
    }

    [ObservableProperty] private bool _controllerDetected;

    /// <summary>Which pad is connected, for the button hints (✕ / A). At startup and when a pad comes or goes.</summary>
    private void DetectController()
    {
        _detectedControllerFamily = ControllerInput.DetectFamily();
        RefreshControllerHints();
        ControllerDetected = _detectedControllerFamily != ControllerFamily.None;
    }

    private void RefreshControllerHints()
    {
        IsPlayStationHints = (SelectedControllerLayout?.Value ?? "auto") switch
        {
            "playstation" => true,
            "xbox" => false,
            _ => _detectedControllerFamily == ControllerFamily.PlayStation
        };
        OnPropertyChanged(nameof(ControllerLayoutPreview));
    }

    /// <summary>
    /// A pad appeared or went away. Windows lists HID pads asynchronously, so the startup check
    /// often misses them; checking again here keeps the button hints right.
    /// </summary>
    public void OnControllerPresenceChanged()
    {
        InvalidateControllerWake();
        _ = RefreshBatteryAsync(devicesChanged: true);
        if (Activity.Hints) DetectController();
        if (IsSessionMenuOpen) RefreshSessionController();
    }

    /// <summary>Startup safety net for pads that enumerate late (Bluetooth, DualSense).</summary>
    private async Task RecheckControllerAsync()
    {
        foreach (var delay in new[] { 1500, 4000 })
        {
            await Task.Delay(delay);
            if (ControllerDetected || !Activity.Hints) return;
            DetectController();
            if (IsSessionMenuOpen) RefreshSessionController();
        }
    }

    private void RefreshConsoleTexts()
    {
        OnPropertyChanged(nameof(FocusScreenName));
        OnPropertyChanged(nameof(RolePanelTitle));
        OnPropertyChanged(nameof(HdrText));
        OnPropertyChanged(nameof(VrrText));
        OnPropertyChanged(nameof(BackgroundModeText));
        RefreshConsoleTourTexts();
        NotifyShortcutTexts();
        OnPropertyChanged(nameof(QuickMenuLabel));
        OnPropertyChanged(nameof(SessionBackHint));
        OnPropertyChanged(nameof(ControllerBatteryLabel));
        OnPropertyChanged(nameof(ControllerMouseHint));
        OnPropertyChanged(nameof(SwitcherTitle));
        OnPropertyChanged(nameof(SwitcherEmptyText));
        OnPropertyChanged(nameof(BackToPcText));
        OnPropertyChanged(nameof(VolumeText));
        if (IsSessionTourOpen) RefreshSessionTourTexts();
        if (IsShortcutEditorOpen) ShortcutEditorTitle = ShortcutName(_shortcutEditorSlot);
    }

    [ObservableProperty] private bool _isConsoleSettingsOpen;
    [ObservableProperty] private bool _isShortcutEditorOpen;
    [ObservableProperty] private string _shortcutEditorTitle = "";
    private ShortcutSlot _shortcutEditorSlot;

    public string ShortcutEditorSlot => _shortcutEditorSlot.ToString().ToLowerInvariant();
    /// <summary>x:Bind helper for on/off rows.</summary>
    public string OnOff(bool value) => LocalizationService.Get(value ? "ToggleOn" : "ToggleOff");

    /// <summary>Console "All settings": the console-styled settings list.</summary>
    [RelayCommand]
    private void OpenFullSettings()
    {
        if (!IsIdle) return;
        IsRolePanelOpen = false;
        ConsoleTabIndex = SystemTabIndex;
    }

    [RelayCommand]
    private void CloseConsoleSettings() => ConsoleTabIndex = HomeTabIndex;

    /// <summary>"launch:+1", "audio:-1", "fps:+1", "mode:+1": cycle a quick-setting card.</summary>
    [RelayCommand]
    private void CycleSetting(string spec)
    {
        var parts = spec.Split(':');
        var step = parts.Length > 1 && parts[1] == "-1" ? -1 : 1;
        switch (parts[0])
        {
            case "launch": SelectedLaunch = Next(LaunchOptions, SelectedLaunch, step); break;
            case "audio": SelectedAudio = Next(AudioOptions, SelectedAudio, step); break;
            case "fps" when IsFpsAvailable: SelectedFps = Next(FpsOptions, SelectedFps, step); break;
            case "mode":
                if (FocusRow is null) return;
                var index = OptionCycle.Cycle(FocusRow.Modes.Count, FocusRow.Modes.ToList().IndexOf(FocusRow.SelectedMode), step);
                if (index >= 0) FocusRow.SelectedMode = FocusRow.Modes[index];
                SaveQuietly();
                break;
            case "hdr": HdrEnable = !HdrEnable; break;
            case "vrr": VrrEnable = !VrrEnable; break;
            case "lowresource": LowResourceMode = !LowResourceMode; break;
            case "focusmode": FocusModeEnabled = !FocusModeEnabled; break;
            case "hide": SelectedHideStrategy = Next(HideStrategies, SelectedHideStrategy, step); break;
            case "language": SelectedLanguage = Next(LanguageOptions, SelectedLanguage, step); break;
            case "home": ToggleSuggestedShortcut(ShortcutSlot.Home); break;
            case "menushortcut": ToggleSuggestedShortcut(ShortcutSlot.Menu); break;
            case "exitshortcut": ToggleSuggestedShortcut(ShortcutSlot.Exit); break;
            case "taskviewshortcut": ToggleSuggestedShortcut(ShortcutSlot.TaskView); break;
            case "taskviewplaystation": TaskViewPlayStation = !TaskViewPlayStation; break;
            case "shortpress": ToggleHomeShortPress(); break;
            case "autostart": AutoStartOnController = !AutoStartOnController; break;
            case "controllerwake": _ = EnableControllerWakeAsync(); break;
            case "sounds": InterfaceSounds = !InterfaceSounds; break;
            case "introsound": IntroSound = !IntroSound; break;
            case "background": CycleBackgroundMode(); break;
            case "backgroundimage": PickBackgroundImage(); break;
            case "startup": ToggleStartWithWindows(); break;
            case "minimizetray": MinimizeToTray = !MinimizeToTray; break;
            case "menuoutside": MenuOutsideSession = !MenuOutsideSession; break;
            case "updates": CheckUpdates = !CheckUpdates; break;
            case "betas" when CanChangeUpdateSettings: BetaUpdates = !BetaUpdates; break;
            case "closest": CloseSteamOnRestore = !CloseSteamOnRestore; break;
            case "desktopicons": RestoreDesktopIcons = !RestoreDesktopIcons; break;
            case "hidedesktopicons": HideDesktopIcons = !HideDesktopIcons; break;
            case "parkpointer": ParkPointer = !ParkPointer; break;
            case "tvpower": TvTurnOffOnRestore = !TvTurnOffOnRestore; break;
            // The FPS counter (RTSS): what it shows, one item at a time.
            case "overlaycard": OverlayCard = !OverlayCard; break;
            case "overlayline": OverlaySingleLine = !OverlaySingleLine; break;
            case "ovfps": OverlayShowFps = !OverlayShowFps; break;
            case "ovframetime": OverlayShowFrameTime = !OverlayShowFrameTime; break;
            case "ovapi": OverlayShowApi = !OverlayShowApi; break;
            case "ovcpu": OverlayShowCpu = !OverlayShowCpu; break;
            case "ovcpuclock": OverlayShowCpuClock = !OverlayShowCpuClock; break;
            case "ovram": OverlayShowRam = !OverlayShowRam; break;
            case "ovvram": OverlayShowVram = !OverlayShowVram; break;
            case "ovgpu": OverlayShowGpu = !OverlayShowGpu; break;
            case "ovgpuclock": OverlayShowGpuClock = !OverlayShowGpuClock; break;
            case "ovgputemp": OverlayShowGpuTemp = !OverlayShowGpuTemp; break;
        }
    }

    [RelayCommand]
    private void OpenShortcutEditor(string slot)
    {
        if (!IsIdle) return;
        var target = slot switch
        {
            "home" => ShortcutSlot.Home,
            "menu" => ShortcutSlot.Menu,
            "exit" => ShortcutSlot.Exit,
            "taskview" => ShortcutSlot.TaskView,
            _ => (ShortcutSlot?)null
        };
        if (target is null) return;
        _shortcutEditorSlot = target.Value;
        ShortcutEditorTitle = ShortcutName(target.Value);
        OnPropertyChanged(nameof(ShortcutEditorSlot));
        IsShortcutEditorOpen = true;
    }

    [RelayCommand]
    private void CloseShortcutEditor() => IsShortcutEditorOpen = false;

    private static ComboOption? Next(IList<ComboOption> options, ComboOption? current, int step)
    {
        var index = OptionCycle.Cycle(options.Count, current is null ? -1 : options.IndexOf(current), step);
        return index < 0 ? current : options[index];
    }

    // ── Option picker (modal list): A on a card opens it, A on a row picks, B closes ──


    public ObservableCollection<PickerItem> PickerOptions { get; } = [];

    [ObservableProperty] private bool _isPickerOpen;
    [ObservableProperty] private string _pickerTitle = "";
    private string _pickerKey = "";

    private bool CanOpenPicker(string? key) => ConsoleMenuSession.CanOpenPicker(key, IsConsoleActive, IsNativeConsoleMenu);

    /// <summary>"launch", "audio", "mode", "fps", "hide", "language", "overlay"…: the row's key.</summary>
    [RelayCommand(CanExecute = nameof(CanOpenPicker))]
    private async Task OpenPickerAsync(string key)
    {
        if (!CanOpenPicker(key)) return;
        if (key == "mode" && FocusRow is { Monitor.IsActive: true } row)
        {
            var tab = ConsoleTabIndex;
            try
            {
                var timings = await Task.Run(() => GameDisplayMode.ReadOptions(row.Monitor.StableId,
                    Engine.Monitors.CurrentLayout, DxgiDisplayModes.Supported, out _));
                if (!ReferenceEquals(row, FocusRow) || ConsoleTabIndex != tab || SessionInProgress
                    || IsPickerOpen || IsRolePanelOpen || IsSetupWizardOpen) return;
                row.UpdateTimings(timings);
            }
            catch (Exception ex)
            {
                AppLog.Write($"Telas: falha ao consultar as frequências ({ex.GetType().Name})");
                return;
            }
        }
        var (title, options, selected) = key switch
        {
            "powerplan" when CanChoosePowerPlan => (LocalizationService.Get("PowerPlanTitle"),
                _powerPlans.Select(plan => (plan.Name, plan.Id.ToString("D"))).Prepend((LocalizationService.Get("DisplayNoChange"), "")),
                _loadedConfig.SessionPowerPlan ?? ""),
            "startpage" => (LocalizationService.Get("StartPageTitle"),
                new[] { "home", "library", "favorites" }.Select(page => (PageTitle(page), page)), _loadedConfig.Library.StartPage),
            "launch" => (LocalizationService.Get("LaunchCard"), LaunchOptions.Select(o => (o.Text, o.Value)), SelectedLaunch?.Value),
            "audio" => (LocalizationService.Get("AudioOutputCard"), AudioOptions.Select(o => (o.Text, o.Value)), SelectedAudio?.Value),
            "fps" when IsFpsAvailable => (LocalizationService.Get("FpsCard"),
                FpsOptions.Select(o => (o.Text, o.Value)).Append((LocalizationService.Get("FpsCustom"), "custom")), SelectedFps?.Value),
            "hide" => (LocalizationService.Get("HideOtherScreensCard"), HideStrategies.Select(o => (o.Text, o.Value)), SelectedHideStrategy?.Value),
            "language" => (LocalizationService.Get("LanguageCard"), LanguageOptions.Select(o => (o.Text, o.Value)), SelectedLanguage?.Value),
            "controllerlayout" => (LocalizationService.Get("ControllerLayoutCard"), ControllerLayoutOptions.Select(o => (o.Text, o.Value)), SelectedControllerLayout?.Value),
            "tvprovider" => (LocalizationService.Get("TvControlCard"), TvProviders.Select(o => (o.Text, o.Value)), SelectedTvProvider?.Value),
            "introstyle" => (LocalizationService.Get("IntroStyleCard"), IntroStyleOptions.Select(o => (o.Text, o.Value)), SelectedIntroStyle?.Value),
            "samsungWake" when CanEditSamsung => (LocalizationService.Get("TvSamsungAttempts"),
                Enumerable.Range(1, 5).Select(n => (n.ToString(), n.ToString())), SamsungWakeText),
            "samsungWait" when CanEditSamsung => (LocalizationService.Get("TvSamsungWait"),
                new[] { 0, 5, 10, 15, 20, 30, 45, 60 }.Select(n => (WaitText(n), n.ToString())), _samsungOptions.ConfirmationSeconds.ToString()),
            "samsungInput" when CanEditSamsung => (LocalizationService.Get("TvSamsungOverride"),
                Enumerable.Range(0, 5).Select(n => (InputText(n), n.ToString())), _samsungOptions.HdmiOverride.ToString()),
            "tvhdmi" => (LocalizationService.Get("TvHdmiCard"), TvHdmiInputs.Select(o => (o.Text, o.Value)), SelectedTvHdmiInput?.Value),
            "overlay" => (LocalizationService.Get("FpsOverlayCard"), FpsOverlayOptions.Select(o => (o.Text, o.Value)), SelectedFpsOverlay?.Value),
            "overlaysize" => (LocalizationService.Get("FpsOverlaySize"), FpsOverlaySizeOptions.Select(o => (o.Text, o.Value)), SelectedFpsOverlaySize?.Value),
            "overlayposition" => (LocalizationService.Get("FpsOverlayPosition"), FpsOverlayPositionOptions.Select(o => (o.Text, o.Value)), SelectedFpsOverlayPosition?.Value),
            "overlaycolor" => (LocalizationService.Get("FpsOverlayColor"), FpsOverlayColorOptions.Select(o => (o.Text, o.Value)), SelectedFpsOverlayColor?.Value),
            "profiles" when HasGameProfiles => (LocalizationService.Get("GameProfilesPickerTitle"),
                GameProfileItems.Select(p => (LocalizationService.Get("GameProfileRemove", p.Name), p.Value)), null),
            "mode" when FocusRow is not null => (LocalizationService.Get("ResolutionRefreshCard"), FocusRow.Modes.Select(m => (m.Text, m.Key)), FocusRow.SelectedMode?.Key),
            _ => (null, null, null)
        };
        if (title is null || options is null) return;

        _pickerKey = key;
        PickerTitle = title;
        PickerOptions.Clear();
        foreach (var (text, value) in options)
            PickerOptions.Add(new PickerItem(text, value, value == selected));
        IsRolePanelOpen = false;
        IsPickerOpen = true;
    }

    [RelayCommand]
    private async Task PickOptionAsync(PickerItem? item)
    {
        if (item is null || !IsPickerOpen || !PickerOptions.Any(row => ReferenceEquals(row, item))) return;
        if (!CanOpenPicker(_pickerKey)) { IsPickerOpen = false; return; }
        switch (_pickerKey)
        {
            case "powerplan": SavePowerPlan(item.Value); break;
            case "startpage": SaveStartPage(item.Value); break;
            case "launch": SelectedLaunch = LaunchOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedLaunch; break;
            case "audio": SelectedAudio = AudioOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedAudio; break;
            case "fps" when IsFpsAvailable:
                if (item.Value == "custom")
                {
                    IsPickerOpen = false;
                    await EditCustomFpsAsync();
                    return;
                }
                SelectedFps = FpsOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedFps;
                break;
            case "hide": SelectedHideStrategy = HideStrategies.FirstOrDefault(o => o.Value == item.Value) ?? SelectedHideStrategy; break;
            case "language": SelectedLanguage = LanguageOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedLanguage; break;
            case "controllerlayout": SelectedControllerLayout = ControllerLayoutOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedControllerLayout; break;
            case "tvprovider": SelectedTvProvider = TvProviders.FirstOrDefault(o => o.Value == item.Value) ?? SelectedTvProvider; break;
            case "introstyle": ChooseIntroStyle(item.Value); break;
            case "samsungWake" or "samsungWait" or "samsungInput": PickSamsungOption(_pickerKey, item.Value); break;
            case "tvhdmi": SelectedTvHdmiInput = TvHdmiInputs.FirstOrDefault(o => o.Value == item.Value) ?? SelectedTvHdmiInput; break;
            case "overlay": SelectedFpsOverlay = FpsOverlayOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedFpsOverlay; break;
            case "overlaysize": SelectedFpsOverlaySize = FpsOverlaySizeOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedFpsOverlaySize; break;
            case "overlayposition": SelectedFpsOverlayPosition = FpsOverlayPositionOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedFpsOverlayPosition; break;
            case "overlaycolor": SelectedFpsOverlayColor = FpsOverlayColorOptions.FirstOrDefault(o => o.Value == item.Value) ?? SelectedFpsOverlayColor; break;
            case "tile": PickTileMenu(item.Value); break;
            case "profiles":
                IsPickerOpen = false;
                await RemoveGameProfileAsync(GameProfileItems.FirstOrDefault(p => p.Value == item.Value));
                return;
            case "mode":
                if (FocusRow?.Modes.FirstOrDefault(m => m.Key == item.Value) is { } mode)
                {
                    FocusRow.SelectedMode = mode;
                    SaveQuietly();
                }
                break;
        }
        IsPickerOpen = false;
    }

    [RelayCommand]
    private void ClosePicker() => IsPickerOpen = false;

    [RelayCommand(CanExecute = nameof(CanEditSessionSetup))]
    private void OpenRolePanel(MonitorRowViewModel? row)
    {
        if (row is null || IsConsoleActive) return;
        RolePanelMonitor = row;
        IsRolePanelOpen = true;
    }

    /// <summary>"0" play here, "1" turn off, "2" keep on.</summary>
    [RelayCommand]
    private void SetRole(string index)
    {
        if (RolePanelMonitor is not null && int.TryParse(index, out var role)) RolePanelMonitor.RoleIndex = role;
        IsRolePanelOpen = false;
    }

    [RelayCommand]
    private void CloseRolePanel() => IsRolePanelOpen = false;
}

/// <summary>One row of the console option picker.</summary>
public sealed record PickerItem(string Text, string Value, bool IsSelected)
{
    internal ConsoleMode.Models.SavedDisplayMode? Mode { get; init; }
}
