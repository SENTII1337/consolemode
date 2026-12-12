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

    [ObservableProperty] private bool _isControllerTestOpen;
    [ObservableProperty] private string _controllerDevicesText = "";
    [ObservableProperty] private string _controllerSampleText = "";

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
            _controllerTestTimer?.Stop();
            _controllerTestReading = false;
            HidHomeButtonReader.ReleaseDiagnostics();
            return;
        }
        _controllerTestReading = true;
        HidHomeButtonReader.AcquireDiagnostics();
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
        ControllerInput.DescribeDevices() + Environment.NewLine + ControllerBatteryMonitor.DescribeSources();

    /// <summary>The live sample, with what the pads' HID collections declare and the usages pressed right now.</summary>
    private static string SampleControllerTest()
    {
        var sample = ControllerInput.SampleDiagnostics();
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
            .AppendLine("Dispositivos:")
            .AppendLine(ControllerDevicesText)
            .AppendLine("Amostra:")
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
