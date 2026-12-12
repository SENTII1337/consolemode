using System.ComponentModel;
using System.Globalization;
using ConsoleMode.Services;
using ConsoleMode.ViewModels;
using Microsoft.UI.Xaml;

namespace ConsoleMode;

public partial class App : Application
{
    private const string InstanceMutexName = @"Local\ConsoleMode.Instance";
    private const string ShowSignalName = @"Local\ConsoleMode.Show";
    private const string StartSignalName = @"Local\ConsoleMode.Start";
    private const string StopSignalName = @"Local\ConsoleMode.Stop";
    private const string MenuSignalName = @"Local\ConsoleMode.Menu";

    private MainWindow? _window;
    private TrayService? _tray;
    private ControllerHoldWatcher? _shortcuts;
    private ControllerConnectWatcher? _connect;
    private Mutex? _instanceMutex;
    private EventWaitHandle? _showSignal;
    private EventWaitHandle? _startSignal;
    private EventWaitHandle? _stopSignal;
    private EventWaitHandle? _menuSignal;
    private ControlPipeService? _control;
    private readonly List<RegisteredWaitHandle> _signalWaits = [];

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
        var cliArgs = Environment.GetCommandLineArgs().Skip(1).ToList();
        bool HasArg(string name) => cliArgs.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        // consolemode://start|stop|show arrives as the only argument (ProtocolService).
        var protocolAction = cliArgs.Select(ProtocolService.ParseAction).FirstOrDefault(a => a is not null);
        var autoStart = HasArg(ShortcutService.StartArgument) || protocolAction == ProtocolService.StartAction;
        var stopRequest = HasArg(ShortcutService.StopArgument) || protocolAction == ProtocolService.StopAction;
        var menuRequest = protocolAction == ProtocolService.MenuAction;
        // --tray: launched with Windows; stay in the tray until the user opens the window.
        var trayOnly = !autoStart && HasArg(StartupService.TrayArgument);

        _instanceMutex = new Mutex(true, InstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            // Hand the request to the running instance (tray) instead of fighting over the screens.
            if (!trayOnly) SignalRunningInstance(autoStart ? StartSignalName : stopRequest ? StopSignalName : menuRequest ? MenuSignalName : ShowSignalName);
            Exit();
            return;
        }

