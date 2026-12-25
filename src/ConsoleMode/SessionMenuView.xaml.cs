using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Services;
using ConsoleMode.ViewModels;
using Microsoft.UI.Composition;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace ConsoleMode;

/// <summary>
/// A panel beside the game on the session display, with three tabs: quick settings, open windows
/// and tools. Exclusive fullscreen games may not accept an overlay.
/// </summary>
internal sealed class SessionMenuWindow : Window
{
    private SessionMenuView? _current;
    internal bool IsClosed { get; private set; }

    internal SessionMenuWindow()
    {
        Title = "Console Mode";
        Closed += OnClosed;
    }

    // A native WinUI window carries a cost even after Close. Reuse just the host
    // and give every opening its own controls, input subscriptions and identity.
    internal SessionMenuView Open(MainViewModel viewModel, ScreenRect? target)
    {
        if (IsClosed || _current is not null) throw new InvalidOperationException();
        var view = new SessionMenuView(this, viewModel, target);
        try
        {
            _current = view;
            Content = view;
            return view;
        }
        catch
        {
            _current = null;
            view.Detach();
            throw;
        }
    }

    internal void Dismiss(SessionMenuView view)
    {
        if (IsClosed || !ReferenceEquals(_current, view)) return;
        try
        {
            AppWindow.Hide();
            Content = null;
            SystemBackdrop = null;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: não foi possível ocultar a janela ({ex.GetType().Name})");
            Close();
        }
        finally { _current = null; view.Detach(); }
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnClosed;
        IsClosed = true;
        _current?.Detach();
        _current = null;
    }
}

// A Window with x:Bind subscribes to Activated for its lifetime. Put those
// bindings on the visual tree so its listeners leave with the content.
public sealed partial class SessionMenuView : UserControl
{
    private readonly SessionMenuWindow _window;
    private static readonly UISettings Ui = new();

    private readonly nint _hwnd;
    // Kept: its handlers keep the list's edges and thumb in line with the scrolling.
    private readonly Controls.ScrollEdges _rowsEdges;
    private readonly GamepadNavigator _navigator;
    private ScreenRect? _target;
    private bool _closing;
    private bool _detached;
    private readonly bool _animateEntrance = Animate;
    private bool _showRequested;
    private bool _entered;
    internal event Action<SessionMenuView>? Dismissed;
    internal bool IsClosing => _closing;
    private Control? _pickerOpener;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _closeTimer;
    private SwitchWindowItem? _pendingCloseItem;
    private int _pendingCloseIndex;

    public MainViewModel ViewModel { get; }

