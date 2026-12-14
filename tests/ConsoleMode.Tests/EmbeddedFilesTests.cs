using System.Security.Cryptography;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class EmbeddedFilesTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-assets-").FullName;
    private string Tool => Path.Combine(_dir, "tools", "rtss-cli.exe");
    private static readonly byte[] Contents = "expected test content"u8.ToArray();
    private static readonly string Hash = Convert.ToHexString(SHA256.HashData(Contents));

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_good_copy_is_reused_without_writes_or_an_embedded_executable()
    {
        using var resource = new MemoryStream(Contents);
        Assert.True(EmbeddedFiles.EnsureTool(Tool, resource, Hash));
        File.SetLastWriteTimeUtc(Tool, DateTime.UtcNow.AddDays(-1));
        var saved = File.GetLastWriteTimeUtc(Tool);
        Assert.True(EmbeddedFiles.EnsureTool(Tool, null, Hash));
        Assert.Equal(saved, File.GetLastWriteTimeUtc(Tool));
        Assert.Equal(Contents, File.ReadAllBytes(Tool));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Tool)!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(21)] // same length as the original
    public void A_damaged_copy_is_repaired_and_the_previous_bytes_are_kept(int length)
    {
        var folder = Directory.CreateDirectory(Path.GetDirectoryName(Tool)!);
        var damaged = new byte[length];
        File.WriteAllBytes(Tool, damaged);
        using var source = new MemoryStream(Contents);
        Assert.True(EmbeddedFiles.EnsureTool(Tool, source, Hash));
        Assert.Equal(Contents, File.ReadAllBytes(Tool));
        var previous = Assert.Single(folder.GetFiles("*.bak-*"));
        Assert.Equal(damaged, File.ReadAllBytes(previous.FullName));
        Assert.Empty(folder.GetFiles("*.tmp"));
    }

    [Fact]
    public void A_mismatched_download_or_unbundled_helper_does_not_replace_or_run_anything()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Tool)!);
        File.WriteAllText(Tool, "local copy");
        using var wrong = new MemoryStream("unexpected"u8.ToArray());
        Assert.False(EmbeddedFiles.EnsureTool(Tool, wrong, Hash));
        Assert.False(EmbeddedFiles.EnsureTool(Tool, null, Hash));
        Assert.Equal("local copy", File.ReadAllText(Tool));
        Assert.False(EmbeddedFiles.IsVerifiedCli(Tool));
        Assert.Throws<InvalidDataException>(() => EmbeddedFiles.RunCli(Tool, []));
    }

    [Fact]
    public void A_file_changed_after_detection_is_checked_again_and_released()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Tool)!);
        File.WriteAllBytes(Tool, Contents);
        using (var verified = EmbeddedFiles.OpenVerified(Tool, Hash))
        {
            Assert.NotNull(verified);
            if (OperatingSystem.IsWindows())
                Assert.Throws<IOException>(() => File.WriteAllText(Tool, "changed"));
        }
        File.WriteAllText(Tool, "changed");
        Assert.Null(EmbeddedFiles.OpenVerified(Tool, Hash));
        File.Delete(Tool);
        Assert.False(File.Exists(Tool));
    }

    [Fact]
    public void A_failed_binary_write_cannot_publish_half_a_resource()
    {
        var path = Path.Combine(_dir, "asset");
        File.WriteAllText(path, "original");
        Assert.Throws<IOException>(() => AtomicFile.Write(path, stream =>
        {
            stream.WriteByte(1);
            throw new IOException("interrupted");
        }));
        Assert.Equal("original", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void A_truncated_icon_is_repaired_and_a_blocked_tool_directory_is_optional()
    {
        var path = Path.Combine(_dir, "icon.ico");
        File.WriteAllText(path, "");
        Assert.Equal(path, EmbeddedFiles.ExtractIcon(path));
        Assert.True(new FileInfo(path).Length > 6);
        Assert.Equal(path, EmbeddedFiles.ExtractIcon(path));
        Assert.Single(Directory.GetFiles(_dir, "*.bak-*"));
        var original = File.ReadAllBytes(path);
        File.WriteAllBytes(path, new byte[original.Length]);
        Assert.Equal(path, EmbeddedFiles.ExtractIcon(path));
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Null(EmbeddedFiles.ExtractIcon(Path.Combine(path, "icon.ico")));
        Assert.False(EmbeddedFiles.IsVerifiedCli(EmbeddedFiles.ResolveRtssCli(path, _dir)));
    }
}
