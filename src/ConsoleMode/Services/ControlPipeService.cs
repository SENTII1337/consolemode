using ConsoleMode.ViewModels;
using Microsoft.UI.Dispatching;

namespace ConsoleMode.Services;

/// <summary>Local control for scripts, services and Stream Deck plugins. One bounded
/// JSON request per connection. Await the same UI operations as the tray instead of
/// polling the UI and rereading settings until a state change happens to be visible.</summary>
public sealed class ControlPipeService : IDisposable
{
    public static string PipeName => "ConsoleMode.Control." + Native.WindowsSession.Suffix;
    private readonly MainViewModel _vm;
    private readonly Func<Task> _requestStart;
    private readonly Action _requestShow;
    private readonly LocalControlPipe _pipe;

    public ControlPipeService(MainViewModel vm, DispatcherQueue dispatcher, Func<Task> requestStart, Action requestShow)
    {
        _vm = vm;
        _requestStart = requestStart;
        _requestShow = requestShow;
        _pipe = new LocalControlPipe(PipeName, (cmd, token) => UiDispatch.RequestAsync(
            action => dispatcher.TryEnqueue(() => action()), () => ExecuteOnUiAsync(cmd), token), AppLog.Write);
    }

    public void Dispose() => _pipe.Dispose();

    private async Task<string> ExecuteOnUiAsync(string cmd)
    {
        if (cmd is ControlProtocol.Start or ControlProtocol.Stop or ControlProtocol.Show)
            AppLog.Write($"Controle: {cmd}");
        if (cmd != ControlProtocol.Status && !Native.WindowsSession.Refresh())
            return ControlProtocol.Reply(false, "session_inactive", _vm.IsConsoleActive, _vm.IsRestoring,
                _vm.SavedFullscreenMode, UpdateService.CurrentVersion, _vm.RestorePending);
        switch (cmd)
        {
            case ControlProtocol.Start:
                if (!_vm.IsConsoleActive) await _requestStart();
                break;
            case ControlProtocol.Stop:
                if (_vm.SessionInProgress) await _vm.RestoreNowAsync();
                break;
            case ControlProtocol.Show:
                _requestShow();
                break;
        }

        var mode = _vm.IsConsoleActive ? _vm.Engine.State.FullscreenMode : _vm.SavedFullscreenMode;
        return ControlProtocol.Result(cmd, _vm.IsConsoleActive, _vm.IsStarting, _vm.IsRestoring,
            _vm.RestorePending, mode, UpdateService.CurrentVersion);
    }
}
