using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Services;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private SamsungTvOptions _samsungOptions = new();
    private readonly Dictionary<string, (SamsungStage Stage, int Sent, int? Input)> _samsungReports = new();
    private string? SamsungKey => SamsungPreferences.Key(TvMacAddress, _tvSamsungDeviceId);
    public bool CanEditSamsung => IsTvSamsung && CanDiscoverSamsungTv && !IsStarting && !IsConsoleActive
        && SamsungKey is not null;
    public bool CanCancelTv => !IsStarting && (IsDiscoveringSamsungTv || IsTestingTv);
    public string SamsungWakeText => _samsungOptions.WakeAttempts.ToString();
    public string SamsungWaitText => WaitText(_samsungOptions.ConfirmationSeconds);
    public string SamsungInputText => InputText(_samsungOptions.HdmiOverride);
    public bool CanRequestSamsungStandby => CanEditSamsung && !string.IsNullOrWhiteSpace(_tvSamsungDeviceId)
        && SamsungDiscovery.IsLocalHost(TvSamsungHost);
    public bool SamsungStandby => _samsungOptions.StandbyAfterWake;

    [RelayCommand]
    private void ToggleSamsungStandby()
    {
        if (!CanRequestSamsungStandby) return;
        SaveSamsungOptions(_samsungOptions with { StandbyAfterWake = !SamsungStandby });
    }

    private void SaveSamsungOptions(SamsungTvOptions options)
    {
        if (_samsungOptions == options) return;
        var previous = _samsungOptions;
        _samsungOptions = options;
        if (!TrySave(BuildConfig())) _samsungOptions = previous;
        RefreshSamsungOptions();
    }
    private static string WaitText(int seconds) => seconds == 0 ? LocalizationService.Get("ControllerLayoutAuto")
        : LocalizationService.Get("TvSamsungSeconds", seconds);
    private static string InputText(int input) => input == 0 ? LocalizationService.Get("ControllerLayoutAuto") : $"HDMI {input}";

    // Only the most recent attempt per TV, in memory. No IP, MAC, pairing token or network responses.
    public string SamsungDiagnostic
    {
        get
        {
            if (SamsungKey is not { } key || !_samsungReports.TryGetValue(key, out var report)) return "";
            var last = report.Stage switch
            {
                SamsungStage.InputConfirmed when report.Input is int input => LocalizationService.Get("TvSamsungInputConfirmed", input),
                SamsungStage.PowerConfirmed => LocalizationService.Get("TvStagePower"),
                SamsungStage.RemoteReady => LocalizationService.Get("TvStageRemote"),
                SamsungStage.Identified => LocalizationService.Get("TvStageIdentity"),
                SamsungStage.WakeSent => LocalizationService.Get("TvSamsungWakeSent"),
                _ => LocalizationService.Get("TvStageNone")
            };
            return LocalizationService.Get("TvStageReport", report.Sent, last);
        }
    }

    private void RefreshSamsungOptions()
    {
        OnPropertyChanged(nameof(CanEditSamsung));
        OnPropertyChanged(nameof(CanCancelTv));
        OnPropertyChanged(nameof(CanRequestSamsungStandby));
        OnPropertyChanged(nameof(SamsungStandby));
        OnPropertyChanged(nameof(SamsungWakeText));
        OnPropertyChanged(nameof(SamsungWaitText));
        OnPropertyChanged(nameof(SamsungInputText));
        OnPropertyChanged(nameof(TvSamsungInputStatus));
        OnPropertyChanged(nameof(SamsungDiagnostic));
    }

    private void LoadSamsungOptions()
    {
        _samsungOptions = SamsungPreferences.Find(_loadedConfig.Tv.SamsungProfiles, TvMacAddress, _tvSamsungDeviceId);
        RefreshSamsungOptions();
    }

    private void PickSamsungOption(string key, string value)
    {
        if (!CanEditSamsung || !int.TryParse(value, out var number)) return;
        SaveSamsungOptions(key switch
        {
            "samsungWake" => _samsungOptions with { WakeAttempts = number },
            "samsungWait" => _samsungOptions with { ConfirmationSeconds = number },
            "samsungInput" => _samsungOptions with { HdmiOverride = number },
            _ => _samsungOptions
        });
    }

    [RelayCommand]
    private void CancelTvOperation()
    {
        if (!CanCancelTv) return;
        TestTvCommand.Cancel();
        DiscoverSamsungTvCommand.Cancel();
    }

    private void RecordSamsungAttempt(TvControlConfig config)
    {
        if (config.Provider != TvControlConfig.Samsung
            || SamsungPreferences.Key(config.MacAddress, config.SamsungDeviceId) is not { } key) return;
        _samsungReports.Remove(key);
        if (_samsungReports.Count >= SamsungPreferences.MaxDevices) _samsungReports.Remove(_samsungReports.Keys.First());
        _samsungReports[key] = (config.SamsungProgress, config.SamsungAttemptsSent, config.SamsungDetectedInput);
        OnPropertyChanged(nameof(SamsungDiagnostic));
    }
}
