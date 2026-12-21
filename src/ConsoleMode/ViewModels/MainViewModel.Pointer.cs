using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

// The mouse pointer, from the session menu, in a session or outside one (both go back to off when a
// session starts or ends): "Hide the mouse pointer" hides it until turned off, nothing automatic;
// "Control the mouse" lets the controller drive it. One excludes the other: an invisible pointer
// can't be steered.
public partial class MainViewModel
{
    private readonly ControllerMouse _controllerMouse = new();
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _launcherPointerTimer;
    private nint _automaticPointerWindow;
    private bool _automaticPointerBlocked;

    private void RefreshLauncherPointer()
    {
        var profile = Engine.LauncherPointer;
        _automaticPointerWindow = !_automaticPointerBlocked && profile is not null && IsConsoleActive
            ? Native.LauncherPointerTarget.Read(profile.Executable, profile.Directory) : 0;
        UpdateSessionPointer();
    }

    private void WatchLauncherPointer()
    {
        if (IsConsoleActive && Engine.LauncherMouseEnabled && Native.WindowsSession.IsInteractive && !_automaticPointerBlocked)
        {
            if (_launcherPointerTimer is null)
            {
                _launcherPointerTimer = _dispatcher.CreateTimer();
                _launcherPointerTimer.Interval = TimeSpan.FromMilliseconds(250);
                _launcherPointerTimer.Tick += (_, _) => RefreshLauncherPointer();
            }
            if (!_launcherPointerTimer.IsRunning) _launcherPointerTimer.Start();
        }
        else
        {
            _launcherPointerTimer?.Stop();
            _automaticPointerWindow = 0;
        }
    }

    /// <summary>Session menu: the pointer is hidden until this is turned off or a session starts or ends. Never saved.</summary>
    [ObservableProperty] private bool _isCursorHidden;

    /// <summary>Session menu: the sticks and A drive the mouse. Never saved; every session starts with it off.</summary>
    [ObservableProperty] private bool _isControllerMouseOn;

    /// <summary>The main window has the focus: the pad drives its interface then, not the mouse (set by the window).</summary>
    [ObservableProperty] private bool _isMainWindowActive;

    partial void OnIsMainWindowActiveChanged(bool value)
    {
        if (IsLibraryTab)
        {
            if (value && !IsStarting) _ = RefreshLibraryAsync();
            if (!value) ReleaseLibrary();
        }
        UpdateHomeArt();
        UpdateSessionPointer();
        UpdateBatteryPolling();
        UpdateControllerTest();
        if (value)
        {
            RefreshVisibleSettings();
            DetectController();
            RefreshWakeIfNeeded();
            _ = RetryMissingDisplaysAsync();
        }
    }

    /// <summary>A session started or ended: what the menu turned on for the pointer goes back to off.</summary>
    private void ResetSessionPointer()
    {
        _automaticPointerBlocked = false;
        _automaticPointerWindow = 0;
        IsControllerMouseOn = false;
        IsCursorHidden = false;
        UpdateSessionPointer();
    }

    /// <summary>The help line under the menu row, with the confirm button of the pad in use (A or ✕).</summary>
    public string ControllerMouseHint => LocalizationService.Get("ControllerMouseHint", HintConfirm);

    partial void OnIsCursorHiddenChanged(bool value)
    {
        if (value) IsControllerMouseOn = false;
        UpdateSessionPointer();
    }

    partial void OnIsControllerMouseOnChanged(bool value)
    {
        if (value) IsCursorHidden = false;
        UpdateSessionPointer();
    }

    partial void OnIsSessionMenuOpenChanged(bool value)
    {
        if (value) OnPropertyChanged(nameof(ControllerMouseHint));
        UpdateBatteryPolling();
        UpdateSessionPointer();
    }

    [RelayCommand]
    private void ToggleCursorHidden() => IsCursorHidden = !IsCursorHidden;

    [RelayCommand]
    private void ToggleControllerMouse() => IsControllerMouseOn = !IsControllerMouseOn;

    [ObservableProperty] private bool _steamLauncherMouse = true;

    partial void OnSteamLauncherMouseChanged(bool value)
    {
        Engine.SetSteamLauncherMouse(value);
        UpdateSessionPointer();
        SaveQuietly();
    }

    [RelayCommand]
    private void ToggleSteamLauncherMouse() => SteamLauncherMouse = !SteamLauncherMouse;

    /// <summary>Brings the pointer and the controller mouse in line with the menu and the choices.</summary>
    internal void OnWindowsSessionChanged(bool interactive)
    {
        CancelPendingMenu();
        if (!interactive)
        {
            _operations.Suspend();
            if (_menuChange is { } change) _ = change.CancelAsync();
            CloseSessionMenu();
        }
        if (interactive && IsConsoleActive)
        {
            Engine.Monitors.ClearCache();
            OnDisplayChanged();
        }
        UpdateSessionPointer();
    }

    private void UpdateSessionPointer()
    {
        WatchLauncherPointer();
        CursorHider.SetHidden(Native.WindowsSession.IsInteractive && IsCursorHidden && _automaticPointerWindow == 0);

        // While the menu, the main window or Task View (from the shortcut) is up the pad drives it, not the mouse.
        _controllerMouse.Paused = !Native.WindowsSession.IsInteractive || IsSessionMenuOpen || IsMainWindowActive || IsTaskViewOpen;
        _controllerMouse.CanSend = () => Native.WindowsSession.IsInteractive
            && (IsControllerMouseOn || _automaticPointerWindow != 0
                && Native.NativeWindows.GetForegroundWindow() == _automaticPointerWindow);
        if (IsControllerMouseOn || _automaticPointerWindow != 0)
            _controllerMouse.Start(SessionBounds?.Height ?? 1080);
        else
            _controllerMouse.Stop();
    }
}
