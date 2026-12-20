using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using ConsoleMode.Views;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    [ObservableProperty] private bool _isSetupWizardOpen;

    // ContentDialog lives in its own popup tree. The controller must follow it
    // until ShowAsync finishes, including while it closes or fails to open.
    internal ContentDialog? ActiveDialog { get; private set; }

    internal async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
    {
        if (ActiveDialog is not null) return ContentDialogResult.None;
        ActiveDialog = dialog;
        try { return await dialog.ShowAsync(); }
        finally { ActiveDialog = null; }
    }

    public async Task OfferSetupAsync()
    {
        if (IsIntroShowing || IsLoading || _currentConfig.RequiresReview) return;
        if (!IsConsoleActive && !_operations.Busy && !IsSetupWizardOpen && !IsConsoleTourOpen && ActiveDialog is null)
            await OfferMenuShortcutAsync();
        if (IsShortcutEditorOpen || ActiveDialog is not null) return;
        if (SetupWizard.ShouldOffer(_loadedConfig.SetupWizardDone, interactive: true,
                IsConsoleActive, _operations.Busy || IsLoading || IsSetupWizardOpen))
            await RunSetupAsync();
        else if (!IsSetupWizardOpen && !IsLoading) OfferConsoleTour();
    }

    [RelayCommand(CanExecute = nameof(CanEditSessionSetup))]
    private async Task RunSetupAsync()
    {
        if (_operations.Busy || IsLoading || IsIntroShowing || IsConsoleActive || IsSetupWizardOpen
            || App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
        IsSetupWizardOpen = true;
        ConsoleTourIndex = -1;
        IsPickerOpen = false;
        try
        {
            var dialog = new SetupWizardDialog(Monitors.ToList(), FocusRow, LaunchOptions.ToList(),
                SelectedLaunch, BuildTvConfig(), Monitors.Any(m => m.IsHide), Engine.Tv.TestAsync,
                preferSamsung: !_loadedConfig.SetupWizardDone)
            {
                XamlRoot = root
            };
            var result = await ShowDialogAsync(dialog);
            if (result == ContentDialogResult.Primary && dialog.Selection is { } choice)
            {
                var config = SetupWizard.Configure(BuildConfig(), choice.MonitorId, choice.Mode,
                    choice.Launch.Value, choice.HideOthers, Monitors.Select(m => m.Monitor.StableId), choice.Tv);
                // Save before reloading the UI: an I/O failure leaves setup unfinished and retryable.
                ConfigService.Save(config);
                await ReloadAsync();
            }
            else if (result == ContentDialogResult.Secondary)
            {
                var config = BuildConfig();
                config.SetupWizardDone = true;
                ConfigService.Save(config);
                _currentConfig = _currentConfig.AfterEdit(config);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"Configuração inicial: {ex.Message}");
            SetStatus(LocalizationService.Get("ConfigSaveFailure", ex.Message), InfoBarSeverity.Error);
        }
        finally { IsSetupWizardOpen = false; }
        OfferConsoleTour();
    }
}
