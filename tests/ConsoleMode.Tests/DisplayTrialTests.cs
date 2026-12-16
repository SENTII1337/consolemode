using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class DisplayTrialTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"consolemode-{Guid.NewGuid():N}.json");
    private static SavedDisplayMode Mode(int hz) => new() { Width = 1920, Height = 1080, Frequency = hz };
    private static DisplayReading Reading(int rate, bool? hdr = false) =>
        new("stable", "path", Mode(rate), hdr, new() { Width = 1920, Height = 1080 });
    private DisplayReading _now = Reading(60);
    private readonly List<(int? Hz, bool? Hdr, bool Persist)> _writes = [];
    private readonly List<Exception> _errors = [];
    private void Apply(SavedDisplayMode? mode, bool? hdr, bool persist)
    {
        _writes.Add((mode?.Frequency, hdr, persist));
        _now = _now with { Mode = mode ?? _now.Mode, Hdr = hdr ?? _now.Hdr };
    }

    [Fact]
    public void Standalone_mode_is_checkpointed_and_only_persisted_after_a_positive_response()
    {
        var trial = DisplayTrial.Plan(_now, Mode(120), true);
        var decision = trial.Run(() => _now, (mode, hdr, persist) =>
        {
            Assert.True(File.Exists(_file));
            Apply(mode, hdr, persist);
        }, bounds => { Assert.Single(_writes); return bounds.Width == 1920; }, _errors.Add, _file, default);
        Assert.Equal(DisplayDecision.Accepted, decision);
        Assert.Equal([(120, true, false), (120, null, true)], _writes);
        Assert.Empty(_errors);
        Assert.False(File.Exists(_file));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Timeout_and_emergency_stop_restore_without_persisting(bool cancel)
    {
        using var cts = new CancellationTokenSource();
        var decision = DisplayTrial.Plan(_now, Mode(120), true).Run(() => _now, Apply,
            _ => { if (cancel) cts.Cancel(); return cancel; }, _errors.Add, _file, cts.Token);
        Assert.Equal(DisplayDecision.Reverted, decision);
        Assert.Equal([(120, true, false), (60, false, false)], _writes);
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void A_partial_write_is_reverted_even_if_the_driver_returned_a_different_mode()
    {
        var decision = DisplayTrial.Plan(_now, Mode(120), null).Run(() => _now, (mode, hdr, persist) =>
        {
            Apply(mode, hdr, persist);
            if (_writes.Count == 1) { _now = Reading(90); throw new IOException(); }
        }, _ => throw new Exception(), _errors.Add, null, default);
        Assert.Equal(DisplayDecision.Failed, decision);
        Assert.Equal(60, _now.Mode.Frequency);
        Assert.IsType<IOException>(Assert.Single(_errors));
    }

    [Fact]
    public void Replacement_device_is_never_written_and_the_pending_file_can_retry_after_reconnect()
    {
        var trial = DisplayTrial.Plan(_now, Mode(120), true);
        var decision = trial.Run(() => _now, Apply, _ => { _now = _now with { Path = "another" }; return false; },
            _errors.Add, _file, default);
        Assert.Equal(DisplayDecision.Pending, decision);
        Assert.False(DisplayTrial.Recover(_file, _ => _now, (_, mode, hdr, persist) => Apply(mode, hdr, persist)));
        Assert.True(File.Exists(_file));
        Assert.Single(_writes);
        _now = Reading(120, true);
        Assert.True(DisplayTrial.Recover(_file, _ => _now, (_, mode, hdr, persist) => Apply(mode, hdr, persist)));
        Assert.Equal(60, _now.Mode.Frequency);
        Assert.False(_now.Hdr);
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void Existing_pending_checkpoint_is_never_overwritten_or_deleted_on_start()
    {
        var trial = DisplayTrial.Plan(_now, Mode(120), null);
        var saved = System.Text.Json.JsonSerializer.Serialize(trial);
        File.WriteAllText(_file, saved);
        Assert.Equal(DisplayDecision.Failed, trial.Run(() => _now, Apply, _ => true, _errors.Add, _file, default));
        Assert.Empty(_writes);
        Assert.Equal(saved, File.ReadAllText(_file));
    }

    [Fact]
    public void A_later_manual_resolution_is_kept_on_rejection()
    {
        var trial = DisplayTrial.Plan(_now, Mode(120), true);
        Assert.Equal(DisplayDecision.Reverted, trial.Run(() => _now, Apply, _ =>
        {
            _now = Reading(144, true);
            return false;
        }, _errors.Add, _file, default));
        Assert.Equal(144, _now.Mode.Frequency);
        Assert.False(_now.Hdr);
        Assert.Equal((null, false, false), _writes.Last());
    }

    [Fact]
    public void Recovery_knows_if_a_confirmed_persistent_write_was_interrupted()
    {
        var trial = DisplayTrial.Plan(_now, Mode(120), null);
        string? duringWrite = null;
        trial.Run(() => _now, (mode, hdr, persist) =>
        {
            Apply(mode, hdr, persist);
            if (persist) duringWrite = File.ReadAllText(_file);
        }, _ => true, _errors.Add, _file, default);
        Assert.NotNull(duringWrite);
        File.WriteAllText(_file, duringWrite);
        Assert.True(DisplayTrial.Recover(_file, _ => _now, (_, mode, hdr, persist) => Apply(mode, hdr, persist)));
        Assert.Equal((60, null, true), _writes[^1]);
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void Oversized_recovery_never_queries_or_changes_a_display()
    {
        File.WriteAllText(_file, new string('x', 32 * 1024 + 1));
        Assert.Throws<RecoveryFile.TooLargeException>(() =>
            DisplayTrial.Recover(_file, _ => throw new Exception(), (_, _, _, _) => throw new Exception()));
        Assert.True(File.Exists(_file));
    }

    [Fact]
    public void Persistent_rollback_still_keeps_a_new_user_selection()
    {
        var entry = DisplayTrial.Plan(_now, Mode(120), null) with { Persisting = true };
        File.WriteAllText(_file, System.Text.Json.JsonSerializer.Serialize(entry));
        Assert.True(DisplayTrial.Recover(_file, _ => Reading(144), (_, _, _, _) => throw new Exception()));
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void A_malformed_checkpoint_with_no_change_cannot_authorize_an_HDR_write()
    {
        var invalid = new DisplayTrial("stable", "path", null, true, null, true);
        File.WriteAllText(_file, System.Text.Json.JsonSerializer.Serialize(invalid));
        Assert.Throws<InvalidDataException>(() =>
            DisplayTrial.Recover(_file, _ => _now, (_, mode, hdr, persist) => Apply(mode, hdr, persist)));
        Assert.Empty(_writes);
        Assert.True(File.Exists(_file));
    }

    [Fact]
    public void Unchanged_or_unsupported_options_never_write()
    {
        Assert.Throws<InvalidOperationException>(() => DisplayTrial.Plan(Reading(60, null), null, true));
        Assert.Throws<InvalidOperationException>(() => DisplayTrial.Plan(_now, new(), null));
        var trial = DisplayTrial.Plan(_now, Mode(60), false);
        Assert.Equal(DisplayDecision.Unchanged, trial.Run(() => _now, Apply, _ => true, _errors.Add, null, default));
        Assert.Empty(_writes);
    }

    [Fact]
    public void Profile_undo_ignores_only_fields_that_changed_after_the_profile_was_applied()
    {
        var before = new GameBaseline { Mode = Mode(60), Hdr = false, AudioDefaults = new("desk", "desk", "desk") };
        var all = GameProfiles.Track(before, new() { Mode = Mode(120), Hdr = true, FpsLimit = 60, AudioDeviceId = "tv" });
        Assert.Equal(all, GameProfiles.StillOwned(before, Reading(120, true), 60, "tv"));
        Assert.Equal(ProfileFields.Hdr | ProfileFields.Audio, GameProfiles.StillOwned(before, Reading(144, true), 90, "tv"));
        Assert.Equal(ProfileFields.Mode, GameProfiles.StillOwned(before, Reading(120, false), 90, "new"));
        Assert.Equal(ProfileFields.None, GameProfiles.StillOwned(before, null, 90, "new"));
        Assert.Equal(all, before.Overrides);
    }

    public void Dispose() => File.Delete(_file);
}
