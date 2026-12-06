using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private readonly GameResumeService _gameResume = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResumeGameCommand))]
    private bool _canResumeGame;

    /// <summary>Called before showing our window, while the external foreground is still known.</summary>
    public void CaptureResumeGameTarget()
    {
        _gameResume.Capture(IsConsoleActive && !IsStarting && !IsRestoring);
        CanResumeGame = _gameResume.CanResume;
    }

    private void ClearResumeGameTarget()
    {
        _gameResume.Clear();
        CanResumeGame = false;
    }

    [RelayCommand(CanExecute = nameof(CanResumeGame))]
    private void ResumeGame()
    {
        if (!IsConsoleActive || IsRestoring || IsStarting || App.MainWindowInstance is not { } window) return;
        if (_gameResume.TryResume()) window.AppWindow.Hide();
        else SetStatus(LocalizationService.Get("ResumeGameUnavailable"), InfoBarSeverity.Warning);
        CanResumeGame = _gameResume.CanResume;
    }
}
