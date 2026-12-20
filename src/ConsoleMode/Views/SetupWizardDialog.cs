using ConsoleMode.Models;
using ConsoleMode.Services;
using ConsoleMode.Services.Tv;
using ConsoleMode.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.Views;

public sealed record SetupSelection(string MonitorId, DisplayModeOption Mode, ComboOption Launch, bool HideOthers, TvControlConfig Tv);

/// <summary>A draft until Finish: no display roles or saved settings change while navigating.</summary>
public sealed class SetupWizardDialog : ContentDialog
{
    private readonly IReadOnlyList<MonitorRowViewModel> _monitors;
    private readonly IReadOnlyList<ComboOption> _launchers;
    private readonly Func<TvControlConfig, CancellationToken, Task> _test;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly StackPanel _body = new() { Spacing = 16, MinWidth = 340, MaxWidth = 580 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
    private readonly TvControlConfig _tv;
    private readonly string _originalProvider;
    private MonitorRowViewModel? _monitor;
    private DisplayModeOption? _mode;
    private ComboOption _launch;
    private bool _controlTv;
    private bool _hideOthers;
    private bool _busy;
    private int _page;
    private ComboBox? _tvList;
    private List<SamsungDiscoveredTv> _found = [];

    public SetupSelection? Selection { get; private set; }

    public SetupWizardDialog(IReadOnlyList<MonitorRowViewModel> monitors, MonitorRowViewModel? focus,
        IReadOnlyList<ComboOption> launchers, ComboOption? launch, TvControlConfig tv, bool hideOthers,
        Func<TvControlConfig, CancellationToken, Task> test, bool preferSamsung)
    {
        _monitors = monitors;
        _launchers = launchers;
        _test = test;
        _tv = tv;
        _originalProvider = tv.Provider;
        // Prefer a unique Samsung on initial setup; retain an explicit saved choice on repeat runs.
        var samsungs = monitors.Where(m => m.Monitor.ShortId.StartsWith("SAM", StringComparison.OrdinalIgnoreCase)).ToList();
        _monitor = preferSamsung && tv.Provider == TvControlConfig.None && samsungs.Count == 1 ? samsungs[0] : focus;
        _mode = _monitor?.SelectedMode;
        _launch = launch ?? launchers[0];
        _hideOthers = hideOthers;
        _controlTv = SetupWizard.SuggestSamsung(tv.Provider, preferSamsung, samsungs.Count > 0);
        if (_controlTv) TvWakeAddresses.Switch(_tv, TvControlConfig.Samsung);
        Title = T("SetupTitle");
        CloseButtonText = T("Back");
        SecondaryButtonText = T("SetupSkip");
        DefaultButton = ContentDialogButton.Primary;
        RequestedTheme = ElementTheme.Dark;
        Content = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 500 };
        PrimaryButtonClick += Next;
        // Close means cancel; Skip is explicit and persists only completion, without applying the draft.
        CloseButtonClick += (_, e) => e.Cancel = TryGoBack();
        Closing += (_, _) => _lifetime.Cancel();
        Closed += (_, _) => _lifetime.Dispose();
        Opened += async (_, _) => { if (_controlTv) await FindAsync(); };
        Render();
    }

    internal bool TryGoBack()
    {
        if (_page == 0 || _busy) return false;
        _page--;
        Render();
        return true;
    }

    private static string T(string key, params object?[] args) => LocalizationService.Get(key, args);
    private static TextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    private void Render()
    {
        _body.Children.Clear();
        _body.Children.Add(Text(T("SessionTourProgress", _page + 1, 3)));
        PrimaryButtonText = T(_page == 2 ? "SetupFinish" : "Next");
        CloseButtonText = T(_page == 0 ? "SetupCancel" : "Back");
        _status.Text = "";
        if (_page == 0) RenderTv();
        else if (_page == 1) RenderDisplay();
        else RenderFinish();
        _body.Children.Add(_status);
        SetBusy(false);
    }

    private void RenderTv()
    {
        _body.Children.Add(Text(T("SetupTvBody")));
        var enabled = new CheckBox { Content = T("SetupControlTv"), IsChecked = _controlTv };
        var find = new Button { Content = T("TvSamsungDiscoveryFind"), IsEnabled = _controlTv };
        _tvList = new ComboBox { Header = T("SetupTvChoice"), ItemsSource = _found, DisplayMemberPath = "Label",
            HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = _controlTv };
        _tvList.SelectedItem = SamsungDiscovery.ChooseAutomatic(_found, _tv.SamsungHost, _tv.MacAddress, _tv.SamsungDeviceId);
        _tvList.SelectionChanged += (_, _) =>
        {
            if (!_controlTv || _tvList.SelectedItem is not SamsungDiscoveredTv picked) return;
            _tv.SamsungHost = picked.Host; _tv.MacAddress = picked.MacAddress; _tv.SamsungDeviceId = picked.DeviceId;
        };
        enabled.Checked += async (_, _) =>
        {
            _controlTv = true;
            TvWakeAddresses.Switch(_tv, TvControlConfig.Samsung);
            find.IsEnabled = _tvList.IsEnabled = true;
            if (_found.Count == 0) await FindAsync();
        };
        enabled.Unchecked += (_, _) =>
        {
            _controlTv = false;
            find.IsEnabled = _tvList.IsEnabled = false;
            _status.Text = "";
        };
        find.Click += async (_, _) => await FindAsync();
        _body.Children.Add(enabled); _body.Children.Add(find); _body.Children.Add(_tvList);
        if (_tv.SamsungHost.Length > 0) _body.Children.Add(Text(T("SetupSavedTv", _tv.SamsungHost)));
    }

