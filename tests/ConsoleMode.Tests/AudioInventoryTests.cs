using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class AudioInventoryTests
{
    [Fact]
    public void A_manual_change_while_both_devices_are_present_is_preserved_per_role()
    {
        var original = new AudioDefaults("speakers", "speakers", "headset");
        var current = new AudioInventory(new("TV", "usb", "tv"), [
            new("tv", "HDMI", "Samsung", true), new("usb", "Headphones", "USB", true)]);
        var expected = AudioDefaults.All("tv");
        Assert.Equal(new("speakers", null, "headset"), original.RestoreTargets(expected, current));
        Assert.Equal(original, original.RestoreTargets(null, current)); // old journal
        Assert.Equal(original, original.RestoreTargets(expected, null));
    }

    [Fact]
    public void Loss_of_HDMI_or_an_inconclusive_read_is_not_a_manual_override()
    {
        var original = new AudioDefaults("speakers", null, "headset");
        var current = new AudioInventory(new("usb", "tv", null), [
            new("tv", "HDMI", "Samsung", false), new("usb", "Headphones", "USB", true)]);
        Assert.Equal(original, original.RestoreTargets(AudioDefaults.All("tv"), current));
    }

    [Fact]
    public void Recovery_knows_the_last_owned_outputs_and_mask_even_after_a_second_crash()
    {
        var journal = new SessionJournal
        {
            BackupAudioDefaults = AudioDefaults.All("pc"),
            SessionAudio = AudioDefaults.All("tv"),
            AudioRestoreTargets = new("pc", null, "pc")
        };
        var read = SessionJournal.Parse(SessionJournal.Serialize(journal))!;
        Assert.Equal(journal.SessionAudio, read.SessionAudio);
        Assert.Equal(journal.AudioRestoreTargets, read.AudioRestoreTargets);
        Assert.Equal("pc", read.BackupAudioDefaults!.Multimedia);
    }

    [Fact]
    public void Two_active_devices_with_the_same_friendly_name_do_not_hide_a_manual_switch()
    {
        var current = new AudioInventory(new("other", "desk", "desk"), [Speakers, Other]);
        Assert.Single(current.Devices);
        Assert.Equal(new(null, "tv", "tv"), AudioDefaults.All("tv").RestoreTargets(Desk, current));
    }

    [Fact]
    public void A_crash_mid_switch_restores_both_old_and_attempted_endpoints_but_keeps_an_outside_choice()
    {
        var journal = new SessionJournal { BackupAudioDefaults = AudioDefaults.All("pc"), SessionAudio = AudioDefaults.All("desk") };
        string? saved = null;
        var proposed = AudioDefaults.All("other");
        Assert.Throws<IOException>(() => journal.ApplyAudioChoice(proposed, () => throw new Exception(),
            () => saved = SessionJournal.Serialize(journal), choice =>
            {
                Assert.Equal(proposed, choice);
                Assert.Equal(proposed, SessionJournal.Parse(saved)!.PendingAudio);
                throw new IOException("second role failed");
            }));
        var recovered = SessionJournal.Parse(saved)!;
        var current = new AudioInventory(new("OTHER", "desk", "manual"), [
            Speakers, Other with { Name = "Headset" }, Speakers with { Id = "manual", Name = "External" }]);
        Assert.Equal(new("pc", "pc", null), recovered.BackupAudioDefaults!.RestoreTargets(
            recovered.SessionAudio, current, recovered.PendingAudio));
        Assert.Equal(AudioDefaults.All("pc"), recovered.BackupAudioDefaults);
    }

    [Fact]
    public void A_failed_audio_checkpoint_makes_no_write_and_a_missing_original_role_is_never_assigned()
    {
        var journal = new SessionJournal { BackupAudioDefaults = new("desk", "desk", null) };
        var all = AudioDefaults.All("tv");
        Assert.Throws<IOException>(() => journal.ApplyAudioChoice(all, () => throw new Exception(),
            () => throw new IOException(), _ => Assert.Fail()));
        Assert.Null(journal.PendingAudio);
        Assert.Null(journal.SessionAudio);
        var confirmed = new AudioDefaults("tv", "tv", null);
        journal.ApplyAudioChoice(all, () => throw new Exception(), () => Assert.Equal(confirmed, journal.PendingAudio),
            targets => Assert.Equal(confirmed, targets));
        Assert.Null(journal.PendingAudio);
        Assert.Equal(confirmed, journal.SessionAudio);
    }

    [Fact]
    public void A_second_choice_preserves_the_partial_first_switch_if_its_own_write_is_interrupted()
    {
        var journal = new SessionJournal
        {
            BackupAudioDefaults = AudioDefaults.All("pc"),
            SessionAudio = AudioDefaults.All("tv"),
            PendingAudio = AudioDefaults.All("first")
        };
        var second = AudioDefaults.All("second");
        Assert.Throws<InvalidOperationException>(() => journal.ApplyAudioChoice(second, () => null,
            () => Assert.Fail(), _ => Assert.Fail()));
        Assert.Throws<InvalidOperationException>(() => journal.ApplyAudioChoice(second, () => new("first", null, "tv"),
            () => Assert.Fail(), _ => Assert.Fail()));
        Assert.Equal(AudioDefaults.All("first"), journal.PendingAudio);
        string? saved = null;
        journal.ApplyAudioChoice(second, () => new("first", "tv", "manual"),
            () => saved = SessionJournal.Serialize(journal), _ => { });
        var inProgress = SessionJournal.Parse(saved)!;
        Assert.Equal(new("first", "tv", "tv"), inProgress.SessionAudio);
        Assert.Equal(second, inProgress.PendingAudio);
        Assert.Null(journal.PendingAudio);
        Assert.Equal(second, journal.SessionAudio);
    }

    [Fact]
    public void A_profile_rollback_keeps_the_receipt_for_roles_it_did_not_write()
    {
        var journal = new SessionJournal { BackupAudioDefaults = AudioDefaults.All("pc"), SessionAudio = AudioDefaults.All("tv") };
        var targets = new AudioDefaults("game", null, "headset");
        journal.ApplyAudioChoice(targets, () => throw new Exception(), () => { }, selected => Assert.Equal(targets, selected));
        Assert.Equal(new("game", "tv", "headset"), journal.SessionAudio);
        var missing = new SessionJournal();
        Assert.Throws<InvalidOperationException>(() => missing.ApplyAudioChoice(targets, () => throw new Exception(),
            () => Assert.Fail(), _ => Assert.Fail()));
    }

    private static readonly AudioEndpoint Speakers = new("desk", "Speakers", "USB", true);
    private static readonly AudioEndpoint Other = Speakers with { Id = "other" };
    private static readonly AudioEndpoint Unplugged = Speakers with { Id = "missing", IsActive = false };
    private static readonly AudioDefaults Desk = new("DESK", "Desk", "headset");

    [Fact]
    public void Menu_selection_requires_the_same_active_endpoint_even_if_the_friendly_name_did_not_change()
    {
        var original = new AudioInventory(Desk, [Speakers]);
        var id = original.Find(original.DefaultId!)!.Value.Id;
        Assert.Equal(original.DefaultId, original.ActiveFriendlyId(id.ToUpperInvariant()));
        Assert.Null(new AudioInventory(Desk, [Other]).ActiveFriendlyId(id));
        Assert.Null(new AudioInventory(Desk, [Speakers with { IsActive = false }]).ActiveFriendlyId(id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Same_friendly_name_never_hides_the_default_endpoint(bool reverse)
    {
        AudioEndpoint[] devices = [Speakers, Other, Unplugged];
        var snapshot = new AudioInventory(Desk, reverse ? devices.Reverse() : devices);
        var speaker = Assert.Single(snapshot.Devices);
        Assert.True(speaker.IsDefault);
        Assert.True(speaker.IsActive);
        Assert.Equal("Speakers (USB)", speaker.Name);
        Assert.Equal(AudioNaming.FriendlyId("USB", "Speakers"), snapshot.DefaultId);
        Assert.Equal("desk", snapshot.Find(snapshot.DefaultId!.ToUpperInvariant())!.Value.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Active_endpoint_beats_unplugged_when_neither_is_the_default(bool reverse)
    {
        AudioEndpoint[] devices = [Other, Unplugged];
        var snapshot = new AudioInventory(Desk, reverse ? devices.Reverse() : devices);
        var speaker = Assert.Single(snapshot.Devices);
        Assert.False(speaker.IsDefault);
        Assert.True(speaker.IsActive);
        Assert.Null(snapshot.DefaultId);
        Assert.Equal("other", snapshot.Find(speaker.FriendlyId)!.Value.Id);
        Assert.Null(snapshot.Find("unknown"));
    }

    [Fact]
    public void Endpoints_are_sorted_and_a_new_inventory_cannot_mutate_an_old_one()
    {
        var original = new AudioInventory(Desk, [Speakers]);
        var tv = new AudioEndpoint("tv", "HDMI", "GPU", true);
        var current = new AudioInventory(AudioDefaults.All("tv"), [Speakers, tv, Unplugged with { Name = "A" }]);
        Assert.Equal(["HDMI (GPU)", "Speakers (USB)", "A (USB)"], current.Devices.Select(x => x.Name));
        Assert.True(Assert.Single(original.Devices).IsDefault);
        Assert.Null(original.Find(current.DefaultId!));
    }

    [Fact]
    public void A_crash_preserves_separate_roles_and_the_old_friendly_id()
    {
        var before = new AudioInventory(Desk, [Speakers]);
        var journal = new SessionJournal { BackupAudioId = before.DefaultId, BackupAudioDefaults = before.Defaults };
        var saved = SessionJournal.Parse(SessionJournal.Serialize(journal))!;
        Assert.Equal(before.DefaultId, saved.BackupAudioId);
        Assert.Equal(Desk, saved.BackupAudioDefaults);
        Assert.Null(SessionJournal.Parse("""{"backupAudioId":"older"}""")!.BackupAudioDefaults);

        var current = new[] { "tv", "tv", "tv" };
        saved.BackupAudioDefaults!.Apply(() => new(current[0], current[1], current[2]), (role, id) => current[role] = id);
        Assert.Equal(["DESK", "Desk", "headset"], current);
    }

    [Fact]
    public void Matching_roles_need_no_writes_or_second_read()
    {
        var reads = 0;
        Desk.Apply(() => { reads++; return new("desk", "DESK", "HEADSET"); }, (_, _) => Assert.Fail());
        Assert.Equal(1, reads);
    }

    [Fact]
    public void A_missing_role_is_not_overwritten_with_the_console_device()
    {
        var role = -1;
        var current = new AudioDefaults("desk", "game", "phone");
        new AudioDefaults(null, "music", null).Apply(() => current, (i, id) =>
        {
            role = i;
            current = current with { Multimedia = id };
        });
        Assert.Equal(1, role);
        Assert.Equal(new("desk", "music", "phone"), current);
        new AudioDefaults(null, null, null).Apply(() => throw new Exception(), (_, _) => Assert.Fail());
    }

    [Fact]
    public void One_unavailable_device_does_not_skip_other_roles_and_retry_only_writes_the_missing_one()
    {
        var current = new[] { "tv", "tv", "tv" };
        AudioDefaults Read() => new(current[0], current[1], current[2]);
        var error = Assert.Throws<AggregateException>(() => Desk.Apply(Read, (role, id) =>
        {
            if (role == 0) throw new IOException("unplugged");
            current[role] = id;
        }));
        Assert.IsType<IOException>(Assert.Single(error.InnerExceptions));
        Assert.Equal(["tv", "Desk", "headset"], current);
        var writes = 0;
        Desk.Apply(Read, (role, id) => { writes++; current[role] = id; });
        Assert.Equal(1, writes);
        Assert.Equal(Desk, Read());
    }

    [Fact]
    public void A_successful_call_with_unchanged_roles_cannot_confirm_recovery() =>
        Assert.Throws<InvalidOperationException>(() => Desk.Apply(() => AudioDefaults.All("tv"), (_, _) => { }));

    [Fact]
    public void A_failed_initial_read_writes_nothing()
    {
        var writes = 0;
        Assert.Throws<IOException>(() => Desk.Apply(() => throw new IOException(), (_, _) => writes++));
        Assert.Equal(0, writes);
    }
}
