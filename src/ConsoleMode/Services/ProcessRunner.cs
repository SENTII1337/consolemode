using System.Diagnostics;
using System.Text;

namespace ConsoleMode.Services;

public static class ProcessRunner
{
    // Helpers return a small integer, "OK", or a JSON list of controller adapters.
    internal const int MaxOutputChars = 256 * 1024;
    private const int MaxErrorChars = 4096;

    public static int Run(string fileName, IEnumerable<string> arguments, int timeoutMs = 20000) =>
        RunAsync(fileName, arguments, timeoutMs, capture: false).GetAwaiter().GetResult().ExitCode;

    public static string RunCapture(string fileName, IEnumerable<string> arguments, int timeoutMs = 8000) =>
        RunCaptureAsync(fileName, arguments, timeoutMs).GetAwaiter().GetResult();

    public static async Task<string> RunCaptureAsync(string fileName, IEnumerable<string> arguments,
        int timeoutMs = 8000, CancellationToken token = default)
    {
        var result = await RunAsync(fileName, arguments, timeoutMs, capture: true, token).ConfigureAwait(false);
        var name = Path.GetFileName(fileName);
        if (result.Output.Length > MaxOutputChars)
            throw new InvalidDataException(LocalizationService.Get("ProcessOutputTooLarge", name));

        var stdout = result.Output.Trim();
        if (result.ExitCode != 0 && stdout != "OK")
        {
            var msg = !string.IsNullOrWhiteSpace(result.Error) ? result.Error.Trim() : stdout;
            if (msg.Length > MaxErrorChars) msg = msg[..MaxErrorChars] + "…";
            if (string.IsNullOrWhiteSpace(msg)) msg = $"exit {result.ExitCode}";
            throw new InvalidOperationException(LocalizationService.Get("ProcessFailure", name, result.ExitCode, msg));
        }
        return stdout;
    }

    // The wake probe needs to distinguish access denied and helper failure from empty stdout.
    internal static Task<(int ExitCode, string Output, string Error)> CaptureResultAsync(
        string fileName, IEnumerable<string> arguments, int timeoutMs) =>
        RunAsync(fileName, arguments, timeoutMs, capture: true);

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(string fileName,
        IEnumerable<string> arguments, int timeoutMs, bool capture, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutMs, Timeout.Infinite);
        token.ThrowIfCancellationRequested();
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        foreach (var arg in arguments) psi.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = psi };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        process.Start();
        deadline.CancelAfter(timeoutMs);
        using var output = process.StandardOutput;
        using var error = process.StandardError;
        try
        {
            // Read both pipes concurrently. A helper may fill stderr before it writes any stdout.
            // Include EOF in the deadline, even when a descendant inherited an open pipe.
            var stdout = DrainAsync(output, capture ? MaxOutputChars : 0, deadline.Token);
            var stderr = DrainAsync(error, capture ? MaxErrorChars : 0, deadline.Token);
            await Task.WhenAll(process.WaitForExitAsync(deadline.Token), stdout, stderr)
                .WaitAsync(deadline.Token).ConfigureAwait(false);
            return (process.ExitCode, await stdout.ConfigureAwait(false), await stderr.ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { /* already exited */ }
            catch (Exception ex) { AppLog.Write($"Processo auxiliar: falha ao encerrar ({ex.GetType().Name})"); }
            token.ThrowIfCancellationRequested();
            throw new TimeoutException(LocalizationService.Get("ProcessTimeout", Path.GetFileName(fileName), $"{timeoutMs} ms"));
        }
    }

    private static async Task<string> DrainAsync(StreamReader reader, int limit, CancellationToken token)
    {
        var buffer = new char[4096];
        var text = new StringBuilder();
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) != 0)
        {
            // Keep one extra character to detect truncation. Never return partial JSON as a success.
            if (limit > 0 && text.Length <= limit) text.Append(buffer, 0, Math.Min(count, limit + 1 - text.Length));
        }
        return text.ToString();
    }

    /// <summary>Companion installers can have their own child processes and no console.
    /// Even a refused termination must not leave the menu waiting indefinitely.</summary>
    internal static async Task<int> RunSetupAsync(string path, IEnumerable<string> arguments,
        TimeSpan timeout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        var info = new ProcessStartInfo { FileName = path, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        using var setup = Process.Start(info) ?? throw new InvalidOperationException(LocalizationService.Get("UpdateLaunchFailed"));
        try
        {
            await setup.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
            return setup.ExitCode;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            try
            {
                setup.Kill(entireProcessTree: true);
                using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                await setup.WaitForExitAsync(cleanup.Token).ConfigureAwait(false);
            }
            catch (InvalidOperationException) { }
            catch (Exception ex) { AppLog.Write($"Instalador: encerramento não confirmado ({ex.GetType().Name})"); }
            token.ThrowIfCancellationRequested();
            throw new TimeoutException(LocalizationService.Get("ProcessTimeout", Path.GetFileName(path), $"{timeout.TotalSeconds:0} s"));
        }
    }

    public static void StartDetached(string fileName, string? arguments = null)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments ?? "",
            UseShellExecute = true
        })?.Dispose();
    }
}
