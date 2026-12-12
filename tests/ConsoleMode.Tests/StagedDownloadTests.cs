using System.Net;
using System.Security.Cryptography;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class StagedDownloadTests
{
    private const string Name = "ConsoleMode-Portable-x64.exe";
    private const string Url = "https://github.com/" + ReleaseAsset.AppRepository + "/releases/download/v1/" + Name;
    private static readonly byte[] Content = "isolated test data without executable content"u8.ToArray();
    private static ReleaseAsset Asset(byte[]? bytes = null) =>
        new(Name, Url, "sha256:" + Convert.ToHexString(SHA256.HashData(bytes ?? Content)), (bytes ?? Content).Length);

    private sealed class Reply(Func<HttpContent> body, bool https = true) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (!https) request.RequestUri = new Uri("http://example.invalid/");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body(), RequestMessage = request });
        }
    }

    private sealed class Chunks(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) =>
            base.ReadAsync(buffer[..1], token);
    }

    private sealed class Waiting : MemoryStream
    {
        public override bool CanSeek => false;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            await Task.Delay(Timeout.Infinite, token);
            return 0;
        }
    }

    private sealed class ProgressLog : IProgress<double>
    {
        public List<double> Values { get; } = [];
        public void Report(double value) => Values.Add(value);
    }

    private static Task<StagedDownload> Fetch(HttpClient client, ReleaseAsset asset,
        IProgress<double>? progress = null, CancellationToken token = default, TimeSpan? idle = null) =>
        StagedDownload.FetchAsync(client, ReleaseAsset.AppRepository, asset, progress, token, idle);

    [Fact]
    public async Task Parallel_attempts_use_distinct_directories_and_dispose_only_their_own_files()
    {
        using var client = new HttpClient(new Reply(() => new ByteArrayContent(Content)));
        using var a = await Fetch(client, Asset());
        using var b = await Fetch(client, Asset());
        Assert.NotEqual(a.Folder, b.Folder);
        Assert.Equal(Content, await File.ReadAllBytesAsync(a.FilePath));
        a.Dispose();
        Assert.False(Directory.Exists(a.Folder));
        Assert.True(File.Exists(b.FilePath));
        b.Dispose();
        Assert.False(Directory.Exists(b.Folder));
    }

    [Fact]
    public async Task A_fragmented_download_does_not_flood_the_UI_with_progress_callbacks()
    {
        var data = new byte[10000];
        using var client = new HttpClient(new Reply(() => new StreamContent(new Chunks(data))));
        var log = new ProgressLog();
        using var package = await Fetch(client, Asset(data), log);
        Assert.Equal(100, log.Values.Count);
        Assert.Equal(1d, log.Values[^1]);
        Assert.Equal(log.Values.Order(), log.Values);
        Assert.Equal(log.Values.Count, log.Values.Distinct().Count());
    }

    [Fact]
    public async Task A_mismatched_hash_is_never_reported_as_complete()
    {
        using var client = new HttpClient(new Reply(() => new ByteArrayContent(new byte[Content.Length])));
        var log = new ProgressLog();
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(client, Asset(), log));
        Assert.DoesNotContain(1d, log.Values);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task Detects_short_and_overlong_bodies_even_without_content_length(int difference)
    {
        using var client = new HttpClient(new Reply(() => new StreamContent(new Chunks(Content))));
        var asset = Asset();
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(client, asset with { Size = asset.Size + difference }));
    }

    [Fact]
    public async Task Metadata_and_redirect_are_checked_before_accepting_content()
    {
        var handler = new Reply(() => new ByteArrayContent(Content), https: false);
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(client, Asset() with { Url = "https://example.invalid" }));
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(client, Asset() with { Digest = "bad" }));
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(client, Asset() with { Size = ReleaseAsset.MaxBytes + 1 }));
        Assert.Equal(0, handler.Calls);
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(client, Asset()));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Missing_size_uses_the_header_or_the_limit_and_the_digest()
    {
        using var client = new HttpClient(new Reply(() => new StreamContent(new Chunks(Content))));
        using var result = await Fetch(client, Asset() with { Size = 0 });
        Assert.Equal(Content, await File.ReadAllBytesAsync(result.FilePath));
        using var tooLarge = new HttpClient(new Reply(() =>
        {
            var content = new ByteArrayContent(Content);
            content.Headers.ContentLength = ReleaseAsset.MaxBytes + 1;
            return content;
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => Fetch(tooLarge, Asset() with { Size = 0 }));
    }

    [Fact]
    public async Task Caller_cancellation_and_network_timeout_are_distinct()
    {
        using var client = new HttpClient(new Reply(() => new StreamContent(new Waiting())));
        await Assert.ThrowsAsync<TimeoutException>(() => Fetch(client, Asset(), idle: TimeSpan.FromMilliseconds(100)));
        using var stop = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Fetch(client, Asset(), token: stop.Token));
    }

    [Fact]
    public void Portable_update_paths_are_passed_as_data_instead_of_inserting_them_into_the_script()
    {
        const string folder = @"D:\Gry i konsole\Łódź 100% !próba!";
        const string exe = folder + @"\Console & TV.exe";
        const string file = folder + @"\pobrane\pakiet.exe";
        var info = PortableUpdate.StartInfo(folder, file, exe);
        Assert.Equal(folder, info.WorkingDirectory);
        Assert.Equal(exe, info.Environment["CM_EXE"]);
        Assert.Equal(file, info.Environment["CM_FILE"]);
        Assert.False(info.UseShellExecute);
        Assert.DoesNotContain(folder, info.Arguments);
        Assert.DoesNotContain(folder, PortableUpdate.Script);
        Assert.All(PortableUpdate.Script, c => Assert.True(char.IsAscii(c)));
        Assert.Contains("/v:off", info.Arguments);
    }
}
