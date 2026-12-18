using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class Rdr2DisplaySyncTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cm-rdr2-" + Guid.NewGuid().ToString("N"));
    private string Settings => Path.Combine(_directory, "system.xml");
    private string Journal => Path.Combine(_directory, "rdr2_video_backup.json");
    private bool _running;

    private const string PcSettings = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rage__fwuiSystemSettingsCollection>
          <version value="37" />
          <graphics><textureQuality>kSettingLevel_Ultra</textureQuality><dlssQuality value="6" /></graphics>
          <advancedGraphics><API>kSettingAPI_Vulkan</API><unknown value="keep" /></advancedGraphics>
          <video>
            <adapterIndex value="0" /><outputIndex value="0" /><resolutionIndex value="14" />
            <screenWidth value="1920" /><screenHeight value="1080" />
            <resolutionIndexWindowed value="14" /><screenWidthWindowed value="1920" /><screenHeightWindowed value="1080" />
            <refreshRateIndex value="6" /><refreshRateNumerator value="240" /><refreshRateDenominator value="1" />
            <windowed value="0" /><vSync value="0" /><futureSetting value="unchanged" />
          </video>
          <videoCardDescription>Example GPU</videoCardDescription>
        </rage__fwuiSystemSettingsCollection>
        """;

    public Rdr2DisplaySyncTests()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Settings, PcSettings);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
    private Rdr2DisplaySync Create() => new(Settings, Journal, () => _running);

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Settings_without_window_dimensions_can_start_and_restore(bool omitWidth, bool omitHeight)
    {
        var document = XDocument.Parse(PcSettings);
        var video = document.Root!.Element("video")!;
        if (omitWidth) video.Element("screenWidthWindowed")!.Remove();
        if (omitHeight) video.Element("screenHeightWindowed")!.Remove();
        var original = document.ToString();
        var backup = Rdr2VideoSettings.CaptureVideo(original);
        var tv = Rdr2VideoSettings.Apply(original, 3840, 2160, 120);
        Assert.Equal("3840", Value(XDocument.Parse(tv).Root!.Element("video")!, "screenWidth"));
        var preparedVideo = XDocument.Parse(tv).Root!.Element("video")!;
        Assert.Equal(omitWidth ? null : "3840", Value(preparedVideo, "screenWidthWindowed"));
        Assert.Equal(omitHeight ? null : "2160", Value(preparedVideo, "screenHeightWindowed"));
        Assert.Equal(backup, Rdr2VideoSettings.CaptureVideo(Rdr2VideoSettings.Restore(tv, backup, Rdr2VideoSettings.CaptureVideo(tv))));
    }

    [Fact]
    public void Tv_video_changes_size_refresh_without_touching_window_mode_graphics_or_unknown_fields()
    {
        var result = Rdr2VideoSettings.Apply(PcSettings, 3840, 2160, 120);
        var before = XDocument.Parse(PcSettings);
        var after = XDocument.Parse(result);
        foreach (var section in new[] { "graphics", "advancedGraphics", "videoCardDescription" })
            Assert.True(XNode.DeepEquals(before.Root!.Element(section), after.Root!.Element(section)));
        var video = after.Root!.Element("video")!;
        foreach (var field in new[] { "screenWidth", "screenWidthWindowed" }) Assert.Equal("3840", Value(video, field));
        foreach (var field in new[] { "screenHeight", "screenHeightWindowed" }) Assert.Equal("2160", Value(video, field));
        Assert.Equal("120", Value(video, "refreshRateNumerator"));
        Assert.Equal("1", Value(video, "refreshRateDenominator"));
        Assert.Equal("0", Value(video, "windowed"));
        Assert.Equal("unchanged", Value(video, "futureSetting"));
        Assert.Equal("UTF-8", after.Declaration!.Encoding);
    }

    [Fact]
    public void Restore_preserves_new_video_indices_and_graphics_changes()
    {
        var originalVideo = Rdr2VideoSettings.CaptureVideo(PcSettings);
        var tv = Rdr2VideoSettings.Apply(PcSettings, 3840, 2160, 120)
            .Replace("kSettingLevel_Ultra", "kSettingLevel_High").Replace("resolutionIndex value=\"14\"", "resolutionIndex value=\"27\"");
        var restored = Rdr2VideoSettings.Restore(tv, originalVideo, Rdr2VideoSettings.CaptureVideo(tv));
        Assert.Contains("resolutionIndex value=\"27\"", restored);
        Assert.Contains("screenWidth value=\"1920\"", restored);
        Assert.Contains("kSettingLevel_High", restored);
        Assert.Contains("<dlssQuality value=\"6\"", restored);
    }

    [Theory]
    [InlineData("not xml")]
    [InlineData("<wrong><video /></wrong>")]
    [InlineData("<rage__fwuiSystemSettingsCollection><video /></rage__fwuiSystemSettingsCollection>")]
    [InlineData("<!DOCTYPE x [<!ENTITY x SYSTEM 'file:///unrelated'>]><rage__fwuiSystemSettingsCollection>&x;</rage__fwuiSystemSettingsCollection>")]
    public void Invalid_or_external_entity_xml_is_rejected(string xml) =>
        Assert.Equal("Rdr2SettingsInvalid", Assert.Throws<Rdr2SettingsException>(() => Rdr2VideoSettings.Apply(xml, 3840, 2160, 120)).MessageKey);

    [Theory]
    [InlineData("<screenWidth value=\"1920\" />", "<screenWidth value=\"bad\" />")]
    [InlineData("<screenWidth value=\"1920\" />", "<screenWidth value=\"1920\" /><screenWidth value=\"1280\" />")]
    [InlineData("<refreshRateDenominator value=\"1\" />", "<refreshRateDenominator value=\"0\" />")]
    public void Ambiguous_or_invalid_video_fields_are_not_overwritten(string old, string replacement) =>
        Assert.Throws<Rdr2SettingsException>(() => Rdr2VideoSettings.Apply(PcSettings.Replace(old, replacement), 3840, 2160, 120));

    [Fact]
    public void Preparing_and_returning_to_pc_roundtrips_video_and_removes_only_the_completed_backup()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        Assert.True(File.Exists(Journal));
        Assert.False(sync.IsRestorePending);
        Assert.Equal("3840", VideoValue("screenWidth"));
        Assert.True(sync.RequestRestore());
        Assert.Equal(Rdr2VideoSettings.CaptureVideo(PcSettings), Rdr2VideoSettings.CaptureVideo(File.ReadAllText(Settings)));
        Assert.False(File.Exists(Journal));
        var restored = File.ReadAllText(Settings);
        Assert.True(sync.RequestRestore());
        Assert.Equal(restored, File.ReadAllText(Settings));
    }

    [Fact]
    public void Repeated_restore_while_the_game_runs_keeps_the_first_durable_request_unchanged()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        _running = true;
        Assert.False(sync.RequestRestore());
        var stamp = new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Journal, stamp);
        for (var i = 0; i < 30; i++) Assert.False(sync.RequestRestore());
        Assert.False(Create().RequestRestore()); // app restarted while the game was still open
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(Journal));
        Assert.True(sync.IsRestorePending);
        _running = false;
        Assert.True(sync.RequestRestore());
        Assert.Equal("1920", VideoValue("screenWidth"));
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void A_pending_restore_rechecks_the_backup_after_the_game_exits()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        _running = true;
        Assert.False(sync.RequestRestore());
        var valid = File.ReadAllText(Journal);
        File.WriteAllText(Journal, "damaged");
        _running = false;
        Assert.Throws<Rdr2SettingsException>(() => sync.RequestRestore());
        Assert.Equal("3840", VideoValue("screenWidth"));
        Assert.Equal("damaged", File.ReadAllText(Journal));
        File.WriteAllText(Journal, valid);
        Assert.True(sync.RequestRestore());
        Assert.Equal("1920", VideoValue("screenWidth"));
    }

    [Fact]
    public void A_running_game_defers_restore_and_a_new_app_instance_can_finish_it_after_game_exit()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        _running = true;
        Assert.False(sync.RequestRestore());
        Assert.True(sync.IsRestorePending);
        Assert.Equal("3840", VideoValue("screenWidth"));
        var restarted = Create();
        Assert.False(restarted.TryPendingRestore());
        _running = false;
        Assert.True(restarted.TryPendingRestore());
        Assert.Equal("1920", VideoValue("screenWidth"));
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Startup_recovery_restores_even_when_crash_happened_before_restore_was_requested()
    {
        Create().Prepare(3840, 2160, 120);
        var restarted = Create();
        Assert.False(restarted.IsRestorePending);
        Assert.True(restarted.RequestRestore());
        Assert.Equal("1920", VideoValue("screenWidth"));
    }

    [Fact]
    public void A_game_already_running_is_rejected_before_backup_or_configuration_writes()
    {
        _running = true;
        var sync = Create();
        Assert.Equal("Rdr2AlreadyRunning", Assert.Throws<Rdr2SettingsException>(() => sync.Prepare(3840, 2160, 120)).MessageKey);
        Assert.Equal(PcSettings, File.ReadAllText(Settings));
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void A_game_starting_after_backup_does_not_get_its_live_file_overwritten()
    {
        var reads = 0;
        var sync = new Rdr2DisplaySync(Settings, Journal, () => ++reads >= 3);
        Assert.Throws<Rdr2SettingsException>(() => sync.Prepare(3840, 2160, 120));
        Assert.Equal(PcSettings, File.ReadAllText(Settings));
        Assert.True(sync.IsRestorePending);
        Assert.True(Create().RequestRestore());
    }

    [Fact]
    public void Duplicate_prepare_cannot_replace_the_original_pc_backup()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        var backup = File.ReadAllText(Journal);
        Assert.Throws<Rdr2SettingsException>(() => sync.Prepare(2560, 1440, 60));
        Assert.Equal(backup, File.ReadAllText(Journal));
        sync.RequestRestore();
        Assert.Equal("1920", VideoValue("screenWidth"));
    }

    [Fact]
    public void An_oversized_game_file_skips_preparation_and_keeps_a_previous_backup_retryable()
    {
        var sync = Create();
        using (var file = File.Create(Settings)) file.SetLength(RecoveryFile.JournalBytes + 1);
        Assert.Equal("Rdr2SettingsInvalid", Assert.Throws<Rdr2SettingsException>(() => sync.Prepare(3840, 2160, 120)).MessageKey);
        Assert.False(File.Exists(Journal));
        File.WriteAllText(Settings, PcSettings);
        sync.Prepare(3840, 2160, 120);
        var prepared = File.ReadAllText(Settings);
        using (var file = File.Create(Settings)) file.SetLength(RecoveryFile.JournalBytes + 1);
        Assert.Throws<Rdr2SettingsException>(() => sync.RequestRestore());
        Assert.True(sync.IsRestorePending);
        Assert.Equal(RecoveryFile.JournalBytes + 1, new FileInfo(Settings).Length);
        File.WriteAllText(Settings, prepared);
        Assert.True(sync.TryPendingRestore());
        Assert.Equal("1920", VideoValue("screenWidth"));
    }

    [Fact]
    public void Missing_settings_and_corrupt_video_do_not_create_backups()
    {
        File.Delete(Settings);
        Assert.Equal("Rdr2SettingsMissing", Assert.Throws<Rdr2SettingsException>(() => Create().Prepare(3840, 2160, 120)).MessageKey);
        File.WriteAllText(Settings, "invalid");
        Assert.Throws<Rdr2SettingsException>(() => Create().Prepare(3840, 2160, 120));
        Assert.Equal("invalid", File.ReadAllText(Settings));
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Broken_game_file_during_restore_keeps_pending_backup_for_later_retry()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        File.WriteAllText(Settings, "half-written game file");
        Assert.Throws<Rdr2SettingsException>(() => sync.RequestRestore());
        Assert.True(sync.IsRestorePending);
        Assert.True(File.Exists(Journal));
        Assert.Equal("half-written game file", File.ReadAllText(Settings));
        File.WriteAllText(Settings, Rdr2VideoSettings.Apply(PcSettings, 3840, 2160, 120));
        Assert.True(Create().TryPendingRestore());
        Assert.Equal("1920", VideoValue("screenWidth"));
    }

    [Fact]
    public void Unrelated_or_corrupt_backup_paths_are_rejected_without_writing_any_settings()
    {
        var sync = Create();
        sync.Prepare(3840, 2160, 120);
        var tv = File.ReadAllText(Settings);
        var backup = JsonNode.Parse(File.ReadAllText(Journal))!;
        backup["settingsPath"] = Path.Combine(_directory, "unrelated.xml");
        File.WriteAllText(Journal, backup.ToJsonString());
        Assert.Throws<Rdr2SettingsException>(() => sync.RequestRestore());
        Assert.Equal(tv, File.ReadAllText(Settings));
        Assert.False(File.Exists(Path.Combine(_directory, "unrelated.xml")));
        File.WriteAllText(Journal, "half-written journal");
        Assert.Throws<Rdr2SettingsException>(() => sync.Prepare(3840, 2160, 120));
        Assert.Equal(tv, File.ReadAllText(Settings));
        Assert.True(File.Exists(Journal));
    }

    [Fact]
    public void Read_only_settings_keep_the_original_and_a_retryable_backup_on_windows()
    {
        if (!OperatingSystem.IsWindows()) return;
        var sync = Create();
        File.SetAttributes(Settings, FileAttributes.ReadOnly);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => sync.Prepare(3840, 2160, 120));
            Assert.Equal(PcSettings, File.ReadAllText(Settings));
            Assert.True(sync.IsRestorePending);
        }
        finally { File.SetAttributes(Settings, FileAttributes.Normal); }
        Assert.True(sync.RequestRestore());
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Matching_mode_never_writes_or_journals_even_with_equivalent_fraction()
    {
        var same = PcSettings.Replace("Numerator value=\"240\"", "Numerator value=\"480\"")
            .Replace("Denominator value=\"1\"", "Denominator value=\"2\"");
        File.WriteAllText(Settings, same);
        Create().Prepare(1920, 1080, 240);
        Assert.Equal(same, File.ReadAllText(Settings));
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void Player_edits_in_video_survive_deferred_restore_and_restart()
    {
        var sync = Create();
        sync.Prepare(2560, 1440, 75);
        _running = true;
        Assert.False(sync.RequestRestore());
        var changed = File.ReadAllText(Settings)
            .Replace("screenWidth value=\"2560\"", "screenWidth value=\"1600\"")
            .Replace("vSync value=\"0\"", "vSync value=\"1\"")
            .Replace("Numerator value=\"75\"", "Numerator value=\"60000\"")
            .Replace("Denominator value=\"1\"", "Denominator value=\"1001\"");
        File.WriteAllText(Settings, changed);
        _running = false;
        Assert.True(Create().TryPendingRestore());
        Assert.Equal("1", VideoValue("vSync"));
        Assert.Equal("1600", VideoValue("screenWidth"));
        Assert.Equal("1080", VideoValue("screenHeight"));
        Assert.Equal("60000", VideoValue("refreshRateNumerator"));
        Assert.Equal("1001", VideoValue("refreshRateDenominator"));
    }

    [Fact]
    public void Legacy_backup_restores_legacy_fields_only()
    {
        var old = JsonSerializer.Serialize(new { version = 1, settingsPath = Settings,
            originalVideo = Rdr2VideoSettings.CaptureVideo(PcSettings), restoreRequested = true });
        File.WriteAllText(Journal, old);
        File.WriteAllText(Settings, Rdr2VideoSettings.Apply(PcSettings, 2560, 1440, 60)
            .Replace("windowed value=\"0\"", "windowed value=\"2\"")
            .Replace("vSync value=\"0\"", "vSync value=\"1\""));
        Assert.True(Create().TryPendingRestore());
        Assert.Equal("1", VideoValue("vSync"));
        Assert.Equal("1920", VideoValue("screenWidth"));
        Assert.Equal("0", VideoValue("windowed"));
    }

    private string? VideoValue(string name) => Value(XDocument.Load(Settings).Root!.Element("video")!, name);
    private static string? Value(XElement video, string field) => (string?)video.Element(field)?.Attribute("value");

    [Fact]
    public void The_xml_header_matches_the_bytes_even_after_a_unicode_source()
    {
        File.WriteAllText(Settings, PcSettings.Replace("UTF-8", "utf-16"), System.Text.Encoding.Unicode);
        var sync = Create();
        Assert.True(sync.Prepare(2560, 1440, 75));
        Assert.Equal("2560", Value(XDocument.Load(Settings).Root!.Element("video")!, "screenWidth"));
        Assert.True(sync.RequestRestore());
        Assert.Equal("1920", Value(XDocument.Load(Settings).Root!.Element("video")!, "screenWidth"));
    }

    [Fact]
    public void A_concurrent_save_between_read_and_journal_is_preserved()
    {
        var changed = PcSettings.Replace("1920", "3840"); // The player picked the same width we would have written.
        var reads = 0;
        var sync = new Rdr2DisplaySync(Settings, Journal, () =>
        {
            if (++reads == 2) File.WriteAllText(Settings, changed);
            return false;
        });
        Assert.Equal("Rdr2SettingsChanged", Assert.Throws<Rdr2SettingsException>(() => sync.Prepare(3840, 2160, 120)).MessageKey);
        Assert.Equal(changed, File.ReadAllText(Settings));
        Assert.True(Create().RequestRestore());
        Assert.Equal(changed, File.ReadAllText(Settings));
    }

    private static LayoutEntry Confirmed => new("TV", "device", "", 32, 2560, 1440, 119, 0, 0)
    {
        ExactRate = new DisplayRate(120000, 1001)
    };

    [Fact]
    public void The_confirmed_fractional_mode_wins_over_a_later_profile_and_survives_duplicate_start()
    {
        var service = new Rdr2DisplayService(Create);
        service.Prepare(Confirmed, new() { Width = 1920, Height = 1080, Frequency = 75 });
        Assert.Equal("2560", VideoValue("screenWidth"));
        Assert.Equal("1440", VideoValue("screenHeight"));
        Assert.Equal("120000", VideoValue("refreshRateNumerator"));
        Assert.Equal("1001", VideoValue("refreshRateDenominator"));
        Assert.False(service.IsRestorePending);
        var journal = File.ReadAllText(Journal);
        service.Prepare(Confirmed with { Width = 1920 }, null);
        Assert.Equal("2560", VideoValue("screenWidth"));
        Assert.Equal(journal, File.ReadAllText(Journal));
        _running = true;
        service.RequestRestore();
        try
        {
            Assert.True(service.IsRestorePending);
            var pending = File.ReadAllText(Journal);
            service.Prepare(Confirmed with { Width = 1920 }, null);
            Assert.Equal(pending, File.ReadAllText(Journal));
        }
        finally
        {
            _running = false;
            service.RequestRestore();
        }
        Assert.False(service.IsRestorePending);
        Assert.Equal("1920", VideoValue("screenWidth"));
        Assert.False(File.Exists(Journal));
    }

    [Fact]
    public void The_same_rate_in_a_different_fraction_does_not_trigger_a_write()
    {
        var sync = Create();
        Assert.False(sync.Prepare(1920, 1080, 240, new DisplayRate(240000, 1000)));
        Assert.False(sync.HasBackup);
        Assert.Equal(PcSettings, File.ReadAllText(Settings));
    }

    [Fact]
    public void Preparation_failures_do_not_escape_to_the_launcher_or_create_a_missing_system_xml()
    {
        var service = new Rdr2DisplayService(Create);
        service.Prepare(null, null);
        service.Prepare(Confirmed with { ExactRate = new(0, 1) }, null);
        _running = true;
        service.Prepare(Confirmed, null);
        Assert.Equal(PcSettings, File.ReadAllText(Settings));
        _running = false;
        File.Delete(Settings);
        service.Prepare(Confirmed, null);
        Assert.False(File.Exists(Settings));
        File.WriteAllText(Settings, "not XML");
        service.Prepare(Confirmed, null);
        Assert.Equal("not XML", File.ReadAllText(Settings));
        new Rdr2DisplayService(() => throw new UnauthorizedAccessException()).Prepare(Confirmed, null);
        Assert.False(File.Exists(Journal));
    }
}
