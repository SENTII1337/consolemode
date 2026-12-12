using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace ConsoleMode.Services;

[SupportedOSPlatform("windows")]
internal sealed class LocalControlPipe : IDisposable
{
    internal const int MaxClients = 8;
    private readonly string _name;
    private readonly Func<string, CancellationToken, Task<string>> _reply;
    private readonly Action<string> _log;
    private readonly CancellationTokenSource _cts = new();
    private int _disposed;
    internal Task Completion { get; }

    internal LocalControlPipe(string name, Func<string, CancellationToken, Task<string>> reply, Action<string> log)
    {
        _name = name;
        _reply = reply;
        _log = log;
        Completion = Task.Run(ListenAsync);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _cts.Cancel();
        _ = Completion.ContinueWith(_ => _cts.Dispose(), TaskScheduler.Default);
    }

    private async Task ListenAsync()
    {
        var clients = new List<Task>(MaxClients);
        PipeSecurity? security = null;
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                if (clients.Count == MaxClients) await Task.WhenAny(clients);
                clients.RemoveAll(task => task.IsCompleted);
                _cts.Token.ThrowIfCancellationRequested();
                security ??= CreateSecurity();
                pipe = NamedPipeServerStreamAcl.Create(_name, PipeDirection.InOut, MaxClients,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
                await pipe.WaitForConnectionAsync(_cts.Token);
                clients.Add(HandleAsync(pipe));
                pipe = null; // HandleAsync owns the connected instance.
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _log($"Controle: {ex.Message}");
                try { await Task.Delay(2000, _cts.Token); }
                catch (OperationCanceledException) { break; }
            }
            finally { pipe?.Dispose(); }
        }
        await Task.WhenAll(clients);
    }

    private static PipeSecurity CreateSecurity()
    {
        var security = new PipeSecurity();
        using var identity = WindowsIdentity.GetCurrent();
        var user = identity.User ?? throw new InvalidOperationException("SID do usuário indisponível");
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
            PipeAccessRights.FullControl, AccessControlType.Deny));
        security.AddAccessRule(new PipeAccessRule(user,
            PipeAccessRights.ReadWrite | PipeAccessRights.CreateNewInstance, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return security;
    }

    private async Task HandleAsync(NamedPipeServerStream pipe)
    {
        try
        {
            await using var connection = pipe;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var cmd = await ControlProtocol.ReadCommandAsync(pipe, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();

            // Confirmation on an unfamiliar TV needs a longer deadline than reading one line.
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var reply = await _reply(cmd, timeout.Token);
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(reply + "\n"), timeout.Token);
            await pipe.FlushAsync(timeout.Token);
        }
        catch (OperationCanceledException) { } // idle client or app shutdown
        catch (IOException) { } // client left before the reply
        catch (Exception ex) { _log($"Controle: {ex.Message}"); }
    }
}
