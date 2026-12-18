using System.ComponentModel;
using System.Diagnostics;

namespace ConsoleMode.Services;

/// <summary>
/// Reads and turns on "Allow this device to wake the computer" for the controller's adapters
/// (issue #155). Reading needs no rights; turning it on runs an elevated PowerShell, so Windows asks first.
/// </summary>
public static class ControllerWakeService
{
    private static readonly string PowerShell = Path.Combine(Environment.SystemDirectory,
        "WindowsPowerShell", "v1.0", "powershell.exe");

    public static async Task<WakeReport> ReadAsync()
    {
        try
        {
            var (exit, json, error) = await ProcessRunner.CaptureResultAsync(PowerShell,
                ["-NoProfile", "-NonInteractive", "-EncodedCommand", ControllerWake.Encode(ControllerWake.QueryScript)],
                timeoutMs: 20000).ConfigureAwait(false);
            var result = json.Length > ProcessRunner.MaxOutputChars
                ? new WakeReport(WakeState.InvalidData) : ControllerWake.ReadResult(exit, json, error);
            // A category is safe to log. Raw stderr may include paths, device addresses or localized names.
            AppLog.Write($"Acordar pelo controle: saída={exit}, estado={result.State}, WMI={result.Records}, " +
                $"associados={result.Matched}, relevantes={result.Devices.Count}, rádios vinculados={result.LinkedRadios}");
            return result;
        }
        catch (Exception ex)
        {
            var state = ex switch
            {
                TimeoutException => WakeState.Timeout,
                UnauthorizedAccessException or Win32Exception { NativeErrorCode: 5 } => WakeState.AccessDenied,
                _ => WakeState.ProcessFailed
            };
            AppLog.Write($"Acordar pelo controle: leitura falhou ({state}, {ex.GetType().Name})");
            return new WakeReport(state);
        }
    }

    public enum EnableResult { Done, Canceled, Failed, NotFound }

    public static EnableResult Enable(WakeDevice device)
    {
        if (device.Armed || device.Kind == WakeDeviceKind.None) return EnableResult.Failed;
        var script = ControllerWake.EnableScript(device);
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = PowerShell,
                Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {ControllerWake.Encode(script)}",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });
            if (process is null) return EnableResult.Failed;
            if (!process.WaitForExit(30000))
            {
                AppLog.Write("Acordar pelo controle: o PowerShell não terminou em 30 s");
                return EnableResult.Failed;
            }
            AppLog.Write($"Acordar pelo controle: {device.Kind} => {process.ExitCode}");
            return process.ExitCode switch
            {
                0 => EnableResult.Done,
                ControllerWake.NotFoundExitCode => EnableResult.NotFound,
                _ => EnableResult.Failed
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            AppLog.Write("Acordar pelo controle: permissão de administrador recusada");
            return EnableResult.Canceled;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Acordar pelo controle: {ex.GetType().Name}");
            return EnableResult.Failed;
        }
    }
}
