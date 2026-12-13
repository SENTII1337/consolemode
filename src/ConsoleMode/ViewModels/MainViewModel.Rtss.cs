using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private string _rtssPath = "";
    private RtssStatus _rtss = new(null, null, false, false);
    private bool _rtssBusy;
    private bool _installingRtss;

    public string RtssStatusText => _installingRtss ? LocalizationService.Get("RtssInstalling")
        : LocalizationService.Get(_rtss.StatusKey) + (string.IsNullOrEmpty(_rtss.Version) ? "" : " · " + _rtss.Version);
    public string RtssActionText => LocalizationService.Get(!_rtss.Installed ? "RtssInstall" :
        _rtss.Running ? "RtssRefresh" : "RtssStart");
    public bool CanManageRtss => !_rtssBusy && !IsLoading && !IsStarting && !IsRestoring && !IsConsoleActive;
    public bool ShowRtssRefresh => !_rtss.Running;
    public bool HasRtssOverride => _rtssPath.Length != 0;

    private void ApplyRtss(RtssStatus state)
    {
        _rtss = state;
        IsFpsAvailable = state.Ready;
        NotifyRtss();
        if (!_applying) UpdateSummary();
    }

    private void NotifyRtss()
    {
        FpsStatusText = LocalizationService.Get(_rtss.HelpKey);
        OnPropertyChanged(nameof(IsRtssInstalled));
        OnPropertyChanged(nameof(FpsOverlayStatusText));
        OnPropertyChanged(nameof(RtssStatusText));
        OnPropertyChanged(nameof(RtssActionText));
        OnPropertyChanged(nameof(CanManageRtss));
        OnPropertyChanged(nameof(ShowRtssRefresh));
        OnPropertyChanged(nameof(HasRtssOverride));
        OnPropertyChanged(nameof(IsFpsMenuAvailable));
        OnPropertyChanged(nameof(IsFpsOverlayAvailable));
    }

    private Task<RtssStatus> ProbeRtssAsync() => Task.Run(() => Engine.Rtss.Discover(_rtssPath));

    private async Task ManageRtssAsync(Func<Task> action)
    {
        if (!CanManageRtss) return;
        _rtssBusy = true;
        OnPropertyChanged(nameof(CanRefresh));
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            AppLog.Write($"RTSS: operação falhou ({ex.GetType().Name})");
            SetStatus(LocalizationService.Get("RtssFailed"), InfoBarSeverity.Error);
        }
        finally
        {
            _installingRtss = _rtssBusy = false;
            OnPropertyChanged(nameof(CanRefresh));
            NotifyRtss();
        }
    }

    [RelayCommand]
    private Task RefreshRtssAsync() => ManageRtssAsync(async () => ApplyRtss(await ProbeRtssAsync()));

    private async Task<bool> RtssQuestionAsync(string body, string action)
    {
        if (App.MainWindowInstance?.Content?.XamlRoot is not { } root) return false;
        return await ShowDialogAsync(new ContentDialog
        {
            XamlRoot = root,
            Title = "RivaTuner Statistics Server",
            Content = LocalizationService.Get(body),
            PrimaryButtonText = LocalizationService.Get(action),
            CloseButtonText = LocalizationService.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close
        }) == ContentDialogResult.Primary;
    }

    [RelayCommand]
    private Task RtssActionAsync() => ManageRtssAsync(async () =>
    {
        var before = _rtss;
        ApplyRtss(await ProbeRtssAsync());
        // A refresh must never turn into an install or a launch when the state changes.
        if (before.StatusKey != _rtss.StatusKey || _rtss.Running || SessionInProgress) return;
        if (_rtss.Installed)
        {
            if (!await Task.Run(() => Engine.Rtss.EnsureRunning()))
                SetStatus(LocalizationService.Get("RtssFailed"), InfoBarSeverity.Warning);
            ApplyRtss(await ProbeRtssAsync());
            return;
        }
        if (!await RtssQuestionAsync("RtssConfirm", "RtssInstall") || SessionInProgress) return;
        _installingRtss = true;
        NotifyRtss();
        try
        {
            await Task.Run(() => RtssSetup.InstallAsync(() => RtssDiscovery.Find(_rtssPath) != null, RtssDiscovery.InstallAsync));
        }
        catch (Exception ex) { AppLog.Write($"RTSS: falha no WinGet ({ex.GetType().Name})"); }
        _installingRtss = false;
        ApplyRtss(await ProbeRtssAsync());
        if (!SessionInProgress && !_rtss.Installed && await RtssQuestionAsync("RtssFallback", "RtssDownload"))
            OpenLink(RtssSetup.Download);
    });

    [RelayCommand]
    private Task PickRtssAsync() => ManageRtssAsync(async () =>
    {
        if (App.MainWindowInstance is not { } window) return;
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add(".exe");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;
        var path = file.Path;
        if (await Task.Run(() => RtssSetup.Locate([path], RtssDiscovery.Validate)) is not { } valid)
        {
            SetStatus(LocalizationService.Get("RtssInvalid"), InfoBarSeverity.Warning);
            return;
        }
        SaveRtssPath(valid);
        ApplyRtss(await ProbeRtssAsync());
    });

    private void SaveRtssPath(string path)
    {
        var previous = _rtssPath;
        _rtssPath = path;
        if (!TrySave(BuildConfig())) _rtssPath = previous;
    }

    [RelayCommand]
    private Task ClearRtssAsync() => ManageRtssAsync(async () =>
    {
        SaveRtssPath("");
        ApplyRtss(await ProbeRtssAsync());
    });
}
