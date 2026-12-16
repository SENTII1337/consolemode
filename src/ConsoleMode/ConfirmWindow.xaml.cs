using ConsoleMode.Native;
using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace ConsoleMode;

/// <summary>
/// "Está vendo esta tela?" on the game screen, like Windows' "Keep display settings?".
/// Result is false on timeout, on "Voltar ao normal" or if the window is closed.
/// </summary>
public sealed partial class ConfirmWindow : Window
{
    private const double WidthDip = 520;
    private const double HeightDip = 340;

    private readonly TaskCompletionSource<bool> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DispatcherQueueTimer _timer;
    private readonly ControllerInput _controller;
    private int _secondsLeft;

    public Task<bool> Result => _result.Task;

    /// <summary>How the prompt was answered, for the log and the test result.</summary>
    public string AnsweredBy { get; private set; } = "tempo esgotado";

    public ConfirmWindow(ScreenRect? target, int seconds)
    {
        InitializeComponent();
        _secondsLeft = seconds;
        CountdownBar.Maximum = seconds;
        UpdateTexts();

        var hwnd = WindowNative.GetWindowHandle(this);
        var appWindow = AppWindow.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd));
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            // The border-only presenter retained dozens of native handles per
            // prompt on Windows 11. Use the same presenter style as the menu.
            presenter.SetBorderAndTitleBar(false, false);
        }
        WindowPlacement.CenterOn(appWindow, target, WidthDip, HeightDip);

        ShowControllerHints(ControllerInput.DetectFamily());
        _controller = new ControllerInput(DispatcherQueue)
        {
            ReadSonyHid = true,
            IsActive = () => NativeWindows.GetForegroundWindow() == hwnd
        };
        _controller.Pressed += OnController;
        Root.KeyDown += OnKeyDown;
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += OnTick;
        Root.Loaded += OnLoaded;
        Activated += OnActivated;
        Closed += OnClosed;
        LocalizationService.LanguageChanged += OnLanguageChanged;
    }

    private void OnController(ControllerAction action)
    {
        // Directions and unrelated buttons must never reject a visible game screen.
        if (action == ControllerAction.Confirm) Finish(true, "controle");
        else if (action == ControllerAction.Back) Finish(false, "controle");
    }

    private void OnKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        e.Handled = true;
        Finish(false, "teclado");
    }

    private void OnTick(DispatcherQueueTimer timer, object args)
    {
        _secondsLeft--;
        UpdateCountdown();
        if (_secondsLeft <= 0) Finish(false, "tempo esgotado");
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_result.Task.IsCompleted) return;
        FocusConfirmation();
        _controller.Start();
        _timer.Start();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated)
            FocusConfirmation();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _result.TrySetResult(false);
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        Activated -= OnActivated;
        Closed -= OnClosed;
        Root.KeyDown -= OnKeyDown;
        Root.Loaded -= OnLoaded;
        RevertButton.Click -= OnRevert;
        KeepButton.Click -= OnKeep;
        _timer.Stop();
        _timer.Tick -= OnTick;
        _controller.Pressed -= OnController;
        _controller.Dispose();
    }

    /// <summary>Show the prompt above the menu and give its default button keyboard focus.</summary>
    public void ShowPrompt()
    {
        Activate();
        var foreground = WindowSwitcher.Activate(WindowNative.GetWindowHandle(this));
        AppLog.Write($"Confirmação na tela de jogo: janela em primeiro plano={foreground}");
        FocusConfirmation();
    }

    private void FocusConfirmation() => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
    {
        if (_result.Task.IsCompleted || !Root.IsLoaded) return;
        Root.UpdateLayout();
        KeepButton.Focus(FocusState.Keyboard);
    });

    private void ShowControllerHints(ControllerFamily family)
    {
        var xbox = family is ControllerFamily.Xbox or ControllerFamily.Other ? Visibility.Visible : Visibility.Collapsed;
        var ps = family == ControllerFamily.PlayStation ? Visibility.Visible : Visibility.Collapsed;
        KeepXboxGlyph.Visibility = BackXboxGlyph.Visibility = xbox;
        KeepPsGlyph.Visibility = BackPsGlyph.Visibility = ps;
    }

    private void OnKeep(object sender, RoutedEventArgs e) => Finish(true, "mouse/teclado");

    private void OnRevert(object sender, RoutedEventArgs e) => Finish(false, "mouse/teclado");

    private void Finish(bool keep, string answeredBy)
    {
        if (_result.Task.IsCompleted) return;
        _timer.Stop();
        _controller.Stop();
        AnsweredBy = answeredBy;
        _result.TrySetResult(keep);
        Close();
    }

    private void UpdateCountdown()
    {
        CountdownBar.Value = _secondsLeft;
        CountdownText.Text = LocalizationService.Get("Countdown", _secondsLeft);
    }

    // Window-level x:Bind adds an Activated handler that outlives a closed prompt.
    private void UpdateTexts()
    {
        if (_result.Task.IsCompleted) return;
        var texts = LocalizationService.Texts;
        ConfirmTitle.Text = texts.ConfirmTitle;
        ConfirmDescription.Text = texts.ConfirmDescription;
        RevertLabel.Text = texts.Revert;
        KeepLabel.Text = texts.Continue;
        UpdateCountdown();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(UpdateTexts);
}
