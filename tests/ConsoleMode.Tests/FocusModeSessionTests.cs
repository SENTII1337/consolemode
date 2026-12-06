using System.Text.Json.Nodes;
using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class FocusModeSessionTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cm-focus-" + Guid.NewGuid().ToString("N"));
    private string Journal => Path.Combine(_directory, "focus_mode_backup.json");

    public FocusModeSessionTests() => Directory.CreateDirectory(_directory);
    public void Dispose() => Directory.Delete(_directory, recursive: true);
    private FocusModeSession Create(FakeProfiles profiles) => new(Journal, profiles);

    [Fact]
    public void Existing_configs_enable_quiet_mode_and_explicit_opt_out_survives_monitor_resolution_and_json()
    {
        Assert.True(new AppConfig().FocusModeEnabled);
        var existing = JsonSerializer.Deserialize<AppConfig>("{}")!;
        Assert.True(existing.FocusModeEnabled);
        existing.FocusModeEnabled = false;
        var resolved = existing.WithMonitors("TV", [], new());
        Assert.False(JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(resolved))!.FocusModeEnabled);
    }

    [Theory]
    [InlineData(FocusModeProfiles.Unrestricted)]
    [InlineData(FocusModeProfiles.PriorityOnly)]
    public void Suppression_saves_before_write_and_restores_the_exact_previous_mode(string original)
    {
        var profiles = new FakeProfiles(original) { BeforeWrite = () => Assert.True(File.Exists(Journal)) };
        var session = Create(profiles);
        session.Prepare();
        Assert.Equal(FocusModeProfiles.AlarmsOnly, profiles.Current);
        Assert.True(session.HasBackup);
        session.Restore();
        Assert.Equal(original, profiles.Current);
        Assert.False(session.HasBackup);
    }

    [Fact]
    public void Existing_alarms_only_is_not_owned_or_disabled_on_return()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.AlarmsOnly);
        var session = Create(profiles);
        session.Prepare();
        session.Restore();
        Assert.Equal(FocusModeProfiles.AlarmsOnly, profiles.Current);
        Assert.Equal(0, profiles.Writes);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Duplicate_prepare_keeps_the_original_backup_and_does_not_reapply_after_manual_change()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted);
        var session = Create(profiles);
        session.Prepare();
        var backup = File.ReadAllText(Journal);
        profiles.Current = FocusModeProfiles.PriorityOnly;
        session.Prepare();
        Assert.Equal(backup, File.ReadAllText(Journal));
        Assert.Equal(FocusModeProfiles.PriorityOnly, profiles.Current);
        Assert.Equal(1, profiles.Writes);
        session.Restore();
        Assert.Equal(FocusModeProfiles.PriorityOnly, profiles.Current);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void A_manually_disabled_mode_is_preserved_instead_of_restoring_an_old_priority_mode()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.PriorityOnly);
        var session = Create(profiles);
        session.Prepare();
        profiles.Current = FocusModeProfiles.Unrestricted;
        session.Restore();
        Assert.Equal(FocusModeProfiles.Unrestricted, profiles.Current);
        Assert.Equal(1, profiles.Writes);
    }

    [Fact]
    public void A_new_process_recovers_a_crash_without_the_display_journal()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.PriorityOnly);
        Create(profiles).Prepare();
        Create(profiles).Restore();
        Assert.Equal(FocusModeProfiles.PriorityOnly, profiles.Current);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Failed_apply_after_a_shell_side_effect_rolls_back_to_the_original()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted) { FailAfterWrite = 1 };
        Assert.Throws<IOException>(() => Create(profiles).Prepare());
        Assert.Equal(FocusModeProfiles.Unrestricted, profiles.Current);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Failed_restore_keeps_the_backup_for_a_later_recovery()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted);
        var session = Create(profiles);
        session.Prepare();
        profiles.FailBeforeWrite = true;
        Assert.Throws<IOException>(session.Restore);
        Assert.True(File.Exists(Journal));
        profiles.FailBeforeWrite = false;
        Create(profiles).Restore();
        Assert.Equal(FocusModeProfiles.Unrestricted, profiles.Current);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Unknown_current_profiles_are_never_overwritten()
    {
        var profiles = new FakeProfiles("Future.Windows.Profile");
        Assert.Throws<InvalidOperationException>(() => Create(profiles).Prepare());
        Assert.Equal(0, profiles.Writes);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Apply_requires_shell_readback_not_only_a_successful_set_call()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted) { IgnoreWrites = true };
        Assert.Throws<InvalidOperationException>(() => Create(profiles).Prepare());
        Assert.Equal(FocusModeProfiles.Unrestricted, profiles.Current);
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void A_broken_or_foreign_journal_does_not_restore_arbitrary_settings()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted);
        var session = Create(profiles);
        session.Prepare();
        var backup = JsonNode.Parse(File.ReadAllText(Journal))!;
        backup["owner"] = "OtherProgram";
        File.WriteAllText(Journal, backup.ToJsonString());
        Assert.Throws<InvalidDataException>(session.Restore);
        Assert.Equal(FocusModeProfiles.AlarmsOnly, profiles.Current);
        File.WriteAllText(Journal, "partial JSON");
        Assert.Throws<System.Text.Json.JsonException>(session.Restore);
        Assert.Equal(1, profiles.Writes);
        Assert.True(File.Exists(Journal));
    }

    [Fact]
    public void Journal_failure_prevents_the_shell_setting_from_changing()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted);
        var missingDirectory = Path.Combine(_directory, "missing", "focus.json");
        Assert.Throws<DirectoryNotFoundException>(() => new FocusModeSession(missingDirectory, profiles).Prepare());
        Assert.Equal(0, profiles.Writes);
        Assert.Equal(FocusModeProfiles.Unrestricted, profiles.Current);
    }

    [Fact]
    public void Restore_without_a_backup_does_not_query_or_change_windows()
    {
        var profiles = new FakeProfiles(FocusModeProfiles.Unrestricted) { FailReads = true };
        Create(profiles).Restore();
        Assert.Equal(0, profiles.Writes);
    }

    private sealed class FakeProfiles(string initial) : IFocusModeProfile
    {
        public string Current { get; set; } = initial;
        public int Writes { get; private set; }
        public bool IgnoreWrites { get; init; }
        public bool FailReads { get; init; }
        public bool FailBeforeWrite { get; set; }
        public int FailAfterWrite { get; init; }
        public Action? BeforeWrite { get; init; }
        public string ReadProfile() => FailReads ? throw new IOException() : Current;
        public void SetProfile(string profile)
        {
            BeforeWrite?.Invoke();
            if (FailBeforeWrite) throw new IOException();
            Writes++;
            if (!IgnoreWrites) Current = profile;
            if (FailAfterWrite == Writes) throw new IOException();
        }
    }
}
