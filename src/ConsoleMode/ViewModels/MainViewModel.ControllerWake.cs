using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private WakeReport? _wakeReport;
    private Task? _wakeRefresh;
    private int _wakeRevision;
    private int _readWakeRevision = -1;
    private bool _changingWake;
    private bool WakeSettingsVisible => IsMainWindowActive && IsSystemTab && SystemCategory == 2 && !IsConsoleTourOpen;

    [ObservableProperty] private string _controllerWakeStatus = "";
    [ObservableProperty] private string _controllerWakeValue = "";
    [ObservableProperty] private bool _canEnableControllerWake = true;

    private Task RefreshControllerWakeAsync() => _wakeRefresh is { IsCompleted: false }
        ? _wakeRefresh : _wakeRefresh = ReadControllerWakeAsync();

    // WM_DEVICECHANGE can fire several times per adapter. Don't start a shell at app startup.
    internal async void InvalidateControllerWake()
    {
        var revision = ++_wakeRevision;
        if (!WakeSettingsVisible || _changingWake) return;
        await Task.Delay(750);
        if (revision == _wakeRevision) RefreshWakeIfNeeded();
    }

    private void RefreshWakeIfNeeded()
    {
        if (WakeSettingsVisible && !_changingWake && _readWakeRevision != _wakeRevision)
            _ = RefreshControllerWakeAsync();
    }

    private async Task ReadControllerWakeAsync()
    {
        CanEnableControllerWake = false;
        ControllerWakeValue = ControllerWakeStatus = LocalizationService.Get("ControllerWakeChecking");
        do
        {
            _readWakeRevision = _wakeRevision;
            _wakeReport = await Task.Run(ControllerWakeService.ReadAsync);
        } while (_readWakeRevision != _wakeRevision && WakeSettingsVisible);
        CanEnableControllerWake = !_changingWake;
        RefreshControllerWakeText();
    }

    private void RefreshControllerWakeText()
    {
        if (_wakeReport is not { } report) return;
        var ready = report.Devices.Where(d => d.Armed).ToList();
        var off = report.Devices.Where(d => !d.Armed).ToList();
        ControllerWakeStatus = report.State switch
        {
            WakeState.Armed => LocalizationService.Get("ControllerWakeReady", Names(ready)),
            WakeState.Available => (ready.Count == 0 ? "" : LocalizationService.Get("ControllerWakeReady", Names(ready)) + " ")
                + LocalizationService.Get("ControllerWakeOff", Names(off)),
            WakeState.RadioUnavailable => LocalizationService.Get("ControllerWakeRadio", report.Radio ?? ""),
            WakeState.ControllerUnavailable => LocalizationService.Get("ControllerWakeWired"),
            WakeState.EmptyList => LocalizationService.Get("ControllerWakeEmpty"),
            WakeState.Filtered => LocalizationService.Get("ControllerWakeNone"),
            WakeState.Unmatched => LocalizationService.Get("ControllerWakeUnmatched"),
            WakeState.AccessDenied => LocalizationService.Get("ControllerWakeAccess"),
            WakeState.Timeout => LocalizationService.Get("ControllerWakeTimeout"),
            _ => LocalizationService.Get("ControllerWakeUnknown")
        };
        ControllerWakeValue = LocalizationService.Get(report.State switch
        {
            WakeState.Armed => "ToggleOn",
            WakeState.Available => "ControllerWakeButton",
            _ => "ControllerWakeUnavailable"
        });
    }

    private static string Names(IEnumerable<WakeDevice> devices) =>
        string.Join(", ", devices.Select(d => d.Name).Distinct(StringComparer.CurrentCultureIgnoreCase).Take(3));

    private async Task<WakeDevice?> SelectWakeDeviceAsync(List<WakeDevice> choices)
    {
        if (App.MainWindowInstance?.Content?.XamlRoot is not { } root) return null;
        var list = new StackPanel { Spacing = 8 };
        var dialog = new ContentDialog
        {
            Title = LocalizationService.Get("ControllerWakeCard"), XamlRoot = root,
            PrimaryButtonText = LocalizationService.Get("ControllerWakeButton"),
            CloseButtonText = LocalizationService.Get("Back"), DefaultButton = ContentDialogButton.Close,
            IsPrimaryButtonEnabled = choices.Count == 1, RequestedTheme = ElementTheme.Dark,
            Content = new ScrollViewer { MaxHeight = 340, Content = list }
        };
        list.Children.Add(new TextBlock { Text = LocalizationService.Get("ControllerWakeDescription"), TextWrapping = TextWrapping.Wrap });
        WakeDevice? selection = null;
        foreach (var device in choices)
        {
            var label = choices.Count(d => d.Name.Equals(device.Name, StringComparison.OrdinalIgnoreCase)) > 1
                ? $"{device.Name}\n{ControllerWake.DeviceId(device.InstanceName)}" : device.Name;
            var button = new RadioButton { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap } };
            button.Checked += (_, _) => { selection = device; dialog.IsPrimaryButtonEnabled = true; };
            list.Children.Add(button);
            if (choices.Count == 1) button.IsChecked = true;
        }
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary ? selection : null;
    }

    [RelayCommand]
    private async Task EnableControllerWakeAsync()
    {
        if (!CanEnableControllerWake || _changingWake || ActiveDialog is not null) return;
        _changingWake = true;
        try
        {
            await RefreshControllerWakeAsync();
            var off = _wakeReport?.Devices.Where(d => !d.Armed).ToList();
            if (off is not { Count: > 0 })
            {
                SetStatus(ControllerWakeStatus, _wakeReport?.State == WakeState.Armed ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
                return;
            }

            var revision = _wakeRevision;
            var selected = await SelectWakeDeviceAsync(off);
            if (selected is null) return;
            if (revision != _wakeRevision)
            {
                await RefreshControllerWakeAsync();
                if (_wakeReport?.Devices.Contains(selected) != true)
                {
                    SetStatus(ControllerWakeStatus, InfoBarSeverity.Warning);
                    return;
                }
            }
            var result = await Task.Run(() => ControllerWakeService.Enable(selected));
            await RefreshControllerWakeAsync();
            if (result == ControllerWakeService.EnableResult.Done
                && ControllerWake.StillOff([selected], _wakeReport?.Devices).Count != 0)
            {
                SetStatus(ControllerWakeStatus, InfoBarSeverity.Warning);
                return;
            }

            var message = result switch
            {
                ControllerWakeService.EnableResult.Done => "ControllerWakeEnabled",
                ControllerWakeService.EnableResult.Canceled => "ControllerWakeCanceled",
                ControllerWakeService.EnableResult.NotFound => "ControllerWakeGone",
                _ => "ControllerWakeFailed"
            };
            SetStatus(LocalizationService.Get(message), result == ControllerWakeService.EnableResult.Done
                ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Acordar pelo controle: operação interrompida ({ex.GetType().Name})");
            SetStatus(LocalizationService.Get("ControllerWakeFailed"), InfoBarSeverity.Error);
        }
        finally
        {
            _changingWake = false;
            CanEnableControllerWake = true;
            RefreshWakeIfNeeded();
        }
    }
}
