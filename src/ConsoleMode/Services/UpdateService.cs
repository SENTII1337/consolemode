using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>
/// Checks GitHub Releases for a newer version and applies it: the installed build runs the
/// new setup silently, a single-file portable build swaps its exe, and the ZIP opens the release page.
/// </summary>
public static partial class UpdateService
{
    public const string Repository = ReleaseAsset.AppRepository;

    // Declared before Http: static initializers run in order and the User-Agent needs it.
    public static string CurrentVersion { get; } =
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "0.0.0";

    private static readonly HttpClient Http = CreateClient();
    // Reject repository transfers for the app feed. Downloads still need GitHub CDN redirects.
    private static readonly HttpClient AppFeedHttp = CreateClient(allowRedirects: false);

    // Deadlines are per request: a whole-client Timeout also cut off downloads that were
    // still progressing on slow connections.
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(15);

    private static HttpClient CreateClient(bool allowRedirects = true)
    {
        // Metadata requests are buffered. Package downloads use ResponseHeadersRead and a separate size limit.
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = allowRedirects }) { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 4 * 1024 * 1024 };
        // GitHub rejects API calls without a User-Agent.
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"ConsoleMode/{CurrentVersion}");
        return client;
    }

    /// <summary>Newest published release above the running version, or null when up to date.</summary>
    public static async Task<UpdateInfo?> CheckAsync(bool optedIntoPrereleases = false, CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(CheckTimeout);
        ct = timeout.Token;
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleaseAsset.AppFeed);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await AppFeedHttp.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        return SelectRelease(doc.RootElement, CurrentVersion, optedIntoPrereleases,
            AppPaths.Package, RuntimeInformation.ProcessArchitecture);
    }

    /// <summary>
    /// Downloads the update and hands over to it. The caller must exit the app afterwards
    /// (the setup / swap script waits for this process to end).
    /// </summary>
    public static async Task ApplyAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (update.AssetUrl is null || update.AssetName is null || update.AssetDigest is null
            || !string.Equals(update.AssetName, ReleaseAsset.AppFile(AppPaths.Package, RuntimeInformation.ProcessArchitecture),
                StringComparison.OrdinalIgnoreCase)
            || !ReleaseAsset.IsDownload(update.AssetUrl, Repository, update.AssetName)
            || !UpdateIntegrity.IsValidSha256Digest(update.AssetDigest))
            throw new InvalidOperationException(LocalizationService.Get("UpdateAssetMissing"));

        var asset = new ReleaseAsset(update.AssetName, update.AssetUrl, update.AssetDigest, update.AssetSize);
        using var download = await DownloadAsync(Repository, asset, progress, ct);
        var file = download.FilePath;
        ct.ThrowIfCancellationRequested();
        AppLog.Write($"Atualização {update.Version}: baixada e verificada em {file}");

        if (AppPaths.IsInstalled)
        {
            // Inno Setup: closes this app through Restart Manager and reopens it when done.
            using var setup = Process.Start(new ProcessStartInfo
            {
                FileName = file,
                Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS",
                UseShellExecute = true
            }) ?? throw new InvalidOperationException(LocalizationService.Get("UpdateLaunchFailed"));
            download.HandOff();
            return;
        }

        // Portable: a running exe can't be overwritten, so a tiny script waits for us to exit,
        // swaps the file and starts the new version.
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException(LocalizationService.Get("UnknownExecutablePath"));
        var script = Path.Combine(download.Folder, PortableUpdate.ScriptName);
        AtomicFile.WriteText(script, PortableUpdate.Script.ReplaceLineEndings("\r\n") + "\r\n", overwrite: false);
        try
        {
            using var swap = Process.Start(PortableUpdate.StartInfo(download.Folder, file, exe))
                ?? throw new InvalidOperationException(LocalizationService.Get("UpdateLaunchFailed"));
            download.HandOff();
        }
        catch
        {
            try { File.Delete(script); } catch (IOException) { }
            throw;
        }
    }

    /// <summary>The installer of ControlFS's newest release (see <see cref="ControlFsRelease"/>), or null when there is none to trust.</summary>
    internal static async Task<ControlFsSetup?> FindControlFsSetupAsync(CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(CheckTimeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{ControlFsRelease.Repository}/releases?per_page=10");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Http.SendAsync(request, timeout.Token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
        return ControlFsRelease.Pick(doc.RootElement);
    }

    internal static async Task<JoyChromiumSetup?> FindJoyChromiumSetupAsync(bool arm64, CancellationToken ct = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(CheckTimeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{JoyChromium.Repository}/releases?per_page=10");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Http.SendAsync(request, timeout.Token);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
        return JoyChromium.PickSetup(doc.RootElement, arm64);
    }

    internal static Task<StagedDownload> DownloadAsync(string repository, ReleaseAsset asset,
        IProgress<double>? progress, CancellationToken ct) =>
        StagedDownload.FetchAsync(Http, repository, asset, progress, ct);
}
