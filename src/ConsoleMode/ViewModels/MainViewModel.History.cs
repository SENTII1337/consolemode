using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using ConsoleMode.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    public bool HistoryEnabled => _loadedConfig.Library.HistoryEnabled;
    public string PlayHistoryHelp => LocalizationService.Get("PlayHistoryDescription", PlayHistory.Limit);

    private async Task SaveHistorySettingAsync(bool recording)
    {
        if (recording == HistoryEnabled) return;
        var handled = false;
        await _operations.RunAsync(async () =>
        {
            if (!GameSettingsAvailable) return;
            handled = true;
            var config = BuildConfig();
            config.Library = GameLibrary.Normalize(_loadedConfig.Library);
            config.Library.HistoryEnabled = recording;
            if (!TrySave(config)) return;
            OnPropertyChanged(nameof(HistoryEnabled));
            if (IsConsoleActive) await Task.Run(() => Engine.History.Configure(recording));
        });
        if (!handled && GameSettingsAvailable)
            SetStatus(LocalizationService.Get("PlayHistoryFailure"), InfoBarSeverity.Error);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenHistoryAsync() => RunGameSettingsAsync(ShowHistoryAsync);

    private async Task ShowHistoryAsync()
    {
        if (App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
        var recording = HistoryEnabled;
        var page = 0;
        try
        {
            while (GameSettingsAvailable)
            {
                PlayRecord[] entries = [];
                var unavailable = Engine.History.WriteFailed;
                try { entries = await Task.Run(Engine.History.Read); }
                catch (Exception ex)
                {
                    unavailable = true;
                    AppLog.Write($"evento=historico leitura={ex.GetType().Name}");
                }
                if (!GameSettingsAvailable) return;
                var dialog = new PlayHistoryDialog(recording, entries, unavailable, page) { XamlRoot = root };
                var answer = await ShowDialogAsync(dialog);
                if (!GameSettingsAvailable) return;
                recording = dialog.Recording;
                page = dialog.Page;
                if (answer == ContentDialogResult.Primary)
                {
                    await SaveHistorySettingAsync(recording);
                    return;
                }
                var entry = dialog.Deletion;
                if (entry is null && answer != ContentDialogResult.Secondary) return;
                var confirm = new ContentDialog
                {
                    XamlRoot = root,
                    RequestedTheme = ElementTheme.Dark,
                    Title = LocalizationService.Get("PlayHistoryTitle"),
                    Content = entry is null ? LocalizationService.Get("PlayHistoryConfirm")
                        : LocalizationService.Get("PlayHistoryDelete", entry.Name,
                            DateTimeOffset.FromUnixTimeSeconds(entry.StartedUtc).ToLocalTime()
                                .ToString("g", CultureInfo.GetCultureInfo(LocalizationService.Language))),
                    PrimaryButtonText = LocalizationService.Get("GameProfileDelete"),
                    CloseButtonText = LocalizationService.Get("Cancel"),
                    DefaultButton = ContentDialogButton.Close
                };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) continue;
                if (!GameSettingsAvailable) return;
                await Task.Run(() =>
                {
                    if (entry is null) Engine.History.Clear();
                    else Engine.History.Delete(entry);
                });
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"evento=historico falha={ex.GetType().Name}");
            SetStatus(LocalizationService.Get("PlayHistoryFailure"), InfoBarSeverity.Error);
        }
    }
}
