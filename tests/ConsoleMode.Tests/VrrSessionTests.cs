using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class VrrSessionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-vrr-").FullName;
    private string Journal => Path.Combine(_dir, "vrr_backup.json");
    private string? _current;
    private int _writes;

    private VrrSession NewSession() => new(Journal, () => _current, (expected, next) =>
    {
        Assert.True(File.Exists(Journal));
        Assert.Equal(_current, expected);
        _writes++;
        _current = next;
    });

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData(null, "VRROptimizeEnable=1;")]
    [InlineData("", "VRROptimizeEnable=1;")]
    [InlineData("Other=4", "VRROptimizeEnable=1;Other=4")]
    [InlineData("Other=4; ", "VRROptimizeEnable=1;Other=4; ")]
    [InlineData("Other=1;VRROptimizeEnable=0;Keep=2;", "Other=1;VRROptimizeEnable=1;Keep=2;")]
    [InlineData(" vRROptimizeEnable = 0 ", " vRROptimizeEnable = 1 ")]
    [InlineData("OtherVRROptimizeEnable=1;", "VRROptimizeEnable=1;OtherVRROptimizeEnable=1;")]
    public void A_crash_restores_the_exact_original_including_a_missing_value(string? before, string enabled)
    {
        _current = before;
        NewSession().Enable();
        Assert.Equal(enabled, _current);
        NewSession().Restore();
        Assert.Equal(before, _current);
        Assert.Equal(2, _writes);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Existing_vrr_needs_no_backup_or_write()
    {
        _current = "Flag=1;VRROptimizeEnable=1;";
        NewSession().Enable();
        NewSession().Restore();
        Assert.Equal(0, _writes);
        Assert.False(File.Exists(Journal));
    }

    [Theory]
    [InlineData(null, "Other=2;VRROptimizeEnable=1;", "Other=2;")]
    [InlineData("Other=2", "VRROptimizeEnable=1;New=3;Other=5", "New=3;Other=5")]
    [InlineData("VRROptimizeEnable=0;", "Test=7;VRROptimizeEnable=1;", "Test=7;VRROptimizeEnable=0;")]
    [InlineData(null, "VRROptimizeEnable=0;", "VRROptimizeEnable=0;")]
    [InlineData("VRROptimizeEnable=0;", null, null)]
    public void Changes_made_by_the_user_during_a_session_survive(string? before, string? during, string? after)
    {
        _current = before;
        NewSession().Enable();
        _current = during;
        NewSession().Restore();
        Assert.Equal(after, _current);
        Assert.False(File.Exists(Journal));
    }

    [Theory]
    [InlineData("VRROptimizeEnable=10;")]
    [InlineData("VRROptimizeEnable;")]
    [InlineData("VRROptimizeEnable=1;VRROptimizeEnable=0;")]
    [InlineData("VRROptimizeEnable=;")]
    public void Ambiguous_flags_are_not_rewritten(string text)
    {
        _current = text;
        Assert.Throws<InvalidDataException>(() => NewSession().Enable());
        Assert.False(File.Exists(Journal));
        Assert.Equal(0, _writes);
    }

    [Fact]
    public void Read_and_write_failures_cannot_destroy_unrelated_settings()
    {
        _current = "Other=9;";
        var unreadable = new VrrSession(Journal, () => throw new IOException(), (_, _) => _writes++);
        Assert.Throws<IOException>(unreadable.Enable);
        Assert.False(File.Exists(Journal));
        NewSession().Enable();
        Assert.Throws<IOException>(unreadable.Restore);
        Assert.True(File.Exists(Journal));
        var ignored = new VrrSession(Journal, () => _current, (_, _) => { });
        Assert.Throws<IOException>(ignored.Restore);
        Assert.True(File.Exists(Journal));
        NewSession().Restore();
        Assert.Equal("Other=9;", _current);
    }

    [Fact]
    public void Failed_backup_prevents_enabling_vrr()
    {
        var session = new VrrSession(Path.Combine(_dir, "missing", "backup.json"), () => null, (_, _) => _writes++);
        Assert.Throws<DirectoryNotFoundException>(session.Enable);
        Assert.Equal(0, _writes);
    }

    [Fact]
    public void Foreign_or_incomplete_backups_are_never_applied_or_replaced()
    {
        _current = "VRROptimizeEnable=1;";
        File.WriteAllText(Journal, "{}");
        Assert.Throws<JsonException>(() => NewSession().Restore());
        File.WriteAllText(Journal, """{"Owner":"other","State":1}""");
        Assert.Throws<InvalidDataException>(() => NewSession().Enable());
        Assert.True(File.Exists(Journal));
        Assert.Equal(0, _writes);
    }
}
