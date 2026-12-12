using System.Diagnostics;

namespace ConsoleMode.Services;

/// <summary>
/// Installs ControlFS from the session menu, when the user asks for it there: downloads the setup of its newest
/// release, checks it against GitHub's SHA-256 and runs it silently. The setup is per user (no admin prompt) and
/// does not start ControlFS when silent. Updating it afterwards is ControlFS's own business.
/// </summary>
public static class ControlFsInstaller
{
    private static readonly TimeSpan SetupTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Returns the installed exe. Throws with the reason when it can't be installed. <paramref name="progress"/> gets
    /// the download from 0 to 1, then <see cref="double.PositiveInfinity"/> once the setup is running.
    /// </summary>
    public static async Task<string> InstallAsync(IProgress<double>? progress, CancellationToken ct = default)
    {
        if (!Environment.Is64BitOperatingSystem) throw new PlatformNotSupportedException("ControlFS só tem instalador x64.");
        // A setup from an earlier attempt (or its Inno child, "ControlFS-Setup-x64.tmp") may still be at work:
        // never start a second one next to it.
        if (IsSetupRunning()) throw new InvalidOperationException("outro instalador do ControlFS ainda está rodando");

        var setup = await UpdateService.FindControlFsSetupAsync(ct)
            ?? throw new InvalidOperationException("nenhuma release com instalador verificável");
        var asset = new ReleaseAsset(setup.Name, setup.Url, setup.Digest, setup.Size);
        using var download = await UpdateService.DownloadAsync(ControlFsRelease.Repository, asset, progress, ct);
        AppLog.Write($"ControlFS: instalador {setup.Version} baixado e verificado");
        progress?.Report(double.PositiveInfinity);
        var exitCode = await ProcessRunner.RunSetupAsync(download.FilePath,
            ["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"], SetupTimeout, ct);
        if (exitCode != 0) throw new InvalidOperationException($"o instalador saiu com o código {exitCode}");

        return ControlFsService.FindExe() ?? throw new InvalidOperationException("instalado, mas o ControlFS.exe não foi encontrado");
    }

    private static bool IsSetupRunning()
    {
        var running = false;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try { running |= process.ProcessName.StartsWith("ControlFS-Setup", StringComparison.OrdinalIgnoreCase); }
                catch { /* exited while listing */ }
            }
        }
        return running;
    }
}
