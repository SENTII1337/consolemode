using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using ConsoleMode.Views;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private string _rtssPath = "";
    private RtssStatus _rtss = new(null, null, false, false);
    private bool _rtssBusy;
    private bool _installingRtss;
    private readonly RtssInstallAttempt _rtssInstall = new(ex =>
        AppLog.Write($"RTSS: falha no WinGet ({ex.GetType().Name})"));

    public string RtssStatusText => _installingRtss ? LocalizationService.Get("RtssInstalling")
        : _rtssInstall.Pending ? LocalizationService.Get("RtssCheckInstaller")
        : LocalizationService.Get(_rtss.StatusKey) + (string.IsNullOrEmpty(_rtss.Version) ? "" : " · " + _rtss.Version);
    public string RtssActionText => LocalizationService.Get(_rtssInstall.Pending || _rtss.Running ? "RtssRefresh" :
        _rtss.Installed ? "RtssStart" : "RtssInstall");
    public bool CanManageRtss => !_rtssBusy && !IsLoading && !IsStarting && !IsRestoring && !IsConsoleActive;
    public bool ShowRtssRefresh => !_rtssInstall.Pending && !_rtss.Running;
    public bool HasRtssOverride => _rtssPath.Length != 0;

    private void BuildFpsOptions(int selected)
    {
        FpsOptions.Clear();
        foreach (var fps in FpsLimits.Choices(selected))
            FpsOptions.Add(new() { Text = FpsLimits.Label(fps), Value = fps.ToString() });
        SelectedFps = FpsOptions.FirstOrDefault(x => x.Value == selected.ToString()) ?? FpsOptions[0];
    }

    private async Task EditCustomFpsAsync()
    {
        if (App.MainWindowInstance?.Content?.XamlRoot is not { } root || !CanRefresh) return;
        var editor = new FpsLimitDialog(ReadFpsLimit()) { XamlRoot = root };
        if (await ShowDialogAsync(editor) != ContentDialogResult.Primary || editor.Limit is not { } limit
            || !CanRefresh || !IsFpsAvailable || limit == ReadFpsLimit()) return;
        BuildFpsOptions(limit);
    }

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

    private Task<RtssStatus> ProbeRtssAsync()
    {
        var path = _rtssPath;
        return Task.Run(() => Engine.Rtss.Discover(path));
    }

    private async Task ManageRtssAsync(Func<Task> action)
    {
        if (!CanManageRtss || SessionInProgress) return;
        _rtssBusy = true;
        OnPropertyChanged(nameof(CanManageRtss));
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
    private Task RefreshRtssAsync() => ManageRtssAsync(CheckRtssAsync);

    private async Task CheckRtssAsync()
    {
        if (SessionInProgress) return;
        var finished = _rtssInstall.TryFinish();
        ApplyRtss(await ProbeRtssAsync());
        if (finished && !SessionInProgress && !_rtss.Installed &&
            await RtssQuestionAsync("RtssFallback", "RtssDownload") && !SessionInProgress)
            OpenLink(RtssSetup.Download);
    }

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
        if (_rtssInstall.Pending)
        {
            await CheckRtssAsync();
            return;
        }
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
        var path = _rtssPath;
        _installingRtss = true;
        NotifyRtss();
        await _rtssInstall.StartAsync(() => Task.Run(() =>
            RtssSetup.InstallAsync(() => RtssDiscovery.Find(path) != null, RtssDiscovery.InstallAsync)),
            TimeSpan.FromMinutes(5));
        _installingRtss = false;
        await CheckRtssAsync();
    });

    [RelayCommand]
    private Task PickRtssAsync() => ManageRtssAsync(async () =>
    {
        if (App.MainWindowInstance is not { } window) return;
        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.ComputerFolder };
        picker.FileTypeFilter.Add(".exe");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
        var file = await picker.PickSingleFileAsync();
        if (file is null || SessionInProgress) return;
        var path = file.Path;
        if (await Task.Run(() => RtssSetup.Locate([path], RtssDiscovery.Validate)) is not { } valid)
        {
            SetStatus(LocalizationService.Get("RtssInvalid"), InfoBarSeverity.Warning);
            return;
        }
        if (SessionInProgress) return;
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