    internal SessionMenuView(SessionMenuWindow window, MainViewModel viewModel, ScreenRect? target)
    {
        _window = window;
        ViewModel = viewModel;
        InitializeComponent();
        _target = target;
        Controls.UiScaleHost.Attach(ScaleArea, UiScaleBox, Root, _ => { Root.Width = 600; Root.Height = 960; });
        _rowsEdges = new Controls.ScrollEdges(RowsScroller, RowsFadeTop, RowsFadeBottom, RowsScrollTrack, RowsScrollThumb);

        _hwnd = WindowNative.GetWindowHandle(window);
        var appWindow = AppWindow.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(_hwnd));
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(false, false);
        }
        // Before sizing: the classic frame is what shows as a light border and eats 6 px of the client area.
        WindowChrome.Strip(_hwnd);
        PlaceOnScreen();
        RoundCorners();
        ApplyMaterial();

        // Hidden until its entrance animation runs, or it would flash in place first.
        if (_animateEntrance) ElementCompositionPreview.GetElementVisual(Body).Opacity = 0f;

        // Suppress background navigation if Steam or a game owns the foreground.
        _navigator = new GamepadNavigator(DispatcherQueue, Root, hwnd: _hwnd, readSonyHid: true)
        {
            WaitForNeutral = ViewModel.ShortcutMenuRoot,
            ShortcutMasks = ControllerShortcuts.Slots.Select(ViewModel.GetShortcut).ToArray(),
            Sounds = true,
            // Focus may only land inside what covers the panel while it is open.
            SearchRoot = () => CloseConfirmOverlay.Visibility == Visibility.Visible ? CloseConfirmCard
                : ViewModel.IsSessionPickerOpen ? PickerCard : Root,
            // The tour takes every press while it is up: A next, Left/Right between stops, B leaves it.
            Intercept = action => _closing || (ViewModel.IsSessionMenuBusy
                ? action != ControllerAction.Back : OnTourPress(action)),
            BeforeMove = MoveInList
        };
        // X / Square: close the highlighted window.
        _navigator.OptionRequested += () =>
        {
            if (CloseConfirmOverlay.Visibility != Visibility.Visible && !ViewModel.IsSessionPickerOpen) CloseFocusedWindow();
        };
        _navigator.BackRequested += () =>
        {
            if (CloseConfirmOverlay.Visibility == Visibility.Visible) CancelCloseConfirmation();
            else ViewModel.SessionMenuBack();
        };
        // Y / Triangle: the tour, on demand.
        _navigator.AltRequested += StartTourOnDemand;
        _navigator.TabRequested += StepTab;

        // PreviewKeyDown (tunneling): the ScrollViewer would otherwise handle the arrows as scrolling
        // before they ever bubble up to Root.
        Root.PreviewKeyDown += (_, e) =>
        {
            if (_closing) { e.Handled = true; return; }
            if (ViewModel.IsSessionMenuBusy)
            {
                if (e.Key is Windows.System.VirtualKey.Escape or Windows.System.VirtualKey.Back)
                    ViewModel.SessionMenuBack();
                e.Handled = true;
                return;
            }
            if (ViewModel.IsSessionTourOpen)
            {
                e.Handled = OnTourKey(e.Key);
                return;
            }
            // F1: the tour, like Y on the pad.
            if (e.Key == Windows.System.VirtualKey.F1)
            {
                e.Handled = true;
                StartTourOnDemand();
                return;
            }
            if (CloseConfirmOverlay.Visibility == Visibility.Visible)
            {
                var confirmDirection = e.Key switch
                {
                    Windows.System.VirtualKey.Up => FocusNavigationDirection.Up,
                    Windows.System.VirtualKey.Down => FocusNavigationDirection.Down,
                    Windows.System.VirtualKey.Left => FocusNavigationDirection.Left,
                    Windows.System.VirtualKey.Right => FocusNavigationDirection.Right,
                    _ => FocusNavigationDirection.None
                };
                if (confirmDirection != FocusNavigationDirection.None)
                {
                    e.Handled = true;
                    _navigator.Navigate(confirmDirection);
                    return;
                }
                if (e.Key == Windows.System.VirtualKey.Tab)
                {
                    e.Handled = true;
                    var focused = Root.XamlRoot is { } confirmRoot ? FocusManager.GetFocusedElement(confirmRoot) : null;
                    if (ReferenceEquals(focused, CancelCloseButton)) ConfirmCloseButton.Focus(FocusState.Keyboard);
                    else CancelCloseButton.Focus(FocusState.Keyboard);
                    return;
                }
                if (e.Key is Windows.System.VirtualKey.Escape or Windows.System.VirtualKey.Back)
                {
                    e.Handled = true;
                    CancelCloseConfirmation();
                }
                else if (e.Key == Windows.System.VirtualKey.Delete) e.Handled = true;
                return;
            }
            if (e.Key == Windows.System.VirtualKey.F2 && !e.KeyStatus.WasKeyDown)
            {
                e.Handled = true;
                StepTab(1);
                return;
            }
            // Arrows go through the same navigator as the D-pad (aligned, then the nearest).
            var direction = e.Key switch
            {
                Windows.System.VirtualKey.Up => FocusNavigationDirection.Up,
                Windows.System.VirtualKey.Down => FocusNavigationDirection.Down,
                Windows.System.VirtualKey.Left => FocusNavigationDirection.Left,
                Windows.System.VirtualKey.Right => FocusNavigationDirection.Right,
                _ => FocusNavigationDirection.None
            };
            if (direction != FocusNavigationDirection.None)
            {
                e.Handled = true;
                _navigator.Navigate(direction);
                return;
            }
            // Delete closes the highlighted window (the keyboard's X / Square).
            if (e.Key == Windows.System.VirtualKey.Delete && !ViewModel.IsSessionPickerOpen && CloseFocusedWindow()) { e.Handled = true; return; }
            // The pad's B comes from the navigator's polling; handling GamepadB here too would count it twice.
            if (e.Key is not Windows.System.VirtualKey.Escape) return;
            e.Handled = true;
            ViewModel.SessionMenuBack();
        };
        // The sounds are the pad's (the navigator): mouse clicks stay silent.

        ViewModel.PropertyChanged += OnViewModelChanged;
        ViewModel.SessionPickerRefocus += FocusPickerSelection;
        Ui.ColorValuesChanged += OnColorValuesChanged;
        Root.Loaded += (_, _) => EnterWhenReady();
        TourOverlay.SizeChanged += (_, _) => LayoutTour();
        TourBubble.SizeChanged += (_, _) => LayoutTour();
        RowsScroller.ViewChanged += (_, _) => LayoutTour();
        RowsPanel.SizeChanged += (_, _) => LayoutTour();
        _window.Activated += OnActivated;
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        // XamlRoot is null on the very first activation; GetFocusedElement(null) throws.
        if (!_closing && args.WindowActivationState != WindowActivationState.Deactivated && Root.XamlRoot is not null
            && _navigator.Focused() is null)
        {
            if (CloseConfirmOverlay.Visibility == Visibility.Visible) CancelCloseButton.Focus(FocusState.Keyboard);
            else if (ViewModel.IsSessionPickerOpen) FocusPickerSelection();
            else if (!ViewModel.IsSessionTourOpen) FocusFirst();
        }
    }

    // On a reused host Loaded can precede Activate. Run the entrance and initial
    // focus once, after both the visual tree and the new menu state are ready.
    private void EnterWhenReady()
    {
        if (!_showRequested || _entered || _closing || !Root.IsLoaded || !ViewModel.IsSessionMenuOpen) return;
        _entered = true;
        FocusFirst();
        if (_animateEntrance) PlayEntrance();
        AfterDelay(_animateEntrance ? EntranceDuration : TimeSpan.Zero, ViewModel.OnSessionMenuShown);
    }

    internal void Activate()
    {
        if (_closing) return;
        _showRequested = true;
        _window.Activate();
        if (!_closing && !_window.AppWindow.IsVisible) _window.AppWindow.Show();
        EnterWhenReady();
    }

    internal void Close() => _window.Dismiss(this);

    private void OnCloseTick(Microsoft.UI.Dispatching.DispatcherQueueTimer timer, object args) => Close();

    internal void Detach()
    {
        if (_detached) return;
        _detached = _closing = true;
        _window.Activated -= OnActivated;
        if (_closeTimer is not null)
        {
            _closeTimer.Stop();
            _closeTimer.Tick -= OnCloseTick;
        }
        ViewModel.PropertyChanged -= OnViewModelChanged;
        ViewModel.SessionPickerRefocus -= FocusPickerSelection;
        Ui.ColorValuesChanged -= OnColorValuesChanged;
        if (_tourTimer is not null)
        {
            _tourTimer.Stop();
            _tourTimer.Tick -= OnTourTick;
        }
        _tourAction = null;
        _navigator.Dispose();
        Bindings.StopTracking();
        Dismissed?.Invoke(this);
        Dismissed = null;
    }

    private static bool Animate => Ui.AnimationsEnabled;

    // ── Look: the game shows through, if the user has Windows' transparency effects on ───────

    /// <summary>
    /// Glass when Settings → Personalization → Colors → "Transparency effects" is on; when it is off, or the
    /// battery saver turns it off, solid. Re-applied live when the user flips the setting.
    /// </summary>
    private void ApplyMaterial()
    {
        if (_closing) return;
        var glass = Ui.AdvancedEffectsEnabled;
        try
        {
            _window.SystemBackdrop = glass ? new DesktopAcrylicBackdrop() : null;
        }
        catch (Exception ex)
        {
            glass = false;
            AppLog.Write($"Menu da sessão: vidro: {ex.Message}");
        }
        Backing.Opacity = glass ? 0.88 : 1;
        // The list's edges fade into the panel: the same colour, solid at the edge.
        var room = ((SolidColorBrush)Backing.Background).Color;
        RowsFadeTop.Fill = EdgeFade(room, fromTop: true);
        RowsFadeBottom.Fill = EdgeFade(room, fromTop: false);
    }

    private static LinearGradientBrush EdgeFade(Windows.UI.Color color, bool fromTop)
    {
        var brush = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, fromTop ? 0 : 1), EndPoint = new Windows.Foundation.Point(0, fromTop ? 1 : 0) };
        brush.GradientStops.Add(new GradientStop { Color = color, Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(0, color.R, color.G, color.B), Offset = 1 });
        return brush;
    }

    private void OnColorValuesChanged(UISettings sender, object args) => DispatcherQueue.TryEnqueue(ApplyMaterial);

    private void RoundCorners()
    {
        try
        {
            // Round like the rest of the interface, without the 1 px Windows outline.
            var round = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(_hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
            var none = unchecked((int)0xFFFFFFFE); // DWMWA_COLOR_NONE
            DwmSetWindowAttribute(_hwnd, 34 /* DWMWA_BORDER_COLOR */, ref none, sizeof(int));
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: cantos: {ex.Message}");
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    // ── Animations ───────────────────────────────────────────────────────────────────────────

    private static readonly TimeSpan EntranceDuration = TimeSpan.FromMilliseconds(260);

    /// <summary>The panel slides in from the side it stands on, in one piece.</summary>
    private void PlayEntrance()
    {
        try
        {
            Enter(Body, -40f, 0f, (int)EntranceDuration.TotalMilliseconds, 0);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: animação: {ex.Message}");
            ElementCompositionPreview.GetElementVisual(Body).Opacity = 1f;
        }
    }

    /// <summary>Slides an element in from (<paramref name="fromX"/>, <paramref name="fromY"/>) while it fades in.</summary>
    private static void Enter(UIElement element, float fromX, float fromY, int milliseconds, int delayMilliseconds)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));
        var delay = TimeSpan.FromMilliseconds(delayMilliseconds);

        var slide = compositor.CreateVector3KeyFrameAnimation();
        slide.InsertKeyFrame(0f, new Vector3(fromX, fromY, 0f));
        slide.InsertKeyFrame(1f, Vector3.Zero, ease);
        slide.Duration = TimeSpan.FromMilliseconds(milliseconds);
        slide.DelayTime = delay;
        slide.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        visual.StartAnimation("Translation", slide);

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 0f);
        fade.InsertKeyFrame(1f, 1f, ease);
        fade.Duration = TimeSpan.FromMilliseconds(Math.Max(milliseconds - 40, 120));
        fade.DelayTime = delay;
        fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        visual.StartAnimation("Opacity", fade);
    }

    /// <summary>Fades the menu out and sinks it a little, then closes the window.</summary>
    internal void CloseAnimated()
    {
        if (_closing) return;
        _closing = true;
        _navigator.Stop();
        _tourTimer?.Stop();
        Root.IsHitTestVisible = false;
        if (!Animate) { Close(); return; }
        try
        {
            ElementCompositionPreview.SetIsTranslationEnabled(Root, true);
            var visual = ElementCompositionPreview.GetElementVisual(Root);
            var compositor = visual.Compositor;
            var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0f), new Vector2(1f, 1f));

            var sink = compositor.CreateScalarKeyFrameAnimation();
            sink.InsertKeyFrame(0f, 0f);
            sink.InsertKeyFrame(1f, 22f, ease);
            sink.Duration = TimeSpan.FromMilliseconds(170);
            visual.StartAnimation("Translation.Y", sink);

            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0f, 1f);
            fade.InsertKeyFrame(1f, 0f, ease);
            fade.Duration = TimeSpan.FromMilliseconds(170);
            visual.StartAnimation("Opacity", fade);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: animação: {ex.Message}");
            Close();
            return;
        }
        // A timer, not the animation's completion: the window must go away even if the composition stalls.
        _closeTimer = DispatcherQueue.CreateTimer();
        _closeTimer.Interval = TimeSpan.FromMilliseconds(190);
        _closeTimer.IsRepeating = false;
        _closeTimer.Tick += OnCloseTick;
        _closeTimer.Start();
    }

    /// <summary>The picker fades and rises in over everything.</summary>
    private void PlayPickerEntrance()
    {
        if (!Animate) return;
        try
        {
            ElementCompositionPreview.GetElementVisual(PickerOverlay).Opacity = 0f;
            Enter(PickerOverlay, 0f, 0f, 200, 0);
            ElementCompositionPreview.GetElementVisual(PickerCard).Opacity = 0f;
            Enter(PickerCard, 0f, 22f, 240, 30);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: animação: {ex.Message}");
            ElementCompositionPreview.GetElementVisual(PickerOverlay).Opacity = 1f;
            ElementCompositionPreview.GetElementVisual(PickerCard).Opacity = 1f;
        }
    }

    // ── Guided tour ──────────────────────────────────────────────────────────────────────────

    private const double TourHolePadding = 6;
    private const double TourHoleRadius = 18;
    private const double TourMargin = 16;
    /// <summary>How long Y waits to tell a press of its own from Select + Y, the suggested shortcut that closes this menu.</summary>
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _tourTimer;
    private Action? _tourAction;

    /// <summary>The rows (or the panel) each stop is about.</summary>
    private FrameworkElement[] TourTargets(SessionTourStop stop) => stop switch
    {
        SessionTourStop.BackToGame => [FirstRow],
        SessionTourStop.ControlFs => [ControlFsRow, JoyChromiumRow],
        SessionTourStop.Volume => [VolumeRow],
        SessionTourStop.Display => [ModeRow, HdrRow, AudioRow],
        SessionTourStop.Fps => [FpsRow, FpsOverlayRow],
        SessionTourStop.Windows => [WindowsPanel],
        SessionTourStop.BackToPc => [BackToPcRow],
        SessionTourStop.Exit => [ExitRow],
        _ => []
    };

    /// <summary>Runs <paramref name="action"/> on the UI thread after <paramref name="delay"/>; a newer call replaces a pending one.</summary>
    private void AfterDelay(TimeSpan delay, Action action)
    {
        if (_closing) return;
        if (_tourTimer is null)
        {
            _tourTimer = DispatcherQueue.CreateTimer();
            _tourTimer.IsRepeating = false;
            _tourTimer.Tick += OnTourTick;
        }
        _tourTimer.Stop();
        _tourAction = action;
        _tourTimer.Interval = delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds(1);
        _tourTimer.Start();
    }

    private void OnTourTick(Microsoft.UI.Dispatching.DispatcherQueueTimer timer, object args)
    {
        var action = _tourAction;
        _tourAction = null;
        if (!_closing) action?.Invoke();
    }

    /// <summary>Y or F1: the tour without the invite, unless something else is open over the menu.</summary>
    private void StartTourOnDemand()
    {
        if (_closing || ViewModel.IsSessionTourOpen || ViewModel.IsSessionPickerOpen
            || CloseConfirmOverlay.Visibility == Visibility.Visible) return;
        UiSounds.Play(UiSound.Confirm);
        ViewModel.StartSessionTour(invite: false);
    }

    /// <summary>The pad while the tour is up: A next, Right next (not on the invite), Left back, B leaves; the rest is swallowed.</summary>
    private bool OnTourPress(ControllerAction action)
    {
        if (!ViewModel.IsSessionTourOpen) return false;
        switch (action)
        {
            case ControllerAction.Confirm:
                UiSounds.Play(UiSound.Confirm);
                ViewModel.SessionTourNextCommand.Execute(null);
                break;
            case ControllerAction.Right when !ViewModel.IsSessionTourInvite:
                UiSounds.Play(UiSound.Move);
                ViewModel.SessionTourNextCommand.Execute(null);
                break;
            case ControllerAction.Left:
                if (ViewModel.SessionTourPrevious()) UiSounds.Play(UiSound.Move);
                break;
            case ControllerAction.Back:
                UiSounds.Play(UiSound.Back);
                ViewModel.EndSessionTourCommand.Execute(null);
                break;
        }
        return true;
    }

    /// <summary>The keyboard while the tour is up; Enter and Space go to the focused button of the bubble. True when handled.</summary>
    private bool OnTourKey(Windows.System.VirtualKey key)
    {
        switch (key)
        {
            case Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space:
                return false;
            case Windows.System.VirtualKey.Right when !ViewModel.IsSessionTourInvite:
                ViewModel.SessionTourNextCommand.Execute(null);
                break;
            case Windows.System.VirtualKey.Left:
                ViewModel.SessionTourPrevious();
                break;
            case Windows.System.VirtualKey.Escape or Windows.System.VirtualKey.Back:
                ViewModel.EndSessionTourCommand.Execute(null);
                break;
            case Windows.System.VirtualKey.Tab:
                var focused = Root.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
                (ReferenceEquals(focused, TourPrimaryButton) ? TourSecondaryButton : TourPrimaryButton).Focus(FocusState.Keyboard);
                break;
        }
        // Everything else (Up, Down, Delete...) would reach the menu underneath.
        return true;
    }

    /// <summary>Shows the current stop, or puts the tour away and gives the focus back to the panel.</summary>
    private void ShowTourStop()
    {
        if (!ViewModel.IsSessionTourOpen)
        {
            if (TourOverlay.Visibility == Visibility.Collapsed) return;
            TourOverlay.Visibility = Visibility.Collapsed;
            TourRings.Children.Clear();
            if (!_closing) FocusFirst();
            return;
        }

        var opening = TourOverlay.Visibility == Visibility.Collapsed;
        if (opening) TourOverlay.Visibility = Visibility.Visible;
        TourProgressText.Visibility = ViewModel.IsSessionTourInvite ? Visibility.Collapsed : Visibility.Visible;
        BringTourIntoView();
        LayoutTour();
        TourPrimaryButton.Focus(FocusState.Keyboard);
        if (!Animate) return;
        try
        {
            if (opening)
            {
                ElementCompositionPreview.GetElementVisual(TourOverlay).Opacity = 0f;
                Enter(TourOverlay, 0f, 0f, 200, 0);
            }
            ElementCompositionPreview.GetElementVisual(TourBubble).Opacity = 0f;
            Enter(TourBubble, 0f, 14f, 240, opening ? 60 : 0);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: animação: {ex.Message}");
            ElementCompositionPreview.GetElementVisual(TourOverlay).Opacity = 1f;
            ElementCompositionPreview.GetElementVisual(TourBubble).Opacity = 1f;
        }
    }

    /// <summary>Scrolls the tab so the rows of the stop are in sight.</summary>
    private void BringTourIntoView()
    {
        var rows = TourTargets(ViewModel.SessionTourStop)
            .Where(row => row.Visibility == Visibility.Visible && IsInside(RowsPanel, row))
            .ToList();
        if (rows.Count == 0) return;
        RowsPanel.UpdateLayout();
        double Top(FrameworkElement row) => row.TransformToVisual(RowsPanel).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
        var top = rows.Min(Top) - TourHolePadding;
        var bottom = rows.Max(row => Top(row) + row.ActualHeight) + TourHolePadding;
        var offset = RowsScroller.VerticalOffset;
        var viewport = RowsScroller.ViewportHeight;
        if (top < offset || bottom - top > viewport) offset = top;
        else if (bottom > offset + viewport) offset = bottom - viewport;
        else return;
        RowsScroller.ChangeView(null, Math.Max(offset, 0), null, disableAnimation: true);
    }

    /// <summary>
    /// Cuts a hole in the veil around the rows of the stop (rows next to each other share one), outlines it,
    /// and puts the bubble under or over it. Run again whenever something moves: the panel scrolls, the text changes.
    /// </summary>
    private void LayoutTour()
    {
        if (!ViewModel.IsSessionTourOpen || TourOverlay.Visibility != Visibility.Visible) return;
        var width = TourOverlay.ActualWidth;
        var height = TourOverlay.ActualHeight;
        if (width <= 0 || height <= 0) return;
        try
        {
            var scroller = BoundsInTour(RowsScroller);
            var holes = new List<Windows.Foundation.Rect>();
            foreach (var target in TourTargets(ViewModel.SessionTourStop))
            {
                if (target.Visibility != Visibility.Visible || target.ActualWidth <= 0 || target.ActualHeight <= 0) continue;
                var bounds = BoundsInTour(target);
                // A row half scrolled out of the panel: only the part in sight.
                if (IsInside(RowsPanel, target)) bounds = ClipToBounds(bounds, scroller);
                if (bounds.Height < 8) continue;
                var hole = new Windows.Foundation.Rect(bounds.X - TourHolePadding, bounds.Y - TourHolePadding,
                    bounds.Width + 2 * TourHolePadding, bounds.Height + 2 * TourHolePadding);
                // Holes that touch become one: overlapping holes would cancel out under the even-odd fill.
                if (holes.Count > 0 && hole.Y <= holes[^1].Y + holes[^1].Height + 1)
                {
                    var last = holes[^1];
                    var left = Math.Min(last.X, hole.X);
                    var right = Math.Max(last.X + last.Width, hole.X + hole.Width);
                    holes[^1] = new Windows.Foundation.Rect(left, last.Y, right - left, Math.Max(last.Y + last.Height, hole.Y + hole.Height) - last.Y);
                }
                else holes.Add(hole);
            }

            var veil = new GeometryGroup { FillRule = FillRule.EvenOdd };
            veil.Children.Add(new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, width, height) });
            TourRings.Children.Clear();
            var ringStyle = (Style)Root.Resources["TourRing"];
            foreach (var hole in holes)
            {
                veil.Children.Add(RoundedRectangle(hole, TourHoleRadius));
                var ring = new Border { Style = ringStyle, Width = hole.Width, Height = hole.Height, CornerRadius = new CornerRadius(TourHoleRadius) };
                Canvas.SetLeft(ring, hole.X);
                Canvas.SetTop(ring, hole.Y);
                TourRings.Children.Add(ring);
            }
            TourVeil.Data = veil;
            PlaceTourBubble(holes, width, height);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu da sessão: tour: {ex.Message}");
        }
    }

    /// <summary>Under the rows, over them when there is no room below, and centred for the invite.</summary>
    private void PlaceTourBubble(List<Windows.Foundation.Rect> holes, double width, double height)
    {
        TourBubble.Measure(new Windows.Foundation.Size(TourBubble.Width, double.PositiveInfinity));
        var bubble = TourBubble.DesiredSize.Height;
        var y = (height - bubble) / 2;
        if (holes.Count > 0)
        {
            var above = holes.Min(h => h.Y) - TourMargin - bubble;
            y = holes.Max(h => h.Y + h.Height) + TourMargin;
            // A long list of windows leaves no room on either side: over its end.
            if (y + bubble > height - TourMargin) y = above >= TourMargin ? above : height - bubble - TourMargin;
        }
        Canvas.SetLeft(TourBubble, (width - TourBubble.Width) / 2);
        Canvas.SetTop(TourBubble, y);
    }

    private Windows.Foundation.Rect BoundsInTour(FrameworkElement element) =>
        element.TransformToVisual(TourOverlay).TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));

    private static Windows.Foundation.Rect ClipToBounds(Windows.Foundation.Rect rect, Windows.Foundation.Rect to)
    {
        var left = Math.Max(rect.X, to.X);
        var top = Math.Max(rect.Y, to.Y);
        var right = Math.Min(rect.X + rect.Width, to.X + to.Width);
        var bottom = Math.Min(rect.Y + rect.Height, to.Y + to.Height);
        return new Windows.Foundation.Rect(left, top, Math.Max(right - left, 0), Math.Max(bottom - top, 0));
    }

    /// <summary>A rectangle with round corners as a path: RectangleGeometry has no corner radius.</summary>
    private static PathGeometry RoundedRectangle(Windows.Foundation.Rect rect, double radius)
    {
        radius = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2);
        var corner = new Windows.Foundation.Size(radius, radius);
        double left = rect.X, top = rect.Y, right = rect.X + rect.Width, bottom = rect.Y + rect.Height;
        var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(left + radius, top), IsClosed = true };
        void Line(double x, double y) => figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(x, y) });
        void Arc(double x, double y) => figure.Segments.Add(new ArcSegment { Point = new Windows.Foundation.Point(x, y), Size = corner, SweepDirection = SweepDirection.Clockwise });
        Line(right - radius, top);
        Arc(right, top + radius);
        Line(right, bottom - radius);
        Arc(right - radius, bottom);
        Line(left + radius, bottom);
        Arc(left, bottom - radius);
        Line(left, top + radius);
        Arc(left + radius, top);
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    // ── The list ─────────────────────────────────────────────────────────────────────────────

    /// <summary>What the focus walks through: the rows of the tab, then the way out under them.</summary>
    private List<Control> Rows()
    {
        var panel = ViewModel.IsWindowsTab ? WindowsPanel : ViewModel.IsToolsTab ? ToolsPanel : QuickPanel;
        var rows = panel.Children.OfType<Control>().Where(row => row != SwitcherList).ToList();
        if (ViewModel.IsWindowsTab)
            for (var i = 0; i < ViewModel.SwitcherWindows.Count; i++)
                if (SwitcherList.ContainerFromIndex(i) is { } container && FocusManager.FindFirstFocusableElement(container) is Control row)
                    rows.Add(row);
        rows.Add(BackToPcRow);
        return rows.Where(row => row.Visibility == Visibility.Visible && row.IsEnabled).ToList();
    }

    private void FocusFirst()
    {
        RowsPanel.UpdateLayout();
        Rows()[0].Focus(FocusState.Keyboard);
    }

    /// <summary>
    /// Up and down go row by row, through what is scrolled out of sight too; left and right only mean something on the
    /// volume. False leaves the press to the navigator (a picker, or a focus that isn't lit yet).
    /// </summary>
    private bool MoveInList(FocusNavigationDirection direction)
    {
        if (CloseConfirmOverlay.Visibility == Visibility.Visible || ViewModel.IsSessionPickerOpen) return false;
        var rows = Rows();
        var index = _navigator.Focused() is { FocusState: FocusState.Keyboard } focused ? rows.IndexOf(focused) : -1;
        if (index < 0) return false;
        if (direction is FocusNavigationDirection.Left or FocusNavigationDirection.Right)
        {
            if (rows[index] != VolumeRow) return true;
            ViewModel.ChangeVolume(direction == FocusNavigationDirection.Left ? -1 : 1);
        }
        else
        {
            index += direction == FocusNavigationDirection.Up ? -1 : 1;
            if (index < 0 || index >= rows.Count) return true;
            rows[index].Focus(FocusState.Keyboard);
            // Clear of the faded edges.
            rows[index].StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
        }
        UiSounds.Play(UiSound.Move);
        return true;
    }

    private void StepTab(int step)
    {
        if (CloseConfirmOverlay.Visibility != Visibility.Visible && ViewModel.StepSessionTab(step)) UiSounds.Play(UiSound.Tab);
    }

    private static bool IsInside(DependencyObject ancestor, DependencyObject? node)
    {
        for (; node is not null; node = VisualTreeHelper.GetParent(node))
            if (ReferenceEquals(node, ancestor)) return true;
        return false;
    }

    /// <summary>X / Delete on a window: ask it to close. False when the focus is not on one.</summary>
    private bool CloseFocusedWindow()
    {
        if (Root.XamlRoot is not { } root) return false;
        if (FocusManager.GetFocusedElement(root) is not FrameworkElement { DataContext: SwitchWindowItem item }) return false;
        var index = ViewModel.SwitcherWindows.IndexOf(item);
        ShowCloseConfirmation(item, index);
        return true;
    }

    private void ShowCloseConfirmation(SwitchWindowItem item, int index)
    {
        if (CloseConfirmOverlay.Visibility == Visibility.Visible) return;
        _pendingCloseItem = item;
        _pendingCloseIndex = index;
        CloseConfirmProcessText.Text = item.ProcessName;
        CloseConfirmProcessText.Visibility = item.ProcessName.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CloseConfirmTitleText.Text = item.Title;
        CloseConfirmIcon.Source = item.Icon;
        CloseConfirmGlyph.Visibility = item.HasNoIcon ? Visibility.Visible : Visibility.Collapsed;
        CloseConfirmOverlay.Visibility = Visibility.Visible;
        CancelCloseButton.Focus(FocusState.Keyboard);
    }

    private void CancelCloseConfirmation()
    {
        var item = _pendingCloseItem;
        var index = _pendingCloseIndex;
        _pendingCloseItem = null;
        CloseConfirmOverlay.Visibility = Visibility.Collapsed;
        FocusSwitcherCard(item, index);
    }

    private async void ConfirmCloseClick(object sender, RoutedEventArgs e)
    {
        var item = _pendingCloseItem;
        var index = _pendingCloseIndex;
        _pendingCloseItem = null;
        CloseConfirmOverlay.Visibility = Visibility.Collapsed;
        FocusSwitcherCard(item, index);
        if (item is not null) await CloseAndRefocusAsync(item, index);
    }

    private void CancelCloseClick(object sender, RoutedEventArgs e) => CancelCloseConfirmation();

    /// <summary>Keep focus on the target while the close request is pending, then move to a neighbor if it closes.</summary>
    private async Task CloseAndRefocusAsync(SwitchWindowItem item, int index)
    {
        await ViewModel.CloseSwitcherWindowAsync(item);
        FocusSwitcherCard(item, index);
    }

    /// <summary>Focus the requested card if it remains; otherwise the card now occupying its old position.</summary>
    private void FocusSwitcherCard(SwitchWindowItem? item, int oldIndex)
    {
        if (_closing || ViewModel.IsSessionTourOpen || ViewModel.IsSessionPickerOpen
            || CloseConfirmOverlay.Visibility == Visibility.Visible) return;
        var target = item is not null && ViewModel.SwitcherWindows.Contains(item)
            ? item
            : ViewModel.SwitcherWindows.Count == 0 ? null
            : ViewModel.SwitcherWindows[Math.Clamp(oldIndex, 0, ViewModel.SwitcherWindows.Count - 1)];
        if (target is null)
        {
            FocusFirst();
            return;
        }

        var next = ViewModel.SwitcherWindows.IndexOf(target);
        SwitcherList.UpdateLayout();
        if (SwitcherList.ContainerFromIndex(next) is { } container
            && FocusManager.FindFirstFocusableElement(container) is Control card
            && ReferenceEquals(card.DataContext, target))
        {
            card.Focus(FocusState.Keyboard);
            return;
        }

        FocusFirst();
    }

    /// <summary>Windows won't hand a background process the foreground; this forces it (PlayStation pads need it).</summary>
    internal void BringToFront()
    {
        if (_closing) return;
        _navigator.Start();
        if (!NativeWindows.ForceForeground(_hwnd)) AppLog.Write("Menu da sessão: não conseguiu vir para frente");
        FocusFirst();
    }

    internal void PauseForDisplayPrompt()
    {
        _navigator.Stop();
        _window.AppWindow.Hide();
    }

    internal void ResumeAfterDisplayPrompt()
    {
        if (_closing) return;
        Activate();
        BringToFront();
    }

    internal void UpdateBounds(ScreenRect bounds)
    {
        if (_closing) return;
        _target = bounds;
        PlaceOnScreen();
    }

    private void PlaceOnScreen()
    {
        // Without a verified screen the panel is centred on the primary one.
        var bounds = _target is null ? null : SessionMenuTarget.PanelBounds(_target);
        var appWindow = _window.AppWindow;
        if (bounds is null || appWindow.Position.X != bounds.X || appWindow.Position.Y != bounds.Y
            || appWindow.Size.Width != bounds.Width || appWindow.Size.Height != bounds.Height)
            WindowPlacement.FillScreen(appWindow, bounds);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            // A desktop menu must not survive the start of a session, or vice versa.
            case nameof(MainViewModel.IsConsoleActive) when ViewModel.IsConsoleActive == ViewModel.IsSessionMenuPreview:
                Close();
                break;
            case nameof(MainViewModel.SessionMenuTab):
                RowsScroller.ChangeView(null, 0, null, true);
                _rowsEdges.Snap();
                RefocusList();
                break;
            // The windows arrived, or were read again: the row that had the focus is gone.
            case nameof(MainViewModel.SwitcherIsEmpty) when ViewModel.IsWindowsTab:
                RefocusList();
                break;
            case nameof(MainViewModel.SessionTourIndex):
                ShowTourStop();
                break;
            case nameof(MainViewModel.IsSessionPickerOpen):
                // Read the focus now: by the time the queued work runs, the picker already took it.
                if (ViewModel.IsSessionPickerOpen && Root.XamlRoot is { } xamlRoot)
                    _pickerOpener = FocusManager.GetFocusedElement(xamlRoot) as Control;
                DispatcherQueue.TryEnqueue(() =>
                {
                    if (_closing || ViewModel.IsSessionTourOpen || CloseConfirmOverlay.Visibility == Visibility.Visible) return;
                    if (ViewModel.IsSessionPickerOpen) { PlayPickerEntrance(); FocusPickerSelection(); }
                    else
                    {
                        if (_pickerOpener?.Focus(FocusState.Keyboard) != true) FocusFirst();
                        _pickerOpener = null;
                    }
                });
                break;
        }
    }

    private void RefocusList() => DispatcherQueue.TryEnqueue(() =>
    {
        if (_closing || !ViewModel.IsSessionMenuOpen || ViewModel.IsSessionTourOpen || ViewModel.IsSessionPickerOpen
            || CloseConfirmOverlay.Visibility == Visibility.Visible) return;
        // Closing a window already moved the focus to the one next to it.
        if (ViewModel.IsWindowsTab && _navigator.Focused()?.DataContext is SwitchWindowItem) return;
        FocusFirst();
    });

    private void FocusPickerSelection()
    {
        var index = ViewModel.SessionPickerFocusIndex >= 0
            ? ViewModel.SessionPickerFocusIndex
            : Math.Max(ViewModel.SessionPickerOptions.ToList().FindIndex(o => o.IsSelected), 0);
        if (TryFocusPickerRow(index)) return;
        void OnLayout(object? s, object e)
        {
            PickerList.LayoutUpdated -= OnLayout;
            TryFocusPickerRow(index);
        }
        PickerList.LayoutUpdated += OnLayout;
    }

    private bool TryFocusPickerRow(int index)
    {
        if (_closing || !ViewModel.IsSessionPickerOpen || ViewModel.IsSessionTourOpen
            || CloseConfirmOverlay.Visibility == Visibility.Visible || PickerList.ContainerFromIndex(index) is not { } container) return false;
        return (FocusManager.FindFirstFocusableElement(container) as Control)?.Focus(FocusState.Keyboard) == true;
    }
}
