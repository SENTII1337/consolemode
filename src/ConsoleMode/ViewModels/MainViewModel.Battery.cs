using CommunityToolkit.Mvvm.ComponentModel;
using ConsoleMode.Services;
using Microsoft.UI.Dispatching;

namespace ConsoleMode.ViewModels;

// Controller battery (issue #70): the emptiest pad's level in the session menu header and in the
// console interface's top bar, and a corner notice during a session when a pad runs low.
public partial class MainViewModel
{
    private DispatcherQueueTimer? _batteryTimer;
    private readonly Dictionary<string, LowBatteryAlarm> _batteryAlarms = new(StringComparer.OrdinalIgnoreCase);
    private bool _batteryReading;
    private bool _batteryReadPending;
    private ControllerActivity Activity => new(IsMainWindowActive, IsConsoleActive, IsSessionMenuOpen, IsControllerTestOpen);

    [ObservableProperty] private bool _hasControllerBattery;
    [ObservableProperty] private string _controllerBatteryGlyph = "";
    [ObservableProperty] private string _controllerBatteryText = "";
    private BatteryReading? _displayedBattery;
    public string ControllerBatteryLabel => ControllerBattery.Label(_displayedBattery);

    private void StartBatteryPolling()
    {
        if (_batteryTimer is not null) return;
        _batteryTimer = _dispatcher.CreateTimer();
        _batteryTimer.Tick += (_, _) => _ = RefreshBatteryAsync();
        UpdateBatteryPolling();
    }

    private void UpdateBatteryPolling()
    {
        if (_batteryTimer is null) return;
        var activity = Activity;
        if (!activity.Battery)
        {
            _batteryTimer.Stop();
            _batteryReadPending = false;
            return;
        }
        var interval = GamingPolicy.BatteryInterval(activity);
        var running = _batteryTimer.IsRunning;
        if (running && _batteryTimer.Interval == interval) return;
        _batteryTimer.Stop();
        _batteryTimer.Interval = interval;
        _batteryTimer.Start();
        if (!running || activity.Hints) _ = RefreshBatteryAsync(devicesChanged: true);
    }

    /// <summary>Reads the batteries off the UI thread, then updates the indicator and the warnings.</summary>
    private async Task RefreshBatteryAsync(bool devicesChanged = false)
    {
        if (_batteryTimer?.IsRunning != true) return;
        if (_batteryReading)
        {
            _batteryReadPending |= devicesChanged;
            return;
        }
        _batteryReading = true;
        try
        {
            do
            {
                _batteryReadPending = false;
                var readings = await Task.Run(ControllerBatteryMonitor.Refresh);
                if (!_batteryTimer.IsRunning) return;
                if (_batteryReadPending) continue;
                ShowBattery(ControllerBattery.Lowest(readings));
                if (IsConsoleActive) CheckLowBattery(readings);
            } while (_batteryReadPending);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Controle: bateria: {ex.Message}");
        }
        finally
        {
            _batteryReading = false;
        }
    }

    private void ShowBattery(BatteryReading? reading)
    {
        if (reading == _displayedBattery) return;
        _displayedBattery = reading;
        ControllerBatteryGlyph = reading is null ? "" : ControllerBattery.Glyph(reading.Percent, reading.Charging);
        ControllerBatteryText = reading is null ? "" : ControllerBattery.Format(reading);
        HasControllerBattery = reading is not null;
        OnPropertyChanged(nameof(ControllerBatteryLabel));
    }

    private void CheckLowBattery(IReadOnlyList<BatteryReading> readings)
    {
        foreach (var reading in readings)
        {
            if (!_batteryAlarms.TryGetValue(reading.Id, out var alarm)) _batteryAlarms[reading.Id] = alarm = new LowBatteryAlarm();
            if (alarm.Update(reading.Percent, reading.Charging) is null) continue;
            AppLog.Write($"Controle: bateria fraca ({reading.Name}, {ControllerBattery.Format(reading)})");
            try
            {
                _ = new SessionHintWindow(LocalizationService.Get("LowBatteryTitle"),
                    LocalizationService.Get("LowBatteryBody", ControllerBattery.Format(reading)),
                    Engine.State.FocusMonitorRect, TimeSpan.FromSeconds(7),
                    ControllerBattery.Glyph(reading.Percent, false));
            }
            catch (Exception ex)
            {
                AppLog.Write($"Controle: aviso de bateria: {ex.Message}");
            }
        }
    }
}
