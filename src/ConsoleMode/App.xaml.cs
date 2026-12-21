using System.ComponentModel;
using System.Globalization;
using ConsoleMode.Services;
using ConsoleMode.ViewModels;
using Microsoft.UI.Xaml;

namespace ConsoleMode;

public partial class App : Application
{
    private static string InstanceMutexName => @"Local\ConsoleMode.Instance." + Native.WindowsSession.Suffix;
    private static string SignalPrefix => @"Local\ConsoleMode." + Native.WindowsSession.Suffix + ".";

    private MainWindow? _window;
    private TrayService? _tray;
    private ControllerHoldWatcher? _shortcuts;
    private ControllerConnectWatcher? _connect;
    private Mutex? _instanceMutex;
    private ActivationSignals? _signals;
    private ControlPipeService? _control;

    public static MainWindow? MainWindowInstance { get; private set; }
    public static MainViewModel? ViewModel { get; private set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            AppLog.Write($"Unhandled: {e.Exception}");
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Write($"Fatal: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Write($"Task: {e.Exception}");
            e.SetObserved();
        };
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var request = ActivationSignals.Parse(Environment.GetCommandLineArgs().Skip(1));
            _signals = new ActivationSignals(SignalPrefix);
            _instanceMutex = new Mutex(true, InstanceMutexName, out var isFirstInstance);
            if (!isFirstInstance)
            {
                // Hand the request to the running instance instead of fighting over the screens.
                _signals.Send(request);
                DisposeWatchers();
                Exit();
                return;
            }

            AppPaths.Initialize();
            if (Native.WindowsSession.Refresh()) CursorHider.RecoverAfterCrash();
            var initial = ConfigService.Read();
            LocalizationService.SetLanguage(LocalizationService.ResolveInitial(
                initial.Settings.AppLanguage, StartupService.ReadInstallerLanguage(), CultureInfo.CurrentUICulture.Name));
            ControllerInput.Warmup();
            ProtocolService.EnsureRegistered();
            // A protocol URI can contain arbitrary query parameters. Log only the resolved action.
            var action = request switch
            {
                ActivationAction.Start => "iniciar",
                ActivationAction.Stop => "restaurar",
                ActivationAction.Menu => "menu",
                ActivationAction.Tray => "bandeja",
                _ => "mostrar"
            };
            AppLog.Write($"Início: ação={action}, instalado={AppPaths.IsInstalled}, rtss-cli={AppPaths.HasRtssCli}");

            ViewModel = new MainViewModel();
            // A stop request with nothing running just opens the window.
            var interactive = ActivationSignals.ShowOpening(request);
            _window = new MainWindow(ViewModel, prepareHome: interactive);
            var controllerDiagnosticsQueued = false;
            _window.Activated += (_, activation) =>
            {
                if (controllerDiagnosticsQueued || activation.WindowActivationState == WindowActivationState.Deactivated) return;
                controllerDiagnosticsQueued = true;
                _ = Task.Run(() => AppLog.Write("Controles: " + ControllerInput.DescribeDevices().ReplaceLineEndings(" | ")));
            };
            MainWindowInstance = _window;
            _tray = new TrayService(_window, ViewModel);
            _window.Closed += (_, _) => DisposeWatchers();

            if (interactive)
            {
                // The opening covers the loading; it fades out once InitializeAsync is done.
                ViewModel.BeginIntro(initial.Settings);
                _window.ActivateHome();
            }
            try
            {
                await ViewModel.InitializeAsync(initial, interactive);
            }
            finally
            {
                await ViewModel.FinishIntroAsync();
            }

            if (_signals is null) return; // closed while loading
            request = _signals.TakeInitial(request);
            _signals.Listen(next => _window.DispatcherQueue.TryEnqueue(() => HandleActivation(next)));
            _control = new ControlPipeService(ViewModel, _window.DispatcherQueue, HandleStartRequestAsync, _tray.ShowWindow);
            WatchGuideButton();

            if (request == ActivationAction.Tray) return;
            if (request == ActivationAction.Start && await ViewModel.TryAutoStartAsync()) return;
            if (request == ActivationAction.Menu && ActivationSignals.CanPreview(
                initial.Settings.SetupWizardDone, ViewModel.HasMonitors, ViewModel.IsStatusOpen || initial.WarningKey is not null))
            {
                if (!ViewModel.IsSessionMenuOpen) await ViewModel.ToggleSessionMenuAsync();
                if (_signals is null || ViewModel.IsSessionMenuOpen) return;
            }
            if (!interactive)
            {
                _window.ActivateHome();
                await Task.Yield();
            }
            if (request == ActivationAction.Show) ViewModel.SelectStartPage();
            await ViewModel.OfferSetupAsync();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Startup: {ex}");
            if (_window is not null) _window.ActivateHome();
            else
            {
                DisposeWatchers();
                Exit();
            }
        }
    }

    private void HandleActivation(ActivationAction action)
    {
        if (_signals is null || ViewModel is null || !Native.WindowsSession.Refresh()) return;
        switch (action)
        {
            case ActivationAction.Menu:
                ViewModel.ToggleSessionMenu();
                break;
            case ActivationAction.Start:
                _ = HandleStartRequestAsync();
                break;
            case ActivationAction.Stop when ViewModel.SessionInProgress || ViewModel.RestorePending:
                _ = ViewModel.RestoreNowAsync();
                break;
            case ActivationAction.Stop:
            case ActivationAction.Show:
                _tray?.ShowWindow();
                break;
        }
    }

    /// <summary>Shortcut, protocol or Home button: enter console mode, or show why it couldn't.</summary>
    private async Task HandleStartRequestAsync()
    {
        if (ViewModel is null || !Native.WindowsSession.Refresh()) return;
        if (ViewModel.IsConsoleActive || !await ViewModel.TryAutoStartAsync())
            _tray?.ShowWindow();
    }

    /// <summary>
    /// Use the saved bindings, including the first-run session-only menu.
    /// Guide gestures: one tap for Steam, two for this window, five seconds for the overlay.
    /// Other Home bindings keep their saved action and duration. Menu: the Session menu, in a session
    /// and (unless turned off) outside one. Exit, in a session: back to the PC.
    /// </summary>
    private void WatchGuideButton()
    {
        if (_window is null || ViewModel is null) return;
        _shortcuts = new ControllerHoldWatcher(_window.DispatcherQueue);
        _window.ControllerResumed += _shortcuts.OnResume;
        _shortcuts.GuideGesture += action =>
        {
            if (ViewModel is null || !ViewModel.GuideButtonGestures || ViewModel.IsCapturingShortcut
                || !Native.WindowsSession.Refresh()) return;
            switch (action)
            {
                case GuideButtonAction.ShowConsoleMode:
                    ViewModel.LaunchedByController = true;
                    _tray?.ShowWindow();
                    break;
                case GuideButtonAction.ConsoleOverlay:
                    _ = ViewModel.ToggleSessionMenuAsync(fromShortcut: true);
                    break;
                case GuideButtonAction.Steam:
                    if (ViewModel.Engine.State.RunningGame == GameKey.None
                        && GuideButtonGesture.OpenBigPicture(SteamSession.IsRunning(), SteamSession.RunningAppId()))
                    {
                        try { new LaunchService().StartBigPicture(); }
                        catch (Exception ex) { AppLog.Write($"Controle: falha ao abrir Big Picture ({ex.GetType().Name})"); }
                    }
                    break;
            }
        };
        _shortcuts.Held += slot =>
        {
            if (ViewModel is null || !Native.WindowsSession.Refresh()) return;
            switch (slot)
            {
                case ShortcutSlot.Home:
                    AppLog.Write("Controle: atalho Home");
                    ViewModel.LaunchedByController = true;
                    if (ViewModel.HomeShortcutShowsMenu) _tray?.ShowWindow();
                    else _ = HandleStartRequestAsync();
                    break;
                case ShortcutSlot.Exit when ViewModel.CanEmergencyRestore:
                    AppLog.Write("Controle: atalho Voltar ao PC");
                    _ = ViewModel.RestoreNowAsync();
                    break;
                case ShortcutSlot.Menu:
                    AppLog.Write("Controle: atalho Menu da sessão");
                    _ = ViewModel.ToggleSessionMenuAsync(fromShortcut: true);
                    break;
                case ShortcutSlot.TaskView:
                    AppLog.Write("Controle: atalho Visão de tarefas");
                    ViewModel.ToggleTaskView();
                    break;
            }
        };
        ViewModel.PropertyChanged += OnViewModelChangedForGuide;
        Native.WindowsSession.Changed += OnWindowsSessionChanged;
        RefreshGuideWatch();

        // Issue #29: a pad connecting while we're in the tray means "I'm on the couch".
        _connect = new ControllerConnectWatcher(_window.DispatcherQueue)
        {
            CanTrigger = () => Native.WindowsSession.Refresh() && ViewModel.AutoStartOnController && !ViewModel.IsConsoleActive && !_window.AppWindow.IsVisible
        };
        _connect.PresenceChanged += () => ViewModel?.OnControllerPresenceChanged();
        _connect.Connected += () =>
        {
            if (ViewModel is not null) ViewModel.LaunchedByController = true;
            _ = HandleStartRequestAsync();
        };
    }

    private void OnWindowsSessionChanged(bool interactive)
    {
        _window?.DispatcherQueue.TryEnqueue(() =>
        {
            ViewModel?.OnWindowsSessionChanged(Native.WindowsSession.IsInteractive);
            _shortcuts?.OnResume();
            _connect?.QuietFor(ControllerConnectPolicy.RestoreGrace);
            RefreshGuideWatch();
        });
    }

    private void DisposeWatchers()
    {
        Native.WindowsSession.Changed -= OnWindowsSessionChanged;
        ViewModel?.CancelPendingMenu();
        if (ViewModel is not null) ViewModel.PropertyChanged -= OnViewModelChangedForGuide;
        if (_window is not null && _shortcuts is not null) _window.ControllerResumed -= _shortcuts.OnResume;
        _shortcuts?.Dispose();
        _connect?.Dispose();
        _control?.Dispose();
        _signals?.Dispose();
        _signals = null;
        _tray?.Dispose();
        _instanceMutex?.Dispose();
    }

    private void OnViewModelChangedForGuide(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is MainViewModel.ShortcutsProperty or nameof(MainViewModel.HomeButtonShortPress)
            or nameof(MainViewModel.GuideButtonGestures)
            or nameof(MainViewModel.IsConsoleActive) or nameof(MainViewModel.MenuOutsideSession)
            or nameof(MainViewModel.CanEmergencyRestore) or nameof(MainViewModel.IsControllerTestOpen)
            || ViewModel?.IsControllerTestOpen == true && e.PropertyName == nameof(MainViewModel.IsMainWindowActive))
            RefreshGuideWatch();
        if (e.PropertyName == nameof(MainViewModel.IsConsoleActive) && ViewModel?.IsConsoleActive == false)
            _connect?.QuietFor(ControllerConnectPolicy.RestoreGrace);
    }

    private void RefreshGuideWatch()
    {
        if (_shortcuts is null || ViewModel is null) return;
        var home = ViewModel.GetShortcut(ShortcutSlot.Home);
        var task = ViewModel.GetShortcut(ShortcutSlot.TaskView);
        var active = ViewModel.IsConsoleActive;
        var idle = Native.WindowsSession.IsInteractive && !ViewModel.IsCapturingShortcut && !(ViewModel.IsControllerTestOpen && ViewModel.IsMainWindowActive);
        var watchHome = ControllerHomeAction.ShouldWatch(
            ViewModel.HomeShortcutShowsMenu ? ControllerHomeAction.Show : ControllerHomeAction.Start,
            home != 0, !idle, active);
        var guideGestures = ViewModel.GuideButtonGestures;
        _shortcuts.ConfigureGuideGestures(idle && guideGestures);
        ushort Binding(ushort mask) => guideGestures && mask == ControllerShortcuts.Guide ? (ushort)0 : mask;
        if (ShortcutDiagnostics.Enabled)
            AppLog.Write($"Controle: contexto sessão={active}, livre={idle}, Home={watchHome}, menu fora={ViewModel.MenuOutsideSession}, máscara=0x{ViewModel.GetShortcut(ShortcutSlot.Menu):X4}");
        _shortcuts.Configure(ShortcutSlot.Home, watchHome ? Binding(home) : (ushort)0,
            ControllerHomeAction.ShortPressActive(home, ViewModel.HomeButtonShortPress) ? TimeSpan.Zero : ControllerHoldWatcher.LongHold);
        _shortcuts.Configure(ShortcutSlot.Menu, idle && (active || ViewModel.MenuOutsideSession)
            ? Binding(ViewModel.GetShortcut(ShortcutSlot.Menu)) : (ushort)0, TimeSpan.FromSeconds(ControllerShortcuts.MenuHoldSeconds));
        _shortcuts.Configure(ShortcutSlot.Exit, idle && ViewModel.CanEmergencyRestore
            ? Binding(ViewModel.GetShortcut(ShortcutSlot.Exit)) : (ushort)0, ControllerHoldWatcher.LongHold);
        _shortcuts.Configure(ShortcutSlot.TaskView, idle ? Binding(task) : (ushort)0,
            TimeSpan.FromMilliseconds(task == ControllerShortcuts.Guide ? 600 : 250));
        _shortcuts.Refresh();
    }
}