    private async Task FindAsync()
    {
        if (_busy || !_controlTv || _lifetime.IsCancellationRequested) return;
        SetBusy(true);
        _status.Text = T("TvSamsungDiscoverySearching");
        try
        {
            var found = await SamsungDiscovery.FindAsync(ConsoleMode.Native.NetworkNeighbor.ReadMac, _lifetime.Token);
            if (_lifetime.IsCancellationRequested || !_controlTv) return;
            _found = found.ToList();
            if (_tvList is not null)
            {
                _tvList.ItemsSource = _found;
                _tvList.SelectedItem = SamsungDiscovery.ChooseAutomatic(_found, _tv.SamsungHost, _tv.MacAddress, _tv.SamsungDeviceId);
            }
            _status.Text = T(found.Count == 0 ? "TvSamsungDiscoveryNotFound" : "TvSamsungDiscoveryChoose");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!_lifetime.IsCancellationRequested) _status.Text = T("TvTestFailure", ex.Message); }
        finally { if (!_lifetime.IsCancellationRequested) SetBusy(false); }
    }

    private void RenderDisplay()
    {
        _body.Children.Add(Text(T("SetupDisplayBody")));
        var screen = new ComboBox { Header = T("GameScreenSection"), ItemsSource = _monitors, DisplayMemberPath = "Title",
            SelectedItem = _monitor, HorizontalAlignment = HorizontalAlignment.Stretch };
        var mode = new ComboBox { Header = T("ResolutionRefreshCard"), ItemsSource = _monitor?.Modes, DisplayMemberPath = "Text",
            SelectedItem = _mode, HorizontalAlignment = HorizontalAlignment.Stretch };
        screen.SelectionChanged += (_, _) =>
        {
            _monitor = screen.SelectedItem as MonitorRowViewModel;
            _mode = _monitor?.SelectedMode;
            mode.ItemsSource = _monitor?.Modes; mode.SelectedItem = _mode;
        };
        mode.SelectionChanged += (_, _) => _mode = mode.SelectedItem as DisplayModeOption;
        _body.Children.Add(screen); _body.Children.Add(mode);
        _body.Children.Add(Text(T("SetupHdmiHint")));
    }

    private void RenderFinish()
    {
        _body.Children.Add(Text(T("SetupFinishBody")));
        var launch = new ComboBox { Header = T("LaunchCard"), ItemsSource = _launchers, DisplayMemberPath = "Text",
            SelectedItem = _launch, HorizontalAlignment = HorizontalAlignment.Stretch };
        launch.SelectionChanged += (_, _) => { if (launch.SelectedItem is ComboOption selected) _launch = selected; };
        var hide = new CheckBox { Content = T("HideOtherScreensCard"), IsChecked = _hideOthers };
        hide.Checked += (_, _) => _hideOthers = true;
        hide.Unchecked += (_, _) => _hideOthers = false;
        var test = new Button { Content = T("TvTestCard"), IsEnabled = _controlTv };
        test.Click += async (_, _) =>
        {
            if (_busy || _monitor is null) return;
            SetBusy(true); test.IsEnabled = false;
            _tv.SamsungMonitorId = _monitor.Monitor.StableId;
            _status.Text = T("SetupPairing");
            try
            {
                await _test(_tv, _lifetime.Token);
                if (!_lifetime.IsCancellationRequested) _status.Text = _tv.SamsungDetectedInput is int input
                    ? T("TvSamsungInputConfirmed", input) : T("TvSamsungWakeSent");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!_lifetime.IsCancellationRequested) _status.Text = T("TvTestFailure", ex.Message); }
            finally { if (!_lifetime.IsCancellationRequested) { SetBusy(false); test.IsEnabled = true; } }
        };
        _body.Children.Add(launch); _body.Children.Add(hide); _body.Children.Add(test);
        _body.Children.Add(Text(T("SetupReturnHint")));
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        IsPrimaryButtonEnabled = !busy;
        IsSecondaryButtonEnabled = !busy;
        CloseButtonText = T(busy || _page == 0 ? "SetupCancel" : "Back");
        // Cancel remains available while discovery or pairing waits on the TV.
    }

    private void Next(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        if (_busy) return;
        if (_page == 0 && _controlTv && (SamsungDiscovery.NormalizeMac(_tv.MacAddress).Length == 0 || _tv.SamsungHost.Length == 0))
        { _status.Text = T("SetupChooseTv"); return; }
        if (_page >= 1 && (_monitor is null || _mode is null))
        { _status.Text = T("ChooseGameScreen"); return; }
        if (_page < 2) { _page++; Render(); return; }
        TvWakeAddresses.Switch(_tv, SetupWizard.TvProvider(_originalProvider, _controlTv));
        Selection = new(_monitor!.Monitor.StableId, _mode!, _launch, _hideOthers, _tv);
        args.Cancel = false;
    }
}
