using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class LogFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ConsoleMode.Log.").FullName;
    private string PathName => Path.Combine(_folder, "sample.log");

    [Fact]
    public void Log_is_private_on_disk_before_any_report_is_generated()
    {
        LogFile.Append(PathName, @"C:\Users\PrivateUser\Desktop\app.exe token=not-for-disk" +
            "\r\nAuthorization: Bearer confidential\r\n-----BEGIN PRIVATE KEY-----\nsecret-body\n-----END PRIVATE KEY-----");
        var stored = File.ReadAllText(PathName);
        foreach (var secret in new[] { "PrivateUser", "app.exe", "not-for-disk", "confidential", "secret-body" })
            Assert.DoesNotContain(secret, stored);
        Assert.Contains("redacted", stored);
    }

    [Fact]
    public void Normal_appends_preserve_order_and_unicode()
    {
        Assert.Empty(LogFile.RecentLines(PathName, 50));
        LogFile.Append(PathName, "Zażółć gęślą jaźń");
        LogFile.Append(PathName, "電視 🎮");
        Assert.Equal(["Zażółć gęślą jaźń", "電視 🎮"], LogFile.RecentLines(PathName, 50));
        Assert.Equal(["電視 🎮"], LogFile.RecentLines(PathName, 1));
    }

    [Fact]
    public void Rotation_preserves_the_last_thousand_lines_and_the_triggering_message()
    {
        File.WriteAllText(PathName, new string('x', LogFile.MaxBytes) + "\n");
        File.AppendAllLines(PathName, Enumerable.Range(1, 1500).Select(i => "old " + i));
        LogFile.Append(PathName, "new");
        var lines = File.ReadAllLines(PathName);
        Assert.Equal(LogFile.KeepLines, lines.Length);
        Assert.Equal("old 502", lines[0]);
        Assert.Equal("old 1500", lines[^2]);
        Assert.Equal("new", lines[^1]);
        Assert.Single(Directory.GetFiles(_folder));
        LogFile.Append(PathName, "next");
        Assert.Equal(["new", "next"], LogFile.RecentLines(PathName, 2));
    }

    [Fact]
    public void Byte_limit_also_applies_to_long_multibyte_entries()
    {
        var line = string.Concat(Enumerable.Repeat("🎮Ł", 2000));
        File.WriteAllLines(PathName, Enumerable.Repeat(line, 64));
        LogFile.Append(PathName, "done");
        Assert.InRange(new FileInfo(PathName).Length, 1, LogFile.KeepBytes);
        var lines = File.ReadAllLines(PathName);
        Assert.True(lines.Length > 1);
        Assert.All(lines[..^1], s => Assert.Equal(line, s));
        Assert.Equal("done", lines[^1]);
    }

    [Fact]
    public void An_oversized_unterminated_old_line_cannot_block_rotation()
    {
        File.WriteAllText(PathName, new string('X', LogFile.MaxBytes * 2));
        LogFile.Append(PathName, "after crash");
        Assert.Equal(["after crash"], File.ReadAllLines(PathName));
    }

    [Fact]
    public void A_capped_message_never_splits_a_surrogate_pair()
    {
        var input = new string('a', LogFile.MaxLineLength - 2) + "🎮Message";
        LogFile.Append(PathName, input);
        var line = Assert.Single(File.ReadAllLines(PathName));
        Assert.True(line.Length <= LogFile.MaxLineLength);
        Assert.EndsWith("…", line);
        Assert.DoesNotContain("\uFFFD", line);
    }

    [Theory]
    [InlineData("a\nb\nc\n", "b\nc\n")]
    [InlineData("a\nb\nc", "b\nc")]
    [InlineData("a\r\nb\r\nc\r\n", "b\r\nc\r\n")]
    [InlineData("a\rb\rc", "b\rc")]
    [InlineData("a\n\nc\n", "\nc\n")]
    [InlineData("", "")]
    [InlineData("\uFEFFfirst\nsecond", "first\nsecond")]
    public void Last_two_lines_keep_their_terminators(string original, string expected)
    {
        File.WriteAllText(PathName, original);
        Assert.Equal(expected, LogFile.ReadTail(PathName, 2, 1024));
    }

    [Fact]
    public void A_byte_boundary_keeps_the_first_complete_line_and_skips_a_partial_one()
    {
        const string end = "🎮\nlast\n";
        File.WriteAllText(PathName, "first\n" + end);
        var limit = Encoding.UTF8.GetByteCount(end);
        Assert.Equal(end, LogFile.ReadTail(PathName, 20, limit));
        Assert.Equal("last\n", LogFile.ReadTail(PathName, 20, limit - 1));
        Assert.Empty(LogFile.ReadTail(PathName, 20, 2));
        Assert.Empty(LogFile.ReadTail(PathName, 0, 100));
        Assert.Empty(LogFile.ReadTail(PathName, 50, 0));
    }

    [Fact]
    public void A_diagnostics_reader_cannot_lose_new_messages_or_prevent_the_next_rotation()
    {
        File.WriteAllText(PathName, new string('x', LogFile.MaxBytes) + "\nold\n");
        using (var reader = File.Open(PathName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            LogFile.Append(PathName, "new");
            Assert.Equal(["old", "new"], LogFile.RecentLines(PathName, 50));
            Assert.Equal((int)'x', reader.ReadByte());
        }
        LogFile.Append(PathName, "next");
        Assert.Equal(["old", "new", "next"], File.ReadAllLines(PathName));
        Assert.Single(Directory.GetFiles(_folder));
    }

    public void Dispose() => Directory.Delete(_folder, true);
}
