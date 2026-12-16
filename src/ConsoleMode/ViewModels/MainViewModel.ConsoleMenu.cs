using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private async Task OpenLauncherFromMenuAsync(CancellationToken token)
    {
        if (!CanStart || IsSetupWizardOpen) return;
        var config = BuildConfig();
        config.FullscreenMode = CustomApp.IsEntryMode(SelectedLaunch?.Value)
            ? CustomApp.Mode : SelectedLaunch?.Value ?? ConsoleMenuSession.Mode;
        IsStarting = true;
        StopLoop();
        try
        {
            await Task.Run(() => Engine.LaunchFromConsoleMenu(config, token), token);
            ActiveDescText = DescribeActive(config);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (CustomApp.UnavailableException ex)
        {
            ShowUnavailableApp(config, ex);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Menu Console Mode: falha ao abrir iniciador: {ex.Message}");
            SetStatus(LocalizationService.Get("StartFailure", ex.Message), InfoBarSeverity.Error);
        }
        finally
        {
            IsStarting = false;
            NotifyStartState();
            if (Engine.State.IsActive && !token.IsCancellationRequested) StartLoop();
        }
    }

    // The launcher can outlive a TV connection, display renumbering or mode change.
    // Never use the session's old coordinates to reopen Home after a game.
    internal async Task ReopenConsoleMenuAsync(LibraryPlayback? finished = null)
    {
        if (!IsNativeConsoleMenu) return;
        if (!IsLibraryTab) SelectStartPage(nativeSession: true);
        NotifyStartState();
        if (!CanOpenSessionMenu) return;
        var session = _loopCts;
        var id = RequestedMenuDisplayId;
        var target = await LookupMenuTargetAsync(id, preview: false, home: true);
        if (target is null || !IsNativeConsoleMenu || session != _loopCts || !CanOpenSessionMenu
            || id != RequestedMenuDisplayId || App.MainWindowInstance is not { } window) return;
        if (finished is not null && (Engine.Playback != finished || !finished.MayReopen(SteamSession.RunningAppId))) return;
        if (target.Display is not null && target.Bounds is { } bounds)
        {
            try
            {
                window.ShowConsoleMenuOnTv(bounds);
                if (Engine.State.FullscreenMode == ConsoleMenuSession.Mode)
                    ActiveDescText = LocalizationService.Get("ConsoleMenuReady");
                return;
            }
            catch (Exception ex)
            {
                AppLog.Write($"Menu Console Mode: falha ao exibir na TV ({ex.GetType().Name})");
                target = SessionMenuTarget.Unavailable;
            }
        }

        // Keep Back to PC reachable on the primary without giving it the TV's
        // resolution and HDR controls or changing the saved restore target.
        ActiveDescText = LocalizationService.Get("SessionDisplayUnavailable");
        TryShowSessionMenu(target, preview: false);
    }
}
