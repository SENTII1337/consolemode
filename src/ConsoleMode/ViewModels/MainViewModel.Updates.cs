using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

// Update notices (GitHub Releases) and "start with Windows".
public partial class MainViewModel
{
    private UpdateNotice _notice = UpdateNotice.Idle;
    private bool AllowPrereleases => UpdateChannel.IncludePrereleases(
        UpdateService.SemVer.Parse(UpdateService.CurrentVersion).IsPrerelease, BetaUpdates);

    [ObservableProperty] private bool _checkUpdates = true;
    [ObservableProperty] private bool _betaUpdates;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanToggleShortPress))] private bool _homeButtonShortPress;
    [ObservableProperty] private bool _autoStartOnController;
    [ObservableProperty] private bool _interfaceSounds = true;
    [ObservableProperty] private bool _closeSteamOnRestore = true;
    [ObservableProperty] private bool _restoreDesktopIcons = true;
    [ObservableProperty] private bool _hideDesktopIcons;
    [ObservableProperty] private bool _parkPointer = true;
    [ObservableProperty] private string _homeButtonHint = "";
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _minimizeToTray;
    [ObservableProperty] private bool _isUpdateOpen;
    [ObservableProperty] private string _updateTitle = "";
    [ObservableProperty] private string _updateMessage = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanChangeUpdateSettings)), NotifyCanExecuteChangedFor(nameof(CheckNowCommand))]
    private bool _isUpdating;
    [ObservableProperty] private double _updateProgress;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CheckNowCommand))] private bool _isCheckingUpdates;
    [ObservableProperty] private string _updateStatusText = "";

    public string InstallKindText => LocalizationService.Get(
        AppPaths.IsInstalled ? "InstallKindInstalled" : "InstallKindPortable", UpdateService.CurrentVersion);

    public string UpdateActionText => LocalizationService.Get(_notice.Release?.AssetUrl is null ? "Download" : "UpdateNow");
    public bool CanChangeUpdateSettings => !IsUpdating;
    private bool CanCheckNow => !IsCheckingUpdates && !IsUpdating;

    partial void OnIsUpdatingChanged(bool value) => NotifyStartState();

    private void InitializeAppSettings()
    {
        StartWithWindows = StartupService.IsEnabled;
        SetUpdateNotice(UpdateNotice.Idle);
    }

    private void SetUpdateNotice(UpdateNotice notice)
    {
        _notice = notice;
        RefreshUpdateStrings();
        IsUpdateOpen = notice.Open;
    }

    private void RefreshUpdateStrings()
    {
        UpdateStatusText = _notice.StatusText(InstallKindText);
        OnPropertyChanged(nameof(UpdateActionText));
        if (_notice.Release is not { } update)
        {
            UpdateTitle = UpdateMessage = "";
            return;
        }
        UpdateTitle = LocalizationService.Get("UpdateAvailableTitle", update.Version,
            update.IsPrerelease ? LocalizationService.Get("BetaSuffix") : "");
        UpdateMessage = FirstNoteLine(update.Notes) ?? LocalizationService.Get("NewVersionOnGithub");
    }

    private void ToggleStartWithWindows()
    {
        if (_applying || IsLoading) return;
        try
        {
            StartupService.SetEnabled(!StartWithWindows);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Iniciar com o Windows: {ex}");
            SetStatus(LocalizationService.Get("StartupSettingError", ex.Message), InfoBarSeverity.Error);
        }
        StartWithWindows = StartupService.IsEnabled;
    }

    partial void OnMinimizeToTrayChanged(bool value) => SaveQuietly();

    partial void OnCheckUpdatesChanged(bool value) => SaveQuietly();

    partial void OnBetaUpdatesChanged(bool value)
    {
        if (_notice.Release is { IsPrerelease: true } && !AllowPrereleases)
            SetUpdateNotice(UpdateNotice.Idle);
        SaveQuietly();
        if (_applying || IsLoading) return;
        if (value) SetStatus(LocalizationService.Get("BetaUpdatesWarning"), InfoBarSeverity.Warning);
    }

    partial void OnAutoStartOnControllerChanged(bool value) => SaveQuietly();

    partial void OnInterfaceSoundsChanged(bool value)
    {
        UiSounds.Enabled = value;
        SaveQuietly();
        if (value && !_applying) UiSounds.Play(UiSound.Confirm);
    }
    partial void OnCloseSteamOnRestoreChanged(bool value) => SaveQuietly();
    partial void OnRestoreDesktopIconsChanged(bool value) => SaveQuietly();
    partial void OnHideDesktopIconsChanged(bool value) => SaveQuietly();
    partial void OnParkPointerChanged(bool value) => SaveQuietly();

    public bool CanToggleShortPress => !GuideButtonGestures && ControllerHomeAction.CanToggleShortPress(
        GetShortcut(ShortcutSlot.Home), HomeButtonShortPress);

    private void ToggleHomeShortPress()
    {
        if (_applying || IsLoading || !CanToggleShortPress) return;
        var config = BuildConfig();
        config.HomeButtonShortPress = !HomeButtonShortPress;
        try
        {
            if (ControllerHomeAction.SaveShortPress(config.HomeButtonShortPress, GameBarService.GuideOpensGameBar,
                    GameBarService.SetGuideOpensGameBar, () => TrySave(config)))
                HomeButtonShortPress = config.HomeButtonShortPress;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Game Bar: {ex}");
            SetStatus(LocalizationService.Get("GameBarSettingError", ex.Message), InfoBarSeverity.Error);
        }
        RefreshHomeButtonHint();
    }

    /// <summary>Steam's desktop client also grabs the Guide button; only the user can change that.</summary>
    private void RefreshHomeButtonHint()
    {
        HomeButtonHint = GuideButtonGestures ? LocalizationService.Get("GuideButtonGesturesHelp")
            : GetShortcut(ShortcutSlot.Home) != ControllerShortcuts.Guide
            ? LocalizationService.Get("HomeButtonGuideRequired")
            : HomeButtonShortPress && GameBarService.IsSteamRunning()
            ? LocalizationService.Get("HomeButtonSteamHint")
            : LocalizationService.Get("HomeButtonShortPressDescription");
    }

    /// <summary>Startup check: quiet on failure, respects "ignorar esta versão".</summary>
    private async Task CheckForUpdatesOnStartupAsync()
    {
        if (!CheckUpdates) return;
        await CheckForUpdatesAsync(manual: false);
    }

    [RelayCommand(CanExecute = nameof(CanCheckNow))]
    private Task CheckNowAsync() => CheckForUpdatesAsync(manual: true);

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (!CanCheckNow) return;
        IsCheckingUpdates = true;
        if (manual) SetUpdateNotice(UpdateNotice.Searching);
        try
        {
            var update = await UpdateService.CheckAsync(BetaUpdates);
            if (!manual && !CheckUpdates) return;
            SetUpdateNotice(UpdateNotice.Result(update, manual, _loadedConfig.SkippedUpdateVersion, AllowPrereleases));
            if (_notice.Release is { } release)
                AppLog.Write($"Atualização disponível: {release.Version} ({release.AssetName ?? "sem arquivo"})");
            else if (manual && update is null)
                SetStatus(LocalizationService.Get("AppUpToDate"), InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Atualizações: {ex.Message}");
            SetUpdateNotice(UpdateNotice.Failed);
            if (manual) SetStatus(LocalizationService.Get("UpdateSearchFailure", ex.Message), InfoBarSeverity.Warning);
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    [RelayCommand]
    private async Task ApplyUpdateAsync()
    {
        if (_notice.Release is not { } update || !IsUpdateOpen || IsUpdating || IsCheckingUpdates) return;
        if (SessionInProgress)
        {
            // The app restarts during an update; never leave the desk screens off.
            SetStatus(LocalizationService.Get("ExitConsoleBeforeUpdate"), InfoBarSeverity.Warning);
            return;
        }
        if (update.AssetUrl is null)
        {
            OpenReleasePage();
            return;
        }

        IsUpdating = true;
        UpdateProgress = 0;
        try
        {
            var progress = new Progress<double>(p => UpdateProgress = p * 100);
            await UpdateService.ApplyAsync(update, progress);
            AppLog.Write($"Atualização {update.Version}: saindo para instalar");
            Application.Current.Exit();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Atualização: {ex}");
            SetStatus(LocalizationService.Get("UpdateFailure", ex.Message), InfoBarSeverity.Error);
            IsUpdating = false;
        }
    }

    [RelayCommand]
    private void OpenReleasePage()
    {
        var url = _notice.Release?.PageUrl ?? $"https://github.com/{UpdateService.Repository}/releases";
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { SetStatus(LocalizationService.Get("BrowserOpenFailure", ex.Message), InfoBarSeverity.Error); }
    }

    [RelayCommand]
    private void SkipUpdate()
    {
        if (_notice.Release is not { } update || !IsUpdateOpen || IsUpdating) return;
        var config = BuildConfig();
        config.SkippedUpdateVersion = update.Version;
        if (TrySave(config)) IsUpdateOpen = false;
    }

    /// <summary>B/Esc on the console notice: close without marking the version as skipped (it reappears next check).</summary>
    [RelayCommand]
    private void DismissUpdate() => IsUpdateOpen = false;

    /// <summary>
    /// First item of the release notes in the interface language. Releases without notes in
    /// that language (pt-BR-only ones before 1.5.0) get the generic message instead.
    /// </summary>
    private static string? FirstNoteLine(string notes) =>
        ReleaseNotes.FirstLine(notes, LocalizationService.Language);
}
