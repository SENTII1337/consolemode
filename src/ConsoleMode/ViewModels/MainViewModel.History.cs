using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using ConsoleMode.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    [RelayCommand]
    private async Task OpenHistoryAsync()
    {
        if (App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
        bool Available() => IsLibraryTab && ActiveDialog is null && !IsSetupWizardOpen && !IsLoading
            && !IsStarting && !IsRestoring && !IsUpdating;
        var recording = _loadedConfig.Library.HistoryEnabled;
        var page = 0;
        try
        {
            while (Available())
            {
                PlayRecord[] entries = [];
                var unavailable = Engine.History.WriteFailed;
                try { entries = await Task.Run(Engine.History.Read); }
                catch (Exception ex)
                {
                    unavailable = true;
                    AppLog.Write($"evento=historico leitura={ex.GetType().Name}");
                }
                if (!Available()) return;
                var dialog = new PlayHistoryDialog(recording, entries, unavailable, page) { XamlRoot = root };
                var answer = await ShowDialogAsync(dialog);
                if (!Available()) return;
                recording = dialog.Recording;
                page = dialog.Page;
                if (answer == ContentDialogResult.Primary)
                {
                    var preferences = GameLibrary.Normalize(_loadedConfig.Library);
                    preferences.HistoryEnabled = recording;
                    if (SaveLibrary(preferences))
                    {
                        if (IsConsoleActive) await _operations.RunAsync(() => Task.Run(() => Engine.History.Configure(recording)));
                        await RefreshLibraryAsync();
                    }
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
                await Task.Run(() =>
                {
                    if (entry is null) Engine.History.Clear();
                    else Engine.History.Delete(entry);
                });
                await RefreshLibraryAsync();
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"evento=historico falha={ex.GetType().Name}");
            SetStatus(LocalizationService.Get("PlayHistoryFailure"), InfoBarSeverity.Error);
        }
    }
}
