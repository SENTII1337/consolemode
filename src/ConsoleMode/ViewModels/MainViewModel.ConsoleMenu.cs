using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private async Task OpenLauncherFromMenuAsync()
    {
        if (_busy || !CanStart || IsSetupWizardOpen) return;
        var config = BuildConfig();
        config.FullscreenMode = CustomApp.IsEntryMode(SelectedLaunch?.Value)
            ? CustomApp.Mode : SelectedLaunch?.Value ?? ConsoleMenuSession.Mode;
        if (config.FullscreenMode == CustomApp.Mode && CustomApp.ProblemText(config.CustomAppPath) is { } problem)
        { SetStatus(problem, InfoBarSeverity.Warning); return; }
        _busy = true;
        IsStarting = true;
        StopLoop();
        try
        {
            await Task.Run(() => Engine.LaunchFromConsoleMenu(config));
            ActiveDescText = DescribeActive(config);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu Console Mode: falha ao abrir iniciador: {ex.Message}");
            SetStatus(LocalizationService.Get("StartFailure", ex.Message), InfoBarSeverity.Error);
        }
        finally
        {
            _busy = false;
            IsStarting = false;
            NotifyStartState();
            if (Engine.State.IsActive) StartLoop();
        }
    }

    private void ShowConsoleMenuOnTv()
    {
        if (!IsNativeConsoleMenu) return;
        ActiveDescText = LocalizationService.Get("ConsoleMenuReady");
        ConsoleTabIndex = HomeTabIndex;
        NotifyStartState();
        App.MainWindowInstance?.ShowConsoleMenuOnTv(Engine.State.FocusMonitorRect);
    }
}
