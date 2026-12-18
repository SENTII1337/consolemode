using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using Microsoft.UI.Dispatching;
using Windows.ApplicationModel.DataTransfer;

namespace ConsoleMode.ViewModels;

// "Test controller": live raw readings so a user whose pad is detected but silent can tell us
// exactly what Windows delivers (which source, which button indexes, or an exception).
public partial class MainViewModel
{
    private DispatcherQueueTimer? _controllerTestTimer;
    private ControllerInput.DiagnosticReader? _diagnosticReader;
    private long _lastInput;

    [ObservableProperty] private bool _isControllerTestOpen;
    [ObservableProperty] private string _controllerDevicesText = "";
    [ObservableProperty] private string _controllerSampleText = "";
    [ObservableProperty] private string _controllerActiveText = "";
    [ObservableProperty] private string _controllerShortcutStatus = "";

    [RelayCommand]
    private void OpenControllerTest()
    {
        IsPickerOpen = false;
        IsRolePanelOpen = false;
        IsControllerTestOpen = true;
    }

    [RelayCommand]
    private void CloseControllerTest() => IsControllerTestOpen = false;

    private bool _controllerTestReading;

    private void UpdateControllerTest()
    {
        if (Activity.Diagnostics == _controllerTestReading) return;
        if (!Activity.Diagnostics)
        {
            ShortcutDiagnostics.Testing = false;
            _controllerTestTimer?.Stop();
            _diagnosticReader = null;
            _controllerTestReading = false;
            HidHomeButtonReader.ReleaseDiagnostics();
            SonyHidReader.Release();
            return;
        }
        ShortcutDiagnostics.Testing = true;
        _controllerTestReading = true;
        _diagnosticReader = new();
        _lastInput = 0;
        ControllerActiveText = LocalizationService.Get("ControllerInputIdle");
        ControllerShortcutStatus = DiagnosticShortcutStatus();
        HidHomeButtonReader.AcquireDiagnostics();
        SonyHidReader.Acquire();
        _ = RefreshBatteryAsync();
        ControllerDevicesText = DescribeControllerTestDevices();
        ControllerSampleText = "";
        _controllerTestTicks = 0;
        _controllerTestTimer ??= _dispatcher.CreateTimer();
        _controllerTestTimer.Interval = TimeSpan.FromMilliseconds(50);
        _controllerTestTimer.Tick -= OnControllerTestTick;
        _controllerTestTimer.Tick += OnControllerTestTick;
        _controllerTestTimer.Start();
    }

    /// <summary>The device list and the battery of each source.</summary>
    private static string DescribeControllerTestDevices() =>
        ControllerInput.DescribeDevices(localized: true) + Environment.NewLine + ControllerBatteryMonitor.DescribeSources();

    private string DiagnosticShortcutStatus()
    {
        var status = _shortcutIssues.Length == 0 ? LocalizationService.Get("ControllerShortcutsOk")
            : string.Join(Environment.NewLine, _shortcutIssues.Select(issue => issue.Conflict is { } other
                ? LocalizationService.Get("ControllerShortcutConflict", ShortcutName(issue.Slot), ShortcutName(other))
                : LocalizationService.Get("ControllerShortcutInvalid", ShortcutName(issue.Slot))));
        return $"{LocalizationService.Get("ControllerTestPaused")}  {status}  {MenuHoldText}";
    }

    /// <summary>The live sample, with what the pads' HID collections declare and the usages pressed right now.</summary>
    private string SampleControllerTest()
    {
        if (_diagnosticReader is null) return "";
        var sample = _diagnosticReader.Read(out var active);
        foreach (var (path, report) in SonyHidReader.ReadReports())
        {
            var source = ShortcutDiagnostics.Source(path);
            if (report.Buttons != 0 && active.Length == 0) active = source;
            sample += $"{Environment.NewLine}Sony {source} · 0x{report.Id:X2} · {report.Bytes}/{report.Descriptor} B · "
                + (report.Valid ? ShortcutDiagnostics.Bits(report.Buttons, true) + " · "
                    + _diagnosticReader.Shortcuts.Describe(path, report.Buttons, true)
                    : LocalizationService.Get("ControllerReportInvalid"));
        }
        _diagnosticReader.Shortcuts.EndSample();
        if (active.Length > 0)
        {
            _lastInput = Environment.TickCount64;
            ControllerActiveText = LocalizationService.Get("ControllerInputActive", active);
        }
        else if (Environment.TickCount64 - _lastInput >= 1000)
            ControllerActiveText = LocalizationService.Get("ControllerInputIdle");
        var hid = HidHomeButtonReader.Describe();
        return hid.Length == 0 ? sample : sample + Environment.NewLine + hid;
    }

    partial void OnIsControllerTestOpenChanged(bool value) => UpdateControllerTest();

    private int _controllerTestTicks;

    private void OnControllerTestTick(DispatcherQueueTimer sender, object args)
    {
        if (!_controllerTestReading) return;
        ControllerSampleText = SampleControllerTest();
        // The device list changes rarely; refresh it about once a second.
        if (++_controllerTestTicks % 20 == 0) ControllerDevicesText = DescribeControllerTestDevices();
    }

    [RelayCommand]
    private void CopyControllerDiagnostics()
    {
        var text = new StringBuilder()
            .AppendLine($"Console Mode {UpdateService.CurrentVersion} · {Environment.OSVersion.Version}")
            .AppendLine(ControllerActiveText)
            .AppendLine(ControllerShortcutStatus)
            .AppendLine(LocalizationService.Get("ControllerDevicesHeading"))
            .AppendLine(ControllerDevicesText)
            .AppendLine(LocalizationService.Get("ControllerSampleHeading"))
            .AppendLine(ControllerSampleText)
            .ToString();
        try
        {
            var package = new DataPackage();
            package.SetText(DiagnosticsReport.Redact(text));
            Clipboard.SetContent(package);
            SetStatus(LocalizationService.Get("DiagnosticsCopied"), Microsoft.UI.Xaml.Controls.InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Diagnóstico: {ex.Message}");
        }
    }
}
