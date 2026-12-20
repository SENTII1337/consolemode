namespace ConsoleMode.Services;

/// <summary>One read per menu refresh. These flags only control the rows.
/// The service still verifies the helper immediately before executing it.</summary>
internal readonly record struct SessionFpsOptions(bool Overlay, bool Limit)
{
    internal static SessionFpsOptions Read(bool preview, Func<bool> installed, Func<bool> verifiedCli) =>
        preview || !installed() ? default : new(true, verifiedCli());
}

internal sealed record RtssStatus(string? Path, string? Version, bool Running, bool HasCli)
{
    public bool Installed => Path is not null;
    public bool Ready => Installed && HasCli;
    public string StatusKey => !Installed ? "RtssAbsent" : Running ? "RtssRunning" : "RtssInstalled";
    public string HelpKey => !Installed ? "FpsUnavailable" : HasCli ? "FpsAvailable" : "RtssNoCli";
}

/// <summary>Owned by the settings UI. An interactive installer can wait for user input for
/// longer than the UI should stay busy. Keep the attempt until the next explicit check.</summary>
internal sealed class RtssInstallAttempt(Action<Exception> logFailure)
{
    private Task? _attempt;
    internal bool Pending => _attempt is not null;

    internal async Task StartAsync(Func<Task> run, TimeSpan wait)
    {
        if (Pending) return;
        _attempt = RunAsync(run);
        try { await _attempt.WaitAsync(wait); }
        catch (TimeoutException) { /* Only stop waiting. Never interrupt an interactive installer. */ }
    }

    internal bool TryFinish()
    {
        if (_attempt is not { IsCompleted: true }) return false;
        _attempt = null;
        return true;
    }

    private async Task RunAsync(Func<Task> run)
    {
        try { await run().ConfigureAwait(false); }
        catch (Exception ex) { logFailure(ex); }
    }
}

internal static class RtssSetup
{
    internal const string Download = "https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/";
    internal const string Arguments = "install --id Guru3D.RTSS --exact --source winget --interactive --no-upgrade";

    internal static string? Locate(IEnumerable<string?> paths, Func<string, bool> valid)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            try
            {
                var path = raw.Trim().Trim('"');
                if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)
                    || path.StartsWith("//", StringComparison.Ordinal)) continue;
                path = Path.GetFullPath(path);
                if (Path.GetFileName(path).Equals("RTSS.exe", StringComparison.OrdinalIgnoreCase)
                    && seen.Add(path) && valid(path)) return path;
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException) { }
        }
        return null;
    }

    internal static async Task<bool> InstallAsync(Func<bool> installed, Func<Task<int>> run)
    {
        if (installed()) return true;
        await run().ConfigureAwait(false);
        // WinGet can report "already installed" or exit without a usable installation.
        return installed();
    }
}
