using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Services;
using ConsoleMode.Services.Tv;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

// Settings → TV: turn the TV on and switch it to the PC's input (issue #75).
public partial class MainViewModel
{
    public ObservableCollection<ComboOption> TvProviders { get; } = [];
    public ObservableCollection<ComboOption> TvHdmiInputs { get; } = [];
    public ObservableCollection<SamsungDiscoveredTv> DiscoveredSamsungTvs { get; } = [];
    [ObservableProperty] private SamsungDiscoveredTv? _selectedDiscoveredSamsungTv;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRefresh))] private bool _isDiscoveringSamsungTv;
    [ObservableProperty] private string _samsungDiscoveryStatus = "";
    public bool CanDiscoverSamsungTv => !IsDiscoveringSamsungTv && !IsTestingTv;

    [ObservableProperty] private ComboOption? _selectedTvProvider;
    [ObservableProperty] private ComboOption? _selectedTvHdmiInput;
    [ObservableProperty] private string _tvHost = "";
    [ObservableProperty] private string _tvSamsungHost = "";
    [ObservableProperty] private string _tvMacAddress = "";
    [ObservableProperty] private string _tvInputCommand = "";
    [ObservableProperty] private bool _tvTurnOffOnRestore;
    [ObservableProperty] private string _tvRestoreCommand = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanRefresh))] private bool _isTestingTv;
    private string _tvSamsungDeviceId = "";

    private string TvProvider => SelectedTvProvider?.Value ?? TvControlConfig.None;

    public bool IsTvEnabled => TvProvider != TvControlConfig.None;
    public bool IsTvAndroid => TvProvider == TvControlConfig.AndroidTv;
    public bool IsTvSamsung => TvProvider == TvControlConfig.Samsung;
    public bool UsesTvMac => IsTvAndroid || IsTvSamsung;
    public string TvMacLabel => LocalizationService.Get(IsTvSamsung ? "TvSamsungMacCard" : "TvMacCard");
    public string TvTestHelp => LocalizationService.Get(IsTvSamsung ? "TvSamsungTestDescription" : "TvTestDescription");
    public string TvSamsungInputStatus => _samsungOptions.HdmiOverride is >= 1 and <= 4
        ? LocalizationService.Get("TvSamsungInputManual", _samsungOptions.HdmiOverride)
        : FocusRow?.Monitor is { HdmiInput: int input } monitor
        && monitor.ShortId.StartsWith("SAM", StringComparison.OrdinalIgnoreCase)
        ? LocalizationService.Get("TvSamsungInputDetected", input)
        : LocalizationService.Get("TvSamsungInputUnknown");
    public bool UsesTvHost => IsTvAndroid;
    public bool UsesTvHdmiInput => IsTvAndroid;

    public string TvProviderDescription => LocalizationService.Get(TvProvider switch
    {
        TvControlConfig.AndroidTv => "TvAndroidDescription",
        TvControlConfig.Samsung => "TvSamsungDescription",
        _ => "TvNoneDescription"
    });

    partial void OnSelectedTvProviderChanged(ComboOption? value)
    {
        if (!_applying)
        {
            // Replace the address and the provider together, without simulating a manual MAC edit.
            _applying = true;
            try
            {
                TvMacAddress = TvWakeAddresses.For(_loadedConfig.Tv, TvProvider);
                SelectedDiscoveredSamsungTv = null;
                SamsungDiscoveryStatus = "";
            }
            finally { _applying = false; }
        }
        OnPropertyChanged(nameof(IsTvEnabled));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(IsTvAndroid));
        OnPropertyChanged(nameof(IsTvSamsung));
        OnPropertyChanged(nameof(UsesTvMac));
        OnPropertyChanged(nameof(TvMacLabel));
        OnPropertyChanged(nameof(TvTestHelp));
        OnPropertyChanged(nameof(UsesTvHost));
        OnPropertyChanged(nameof(UsesTvHdmiInput));
        OnPropertyChanged(nameof(TvProviderDescription));
        LoadSamsungOptions();
        SaveQuietly();
    }

    partial void OnSelectedTvHdmiInputChanged(ComboOption? value) => SaveQuietly();
    partial void OnTvHostChanged(string value) => SaveQuietly();
    partial void OnIsDiscoveringSamsungTvChanged(bool value) => OnTvOperationChanged();
    partial void OnIsTestingTvChanged(bool value) => OnTvOperationChanged();

    private void OnTvOperationChanged()
    {
        OnPropertyChanged(nameof(CanDiscoverSamsungTv));
        OnPropertyChanged(nameof(CanEditSamsung));
        OnPropertyChanged(nameof(CanRequestSamsungStandby));
        OnPropertyChanged(nameof(CanCancelTv));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanLaunchLibraryGame));
    }

    partial void OnSelectedDiscoveredSamsungTvChanged(SamsungDiscoveredTv? value)
    {
        if (value is null || !IsTvSamsung || IsTestingTv || _applying || IsLoading) return;
        var config = BuildConfig();
        SamsungRecovery.Select(config.Tv, value);
        if (!TrySave(config))
        {
            SelectedDiscoveredSamsungTv = null;
            SamsungDiscoveryStatus = StatusText;
            return;
        }
        _applying = true;
        try { ApplyTv(config.Tv); }
        finally { _applying = false; }
        SamsungDiscoveryStatus = config.Tv.MacAddress.Length > 0
            ? LocalizationService.Get("TvSamsungDiscoverySaved", value.Name)
            : LocalizationService.Get("TvSamsungDiscoveryMacMissing");
    }

    [RelayCommand(CanExecute = nameof(CanEditSessionSetup))]
    private async Task DiscoverSamsungTvAsync(CancellationToken token = default)
    {
        if (!IsTvSamsung || !CanDiscoverSamsungTv || IsConsoleActive || IsRestoring) return;
        var provider = SelectedTvProvider;
        var previousHost = TvSamsungHost;
        var previousMac = TvMacAddress;
        IsDiscoveringSamsungTv = true;
        SelectedDiscoveredSamsungTv = null;
        DiscoveredSamsungTvs.Clear();
        SamsungDiscoveryStatus = LocalizationService.Get("TvSamsungDiscoverySearching");
        try
        {
            var found = await Task.Run(() => SamsungDiscovery.FindAsync(ConsoleMode.Native.NetworkNeighbor.ReadMac, token), token);
            token.ThrowIfCancellationRequested();
            // Never replace edits or a provider changed while the network search was running.
            if (SelectedTvProvider != provider || TvSamsungHost != previousHost || TvMacAddress != previousMac)
            {
                SamsungDiscoveryStatus = "";
                return;
            }
            foreach (var tv in found) DiscoveredSamsungTvs.Add(tv);
            SamsungDiscoveryStatus = LocalizationService.Get(found.Count == 0 ? "TvSamsungDiscoveryNotFound" : "TvSamsungDiscoveryChoose");
            SelectedDiscoveredSamsungTv = SamsungDiscovery.ChooseAutomatic(found, previousHost, previousMac, _tvSamsungDeviceId);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            SamsungDiscoveryStatus = "";
        }
        catch (Exception ex)
        {
            AppLog.Write($"TV Samsung: descoberta falhou ({ex.GetType().Name})");
            SamsungDiscoveryStatus = LocalizationService.Get("TvSamsungDiscoveryNotFound");
        }
        finally { IsDiscoveringSamsungTv = false; }
    }
    partial void OnTvSamsungHostChanged(string value)
    {
        OnPropertyChanged(nameof(CanRequestSamsungStandby));
        SaveQuietly();
    }
    partial void OnTvMacAddressChanged(string? oldValue, string newValue)
    {
        if (!_applying && IsTvSamsung)
        {
            var normalized = SamsungDiscovery.NormalizeMac(newValue);
            if (normalized.Length == 0 || normalized != SamsungDiscovery.NormalizeMac(oldValue))
                _tvSamsungDeviceId = "";
            LoadSamsungOptions();
        }
        SaveQuietly();
    }
    partial void OnTvInputCommandChanged(string value) => SaveQuietly();
    partial void OnTvTurnOffOnRestoreChanged(bool value) => SaveQuietly();
    partial void OnTvRestoreCommandChanged(string value) => SaveQuietly();

    /// <summary>Part of <see cref="BuildLocalizedOptions"/>: the names follow the interface language.</summary>
    private void BuildTvOptions()
    {
        var provider = SelectedTvProvider?.Value ?? _loadedConfig.Tv?.Provider ?? TvControlConfig.None;
        var hdmi = SelectedTvHdmiInput?.Value ?? (_loadedConfig.Tv?.HdmiInput ?? 1).ToString();

        TvProviders.Clear();
        TvProviders.Add(new ComboOption { Text = LocalizationService.Get("TvProviderNone"), Value = TvControlConfig.None });
        TvProviders.Add(new ComboOption { Text = LocalizationService.Get("TvProviderAndroid"), Value = TvControlConfig.AndroidTv });
        TvProviders.Add(new ComboOption { Text = LocalizationService.Get("TvProviderSamsung"), Value = TvControlConfig.Samsung });
        SelectedTvProvider = TvProviders.FirstOrDefault(o => o.Value == provider) ?? TvProviders[0];

        TvHdmiInputs.Clear();
        for (var i = 1; i <= 4; i++)
            TvHdmiInputs.Add(new ComboOption { Text = $"HDMI {i}", Value = i.ToString() });
        SelectedTvHdmiInput = TvHdmiInputs.FirstOrDefault(o => o.Value == hdmi) ?? TvHdmiInputs[0];
    }

    private void ApplyTv(TvControlConfig? tv)
    {
        tv ??= new TvControlConfig();
        SelectedTvProvider = TvProviders.FirstOrDefault(o => o.Value == tv.Provider) ?? TvProviders.FirstOrDefault();
        SelectedTvHdmiInput = TvHdmiInputs.FirstOrDefault(o => o.Value == tv.HdmiInput.ToString()) ?? TvHdmiInputs.FirstOrDefault();
        TvHost = tv.Host ?? "";
        TvSamsungHost = tv.SamsungHost ?? "";
        TvMacAddress = tv.MacAddress ?? "";
        _tvSamsungDeviceId = tv.SamsungDeviceId ?? "";
        _samsungOptions = SamsungPreferences.For(tv);
        RefreshSamsungOptions();
        TvInputCommand = tv.InputCommand ?? "";
        TvTurnOffOnRestore = tv.TurnOffOnRestore;
        TvRestoreCommand = tv.RestoreCommand ?? "";
    }

    private TvControlConfig BuildTvConfig() => new()
    {
        Provider = TvProvider,
        Host = TvHost.Trim(),
        SamsungHost = TvSamsungHost.Trim(),
        SamsungDeviceId = _tvSamsungDeviceId,
        SamsungProfiles = IsTvSamsung ? SamsungPreferences.Remember(_loadedConfig.Tv.SamsungProfiles,
            TvMacAddress, _tvSamsungDeviceId, _samsungOptions) : SamsungPreferences.Normalize(_loadedConfig.Tv.SamsungProfiles),
        SamsungMonitorId = FocusRow?.Monitor.StableId ?? "",
        MacAddress = TvMacAddress.Trim(),
        SamsungMacAddress = TvWakeAddresses.Inactive(_loadedConfig.Tv, TvProvider, TvControlConfig.Samsung),
        AndroidMacAddress = TvWakeAddresses.Inactive(_loadedConfig.Tv, TvProvider, TvControlConfig.AndroidTv),
        HdmiInput = int.TryParse(SelectedTvHdmiInput?.Value, out var hdmi) ? hdmi : 1,
        InputCommand = TvInputCommand.Trim(),
        TurnOffOnRestore = TvTurnOffOnRestore,
        RestoreCommand = TvRestoreCommand.Trim()
    };

    /// <summary>Turns the TV on and switches the input now; the first time, pairs with the TV.</summary>
    [RelayCommand(CanExecute = nameof(CanEditSessionSetup))]
    private async Task TestTvAsync(CancellationToken token)
    {
        if (!CanRefresh || IsSetupWizardOpen) return;
        if (IsTvSamsung && string.IsNullOrWhiteSpace(TvMacAddress))
        {
            await DiscoverSamsungTvAsync(token);
            if (token.IsCancellationRequested || !IsTvSamsung || !CanRefresh || string.IsNullOrWhiteSpace(TvMacAddress)) return;
        }
        IsTestingTv = true;
        SetStatus(LocalizationService.Get("TvTesting"), InfoBarSeverity.Informational);
        var config = BuildTvConfig();
        var previousConnection = SamsungConnection();
        try
        {
            await Task.Run(() => Engine.Tv.TestAsync(config, token), token);
            token.ThrowIfCancellationRequested();
            SetStatus(config.SamsungDetectedInput is int input
                ? LocalizationService.Get("TvSamsungInputConfirmed", input)
                : LocalizationService.Get(config.Provider == TvControlConfig.Samsung ? "TvSamsungWakeSent" : "TvTestSuccess"), InfoBarSeverity.Success);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            SetStatus(LocalizationService.Get("TvTestCanceled"), InfoBarSeverity.Informational);
        }
        catch (TvControlException ex)
        {
            AppLog.Write($"TV: teste falhou: {ex.Message}");
            SetStatus(ex.Message, InfoBarSeverity.Warning);
        }
        catch (Exception ex)
        {
            AppLog.Write($"TV: teste falhou: {ex}");
            SetStatus(LocalizationService.Get("TvTestFailure", ex.Message), InfoBarSeverity.Error);
        }
        finally
        {
            SaveRecoveredSamsung(config, previousConnection);
            IsTestingTv = false;
        }
    }

    private (string Host, string Mac, string Id) SamsungConnection() =>
        (TvSamsungHost, TvMacAddress, _tvSamsungDeviceId);

    /// <summary>Keep a recovered DHCP address even if pairing/HDMI later fails; respect edits made during the request.</summary>
    private void SaveRecoveredSamsung(TvControlConfig config, (string Host, string Mac, string Id) previous)
    {
        RecordSamsungAttempt(config);
        if (!config.SamsungConnectionUpdated || !IsTvSamsung || SamsungConnection() != previous) return;
        var applying = _applying;
        _applying = true;
        try
        {
            TvSamsungHost = config.SamsungHost;
            TvMacAddress = config.MacAddress;
            _tvSamsungDeviceId = config.SamsungDeviceId;
            RefreshSamsungOptions();
        }
        finally { _applying = applying; }
        SaveQuietly();
    }
}
