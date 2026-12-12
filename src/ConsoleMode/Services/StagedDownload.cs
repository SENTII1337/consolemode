using System.Net.Http;

namespace ConsoleMode.Services;

/// <summary>A unique directory for each verified download. A failed or cancelled
/// attempt only removes its own file. Ownership can pass to an installer at exit.</summary>
internal sealed class StagedDownload : IDisposable
{
    internal string Folder { get; }
    internal string FilePath { get; }
    private bool _created;
    private bool _handedOff;

    private StagedDownload(string name)
    {
        Folder = Directory.CreateTempSubdirectory("ConsoleModeUpdate-").FullName;
        FilePath = Path.Combine(Folder, name);
    }

    internal static async Task<StagedDownload> FetchAsync(HttpClient client, string repo, ReleaseAsset asset,
        IProgress<double>? progress, CancellationToken token, TimeSpan? idleLimit = null)
    {
        token.ThrowIfCancellationRequested();
        if (!ReleaseAsset.IsDownload(asset.Url, repo, asset.Name)
            || !UpdateIntegrity.IsValidSha256Digest(asset.Digest) || asset.Size is < 0 or > ReleaseAsset.MaxBytes)
            throw new InvalidDataException(LocalizationService.Get("UpdateAssetMissing"));

        var download = new StagedDownload(asset.Name);
        try
        {
            await download.CopyAsync(client, asset, progress, token, idleLimit ?? TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            if (!await UpdateIntegrity.VerifyFileAsync(download.FilePath, asset.Digest, token).ConfigureAwait(false))
                throw new InvalidDataException(LocalizationService.Get("UpdateHashMismatch"));
            token.ThrowIfCancellationRequested();
            progress?.Report(1);
            return download;
        }
        catch
        {
            download.Dispose();
            throw;
        }
    }

    private async Task CopyAsync(HttpClient client, ReleaseAsset asset, IProgress<double>? progress,
        CancellationToken token, TimeSpan idleLimit)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(token);
        stall.CancelAfter(idleLimit);
        try
        {
            using var response = await client.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, stall.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException(LocalizationService.Get("UpdateAssetMissing"));

            var length = response.Content.Headers.ContentLength;
            if (length is <= 0 or > ReleaseAsset.MaxBytes || (asset.Size > 0 && length.HasValue && length != asset.Size))
                throw SizeError();
            var expected = asset.Size > 0 ? asset.Size : length.GetValueOrDefault();
            var limit = expected > 0 ? expected : ReleaseAsset.MaxBytes;
            await using var source = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
            await using var target = new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            _created = true;
            var buffer = new byte[81920];
            long done = 0;
            var lastPercent = 0;
            while (true)
            {
                var read = await source.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
                if (read == 0) break;
                if (read > limit - done) throw SizeError();
                stall.CancelAfter(idleLimit);
                await target.WriteAsync(buffer.AsMemory(0, read), stall.Token).ConfigureAwait(false);
                done += read;
                // Progress<T> can post to the UI thread. Report at most once per percent,
                // and reserve 100% for the completed digest check.
                if (progress is null || expected == 0) continue;
                var percent = (int)(done * 100 / expected);
                if (percent > lastPercent && percent < 100)
                {
                    progress.Report(percent / 100d);
                    lastPercent = percent;
                }
            }
            if (done == 0 || (expected > 0 && done != expected)) throw SizeError();
        }
        catch (OperationCanceledException) when (stall.IsCancellationRequested && !token.IsCancellationRequested)
        {
            throw new TimeoutException(LocalizationService.Get("UpdateDownloadStalled"));
        }
    }

    private static InvalidDataException SizeError() => new(LocalizationService.Get("UpdateDownloadSize"));

    public void HandOff() => _handedOff = true;

    public void Dispose()
    {
        if (_handedOff) return;
        try
        {
            if (_created) File.Delete(FilePath);
            Directory.Delete(Folder, recursive: false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