        try
        {
            AppPaths.Initialize();
            CursorHider.RecoverAfterCrash();
            var initial = ConfigService.Read();
            LocalizationService.SetLanguage(LocalizationService.ResolveInitial(
                initial.Settings.AppLanguage, StartupService.ReadInstallerLanguage(), CultureInfo.CurrentUICulture.Name));
            ControllerInput.Warmup();
            ProtocolService.EnsureRegistered();
            // A protocol URI can contain arbitrary query parameters. Log only the resolved action.
            var action = autoStart ? "iniciar" : stopRequest ? "restaurar" : menuRequest ? "menu" : trayOnly ? "bandeja" : "mostrar";
            AppLog.Write($"Início: ação={action}, instalado={AppPaths.IsInstalled}, rtss-cli={AppPaths.HasRtssCli}");

            ViewModel = new MainViewModel();
            _window = new MainWindow(ViewModel);
            var controllerDiagnosticsQueued = false;
            _window.Activated += (_, activation) =>
            {
                if (controllerDiagnosticsQueued || activation.WindowActivationState == WindowActivationState.Deactivated) return;
                controllerDiagnosticsQueued = true;
                _ = Task.Run(() => AppLog.Write("Controles: " + ControllerInput.DescribeDevices().ReplaceLineEndings(" | ")));
            };
            MainWindowInstance = _window;
            _tray = new TrayService(_window, ViewModel);
            ListenForSignals();
            // same requests as consolemode:// links, plus a status reply (see ControlPipeService)
            _control = new ControlPipeService(ViewModel, _window.DispatcherQueue, HandleStartRequestAsync, _tray.ShowWindow);
            _window.Closed += (_, _) => DisposeWatchers();
            WatchGuideButton();

            // A stop request with nothing running just opens the window.
            if (!autoStart && !trayOnly)
            {
                // The opening covers the loading; it fades out once InitializeAsync is done.
                ViewModel.BeginIntro(initial.Settings);
                _window.Activate();
            }
            try
            {
                await ViewModel.InitializeAsync(initial, interactive: !autoStart && !trayOnly);
            }
            finally
            {
                await ViewModel.FinishIntroAsync();
            }

            if (!autoStart && !trayOnly) await ViewModel.OfferSetupAsync();

            if (autoStart && !await ViewModel.TryAutoStartAsync())
            {
                _window.Activate();
                await Task.Yield();
                await ViewModel.OfferSetupAsync();
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"Startup: {ex}");
            _window?.Activate();
        }
    }

    private static void SignalRunningInstance(string signalName)
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(signalName, out var handle))
            {
                using (handle) handle.Set();
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"Instância: não foi possível avisar a instância aberta: {ex.Message}");
        }
    }

    private void ListenForSignals()
    {
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
        _startSignal = new EventWaitHandle(false, EventResetMode.AutoReset, StartSignalName);
        _stopSignal = new EventWaitHandle(false, EventResetMode.AutoReset, StopSignalName);
        _menuSignal = new EventWaitHandle(false, EventResetMode.AutoReset, MenuSignalName);
        _signalWaits.Add(ThreadPool.RegisterWaitForSingleObject(_menuSignal, (_, _) =>
            _window?.DispatcherQueue.TryEnqueue(() => ViewModel?.ToggleSessionMenu()), null, Timeout.Infinite, executeOnlyOnce: false));

        _signalWaits.Add(ThreadPool.RegisterWaitForSingleObject(_showSignal, (_, _) =>
            _window?.DispatcherQueue.TryEnqueue(() => _tray?.ShowWindow()), null, Timeout.Infinite, executeOnlyOnce: false));

        _signalWaits.Add(ThreadPool.RegisterWaitForSingleObject(_startSignal, (_, _) =>
            _window?.DispatcherQueue.TryEnqueue(() => _ = HandleStartRequestAsync()), null, Timeout.Infinite, executeOnlyOnce: false));

        _signalWaits.Add(ThreadPool.RegisterWaitForSingleObject(_stopSignal, (_, _) =>
            _window?.DispatcherQueue.TryEnqueue(() =>
            {
                if (ViewModel is null) return;
                if (ViewModel.IsConsoleActive || ViewModel.IsStarting || ViewModel.IsRestoring) _ = ViewModel.RestoreNowAsync();
                else _tray?.ShowWindow();
            }), null, Timeout.Infinite, executeOnlyOnce: false));
    }

    /// <summary>Shortcut, protocol or Home button: enter console mode, or show why it couldn't.</summary>
    private async Task HandleStartRequestAsync()
    {
        if (ViewModel is null) return;
        if (ViewModel.IsConsoleActive || !await ViewModel.TryAutoStartAsync())
            _tray?.ShowWindow();
    }

    /// <summary>
    /// The shortcuts the user picked (Settings, or the first-run setup); none is set until then.
    /// Home: open the main menu or enter console mode, according to its action setting
    /// (a hold, or a press once Game Bar's shortcut is off). Menu: the Session menu, in a session
    /// and (unless turned off) outside one. Exit, in a session: back to the PC.
    /// </summary>
    private void WatchGuideButton()
    {
        if (_window is null || ViewModel is null) return;
        _shortcuts = new ControllerHoldWatcher(_window.DispatcherQueue);
        _shortcuts.Held += slot =>
        {
            if (ViewModel is null) return;
            switch (slot)
            {
                case ShortcutSlot.Home:
                    AppLog.Write("Controle: atalho Home");
                    ViewModel.LaunchedByController = true;
                    if (ViewModel.HomeShortcutShowsMenu) _tray?.ShowWindow();
                    else _ = HandleStartRequestAsync();
                    break;
                case ShortcutSlot.Exit when ViewModel.IsConsoleActive:
                    AppLog.Write("Controle: atalho Voltar ao PC");
                    _ = ViewModel.RestoreNowAsync();
                    break;
                case ShortcutSlot.Menu:
                    AppLog.Write("Controle: atalho Menu da sessão");
                    ViewModel.ToggleSessionMenu();
                    break;
                case ShortcutSlot.TaskView:
                    AppLog.Write("Controle: atalho Visão de tarefas");
                    ViewModel.ToggleTaskView();
                    break;
            }
        };
        ViewModel.PropertyChanged += OnViewModelChangedForGuide;
        RefreshGuideWatch();

        // Issue #29: a pad connecting while we're in the tray means "I'm on the couch".
        _connect = new ControllerConnectWatcher(_window.DispatcherQueue)
        {
            CanTrigger = () => ViewModel.AutoStartOnController && !ViewModel.IsConsoleActive && !_window.AppWindow.IsVisible
        };
        _connect.PresenceChanged += () => ViewModel?.OnControllerPresenceChanged();
        _connect.Connected += () =>
        {
            if (ViewModel is not null) ViewModel.LaunchedByController = true;
            _ = HandleStartRequestAsync();
        };
    }

    private void DisposeWatchers()
    {
        if (ViewModel is not null) ViewModel.PropertyChanged -= OnViewModelChangedForGuide;
        _shortcuts?.Dispose();
        _connect?.Dispose();
        _control?.Dispose();
        foreach (var wait in _signalWaits) wait.Unregister(null);
        _signalWaits.Clear();
        _showSignal?.Dispose();
        _startSignal?.Dispose();
        _stopSignal?.Dispose();
        _menuSignal?.Dispose();
        _tray?.Dispose();
        _instanceMutex?.Dispose();
    }

    private void OnViewModelChangedForGuide(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is MainViewModel.ShortcutsProperty or nameof(MainViewModel.HomeButtonShortPress)
            or nameof(MainViewModel.IsConsoleActive) or nameof(MainViewModel.MenuOutsideSession))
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
        var idle = !ViewModel.IsCapturingShortcut;
        var watchHome = ControllerHomeAction.ShouldWatch(
            ViewModel.HomeShortcutShowsMenu ? ControllerHomeAction.Show : ControllerHomeAction.Start,
            home != 0, !idle, active);
        _shortcuts.Configure(ShortcutSlot.Home, watchHome ? home : (ushort)0,
            ViewModel.HomeButtonShortPress ? TimeSpan.Zero : ControllerHoldWatcher.LongHold);
        _shortcuts.Configure(ShortcutSlot.Menu, idle && (active || ViewModel.MenuOutsideSession)
            ? ViewModel.GetShortcut(ShortcutSlot.Menu) : (ushort)0, TimeSpan.FromMilliseconds(250));
        _shortcuts.Configure(ShortcutSlot.Exit, idle && active
            ? ViewModel.GetShortcut(ShortcutSlot.Exit) : (ushort)0, ControllerHoldWatcher.LongHold);
        _shortcuts.Configure(ShortcutSlot.TaskView, idle ? task : (ushort)0,
            TimeSpan.FromMilliseconds(task == ControllerShortcuts.Guide ? 600 : 250));
        _shortcuts.Refresh();
    }
}
