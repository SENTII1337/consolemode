using ConsoleMode.Services;
using ConsoleMode.ViewModels;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace ConsoleMode;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }
    private Views.ConsoleHomeView? _homeView;
    private double _layoutScale = 1.0;
    private Windows.Graphics.RectInt32? _desktopBounds;
    private bool _desktopMaximized;
    private bool _desktopFullscreen;
    private Native.SessionSignals? _sessionSignals;
    internal event Action? ControllerResumed;
    private ControllerInput? _cancelInput;
    private Views.SessionPreparationView? _preparation;

    public void CaptureDesktopPlacement()
    {
        if (_desktopBounds is not null) return;
        _desktopBounds = new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        _desktopMaximized = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized };
        _desktopFullscreen = AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;
    }

    public void ShowConsoleMenuOnTv(ConsoleMode.Models.ScreenRect? screen)
    {
        if (screen is not { Width: > 0, Height: > 0 })
            throw new InvalidOperationException(LocalizationService.Get("GameScreenDidNotTurnOn"));
        EnsureHomeView();
        if (AppWindow.Presenter.Kind != AppWindowPresenterKind.FullScreen
            || AppWindow.Position.X != screen.X || AppWindow.Position.Y != screen.Y)
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
            if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.Restore();
            AppWindow.MoveAndResize(new(screen.X, screen.Y, screen.Width, screen.Height));
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        ActivateMenuForController();
    }

    public void RestoreDesktopPlacement()
    {
        if (_desktopBounds is not { } bounds) return;
        AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
        if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.Restore();
        AppWindow.MoveAndResize(bounds);
        if (_desktopMaximized && AppWindow.Presenter is OverlappedPresenter previous) previous.Maximize();
        if (_desktopFullscreen) AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        _desktopBounds = null;
        ActivateMenuForController();
    }

    public void ShowForCurrentSession()
    {
        ViewModel.CaptureResumeGameTarget();
        if (ViewModel.IsNativeConsoleMenu)
        {
            _ = ViewModel.ReopenConsoleMenuAsync();
            return;
        }
        EnsureHomeView();
        ViewModel.SelectStartPage();
        if (ViewModel.HomeShortcutShowsMenu)
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
            ActivateMenuForController();
            return;
        }
        Activate();
        Native.NativeWindows.ShowWindow(WindowNative.GetWindowHandle(this), 9);
        ActivateMenuForController();
    }

    private void ActivateMenuForController()
    {
        var home = EnsureHomeView();
        Activate();
        var foreground = Native.WindowSwitcher.Activate(WindowNative.GetWindowHandle(this));
        AppLog.Write($"Menu Console Mode: janela em primeiro plano={foreground}");
        home.RestoreControllerFocus();
    }

    internal void ActivateHome()
    {
        EnsureHomeView();
        Activate();
    }

    // Keep the HWND for tray messages and shortcuts, but defer the XAML tree and backdrop
    // until the first time Home is actually needed. All callers run on the window thread.
    private Views.ConsoleHomeView EnsureHomeView()
    {
        if (_homeView is not null) return _homeView;
        SystemBackdrop = new MicaBackdrop();
        var home = new Views.ConsoleHomeView();
        HomeHost.Children.Add(home);
        _homeView = home;
        UpdateTitleBarSpace();
        return home;
    }

    private void UpdateTitleBarSpace()
    {
        var fullscreen = AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen;
        AppTitleBar.Visibility = fullscreen ? Visibility.Collapsed : Visibility.Visible;
        _homeView?.SetTitleBarSpace(UiScale.HomeTopMargin(_layoutScale, fullscreen));
    }

    public MainWindow(MainViewModel viewModel, bool prepareHome = false)
    {
        ViewModel = viewModel;
        InitializeComponent();

        if (prepareHome) EnsureHomeView();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        // The Home logos are shrunk to the screen's own pixels, which now also follow the interface's scale.
        Controls.UiScaleHost.Attach(RootGrid, UiScaleBox, HomeHost, view =>
        {
            _layoutScale = view.Scale;
            UpdateTitleBarSpace();
            ViewModel.SetLogoScale(view.PixelScale);
        });

        var hwnd = WindowNative.GetWindowHandle(this);
        WatchSessionEvents(hwnd);
        var appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hwnd));
        var scale = Win32Dpi.GetScale(hwnd);
        appWindow.Resize(new Windows.Graphics.SizeInt32((int)(960 * scale), (int)(760 * scale)));
        appWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
        appWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        // Tall caption buttons: as high as the 48 px bar, instead of 32 px ones floating at the top.
        appWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        StyleCaptionButtons(appWindow.TitleBar);

        if (File.Exists(AppPaths.IconPath)) appWindow.SetIcon(AppPaths.IconPath);

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            // The interface is laid out for ~860 DIPs; don't let the window go narrower.
            presenter.PreferredMinimumWidth = (int)(900 * scale);
            presenter.PreferredMinimumHeight = (int)(640 * scale);
        }

        // The interface fills the screen, like a console (restoring gives the window its size back). Done the first time
        // the window shows: maximizing a window started hidden (--start, the tray) would show it.
        var maximized = false;
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated) return;
            EnsureHomeView();
            if (maximized) return;
            maximized = true;
            if (appWindow.Presenter is OverlappedPresenter p) p.Maximize();
        };

        // With the window in front the pad drives the interface; the controller mouse waits meanwhile.
        Activated += (_, e) => ViewModel.IsMainWindowActive = e.WindowActivationState != WindowActivationState.Deactivated;

        appWindow.Closing += (_, e) =>
        {
            if (!ViewModel.TryCloseToTray()) return;
            e.Cancel = true;
            appWindow.Hide();
        };

        // With "Minimize to the system tray" on, minimizing leaves the taskbar; the tray icon brings it back.
        appWindow.Changed += (_, e) =>
        {
            if (!e.DidPresenterChange) return;
            UpdateTitleBarSpace();
            if (!ViewModel.MinimizeToTray) return;
            if (appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized }) appWindow.Hide();
        };
    }

    private void WatchSessionEvents(nint hwnd)
    {
        void UpdateCancellation()
        {
            if (ViewModel.IsStarting && _preparation is null)
            {
                // A failed visual must not strand IsStarting or disable Back and Esc.
                try
                {
                    var view = new Views.SessionPreparationView(ViewModel);
                    Microsoft.UI.Xaml.Controls.Grid.SetRow(view, 1);
                    RootGrid.Children.Add(view);
                    _preparation = view;
                }
                catch (Exception ex) { AppLog.Write($"Preparação: botão indisponível ({ex.GetType().Name})"); }
            }
            if (_preparation is not null)
                _preparation.Visibility = ViewModel.IsStarting ? Visibility.Visible : Visibility.Collapsed;

            if (!ViewModel.IsStarting || !ViewModel.IsMainWindowActive)
            {
                _cancelInput?.Stop();
                return;
            }
            if (_cancelInput is null)
            {
                _cancelInput = new ControllerInput(DispatcherQueue) { IsActive = () => ViewModel.AcceptStartCancellation, ReadSonyHid = true };
                _cancelInput.Pressed += action =>
                {
                    if (action == ControllerAction.Back && ViewModel.AcceptStartCancellation)
                        _ = ViewModel.RestoreNowAsync();
                };
            }
            _cancelInput.Start();
            DispatcherQueue.TryEnqueue(() =>
            {
                // Home is disabled during preparation. Give Esc a focus target
                // without ever activating the hidden tray window or stealing a prompt.
                if (ViewModel.AcceptStartCancellation && AppWindow.IsVisible)
                    _preparation?.FocusCancel();
            });
        }

        void Refresh()
        {
            _sessionSignals ??= new Native.SessionSignals(hwnd,
                () => DispatcherQueue.TryEnqueue(() =>
                {
                    if (ViewModel.CanEmergencyRestore) _ = ViewModel.RestoreNowAsync();
                }), () =>
                {
                    if (ViewModel.CanEmergencyRestore) DispatcherQueue.TryEnqueue(ViewModel.OnDisplayChanged);
                }, resumed => DispatcherQueue.TryEnqueue(() =>
                {
                    ViewModel.InvalidateControllerWake();
                    if (resumed) ControllerResumed?.Invoke();
                }));
            _sessionSignals.WatchRestore(ViewModel.CanEmergencyRestore);
            ViewModel.EmergencyKeyRegistered = _sessionSignals?.ShortcutRegistered == true;
        }

        void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewModel.CanEmergencyRestore)) Refresh();
            if (e.PropertyName is nameof(ViewModel.IsStarting) or nameof(ViewModel.IsMainWindowActive)) UpdateCancellation();
        }
        ViewModel.PropertyChanged += Changed;
        Refresh();
        RootGrid.PreviewKeyDown += (_, e) =>
        {
            if (!ViewModel.AcceptStartCancellation || e.Key != Windows.System.VirtualKey.Escape) return;
            e.Handled = true;
            _ = ViewModel.RestoreNowAsync();
        };
        Closed += (_, _) =>
        {
            ViewModel.PropertyChanged -= Changed;
            ViewModel.ReleaseSessionHost();
            _cancelInput?.Dispose();
            _sessionSignals?.Dispose();
        };
    }

    /// <summary>
    /// Minimize, maximize and close over the interface's dark background: white, with the same soft veil on hover and
    /// press as its own buttons.
    /// </summary>
    private static void StyleCaptionButtons(AppWindowTitleBar bar)
    {
        bar.ButtonForegroundColor = Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        bar.ButtonInactiveForegroundColor = Windows.UI.Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF);
        bar.ButtonHoverForegroundColor = Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        bar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF);
        bar.ButtonPressedForegroundColor = Windows.UI.Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);
        bar.ButtonPressedBackgroundColor = Windows.UI.Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
    }

    private static class Win32Dpi
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(nint hwnd);

        public static double GetScale(nint hwnd)
        {
            var dpi = GetDpiForWindow(hwnd);
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
    }
}
