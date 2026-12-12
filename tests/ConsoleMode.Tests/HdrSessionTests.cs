using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class HdrSessionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-hdr-").FullName;
    private string Journal => Path.Combine(_dir, "hdr_backup.json");
    private HdrDisplay[] _displays = [new("DISPLAY3", "device-tv"), new("DISPLAY1", "device-desk")];
    private bool? _state;
    private readonly List<(HdrDisplay Target, bool On)> _writes = [];

    private HdrSession NewSession() => new(Journal, () => _displays, _ => _state, (target, enabled) =>
    {
        Assert.True(File.Exists(Journal));
        _writes.Add((target, enabled));
        _state = enabled;
    });

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void First_change_refuses_a_reused_display_number_before_creating_a_journal()
    {
        _state = false;
        var session = NewSession();
        Assert.Throws<InvalidOperationException>(() => session.Set("DISPLAY3", true, "device-desk"));
        Assert.Empty(_writes);
        Assert.False(File.Exists(Journal));
        session.Set("DISPLAY3", true, "DEVICE-TV");
        Assert.Single(_writes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recovery_follows_the_original_device_after_windows_renumbers_it(bool original)
    {
        _state = original;
        NewSession().Set("DISPLAY3", !original);
        _displays = [new("DISPLAY3", "device-desk"), new("DISPLAY1", "DEVICE-TV")];
        NewSession().Restore();
        Assert.Equal((_displays[1], original), _writes[1]);
        Assert.Equal(original, _state);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void No_actual_change_does_not_create_a_backup()
    {
        _state = true;
        NewSession().Set("DISPLAY3", true);
        Assert.False(File.Exists(Journal));
        Assert.Empty(_writes);
    }

    [Fact]
    public void Manual_and_profile_toggles_undo_the_backup_when_the_original_is_back()
    {
        _state = false;
        var session = NewSession();
        session.Set("DISPLAY3", true);
        Assert.False(session.Original);
        session.Set("DISPLAY3", true);
        Assert.Single(_writes);
        session.Set("DISPLAY3", false);
        Assert.Null(session.Original);
        Assert.False(File.Exists(Journal));
        _state = true;
        session.Restore();
        Assert.True(_state);
        Assert.Equal(2, _writes.Count);
    }

    [Fact]
    public void Reused_number_cannot_target_another_device_or_overwrite_a_pending_backup()
    {
        _state = false;
        var active = NewSession();
        active.Set("DISPLAY3", true);
        var original = File.ReadAllText(Journal);
        _displays = [new("DISPLAY3", "device-desk")];
        Assert.Throws<InvalidOperationException>(() => active.Set("DISPLAY3", false));
        var restarted = NewSession();
        Assert.Throws<InvalidOperationException>(restarted.Restore);
        Assert.Throws<InvalidOperationException>(() => restarted.Set("DISPLAY3", true));
        Assert.Equal(original, File.ReadAllText(Journal));
        Assert.Single(_writes);
        _displays = [new("DISPLAY4", "device-tv")];
        restarted.Restore();
        Assert.False(File.Exists(Journal));
        Assert.False(_state);
    }

    [Fact]
    public void A_missing_identity_or_cloned_source_is_not_guessed()
    {
        _state = false;
        _displays = [new("DISPLAY3", "")];
        Assert.Throws<InvalidOperationException>(() => NewSession().Set("DISPLAY3", true));
        _displays = [new("DISPLAY3", "tv"), new("DISPLAY3", "monitor")];
        Assert.Throws<InvalidOperationException>(() => NewSession().Set("DISPLAY3", true));
        _displays = [new("DISPLAY3", "tv"), new("DISPLAY4", "tv")];
        Assert.Throws<InvalidOperationException>(() => NewSession().Set("DISPLAY3", true));
        Assert.Empty(_writes);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Unsupported_or_unreadable_hdr_is_not_assumed_off()
    {
        _state = null;
        Assert.Throws<InvalidOperationException>(() => NewSession().Set("DISPLAY3", true));
        Assert.False(File.Exists(Journal));
        _state = false;
        NewSession().Set("DISPLAY3", true);
        _state = null;
        Assert.Throws<InvalidOperationException>(() => NewSession().Restore());
        Assert.True(File.Exists(Journal));
        Assert.Single(_writes);
    }

    [Fact]
    public void An_unconfirmed_write_preserves_the_original_for_a_restart()
    {
        _state = true;
        var session = new HdrSession(Journal, () => _displays, _ => _state, (_, target) =>
        {
            _state = target;
            throw new IOException();
        });
        Assert.Throws<IOException>(() => session.Set("DISPLAY3", false));
        Assert.True(File.Exists(Journal));
        NewSession().Restore();
        Assert.True(_state);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Failed_disk_write_or_invalid_backup_cannot_apply_hdr()
    {
        _state = false;
        var session = new HdrSession(Path.Combine(_dir, "missing", "backup.json"),
            () => _displays, _ => _state, (target, enabled) => _writes.Add((target, enabled)));
        Assert.Throws<DirectoryNotFoundException>(() => session.Set("DISPLAY3", true));
        File.WriteAllText(Journal, "{}");
        Assert.Throws<JsonException>(() => NewSession().Restore());
        File.WriteAllText(Journal, """{"Owner":"other","DevicePath":"device-tv","Enabled":true}""");
        Assert.Throws<InvalidDataException>(() => NewSession().Restore());
        Assert.True(File.Exists(Journal));
        Assert.Empty(_writes);
    }
}
