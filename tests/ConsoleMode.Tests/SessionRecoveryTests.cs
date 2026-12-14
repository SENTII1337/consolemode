using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SessionRecoveryTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-recovery-").FullName;
    private string Journal => Path.Combine(_dir, "session.json");
    private string Layout => Path.Combine(_dir, "display.cfg");
    private string Audio => Path.Combine(_dir, "audio.txt");
    private static SessionJournal Sample() => new() { StartedAt = new(2026, 11, 6), FullscreenMode = "bigPicture" };

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Pending_layout_survives_two_automatic_failures_and_manual_retry_is_unlimited()
    {
        var recovery = new SessionRecovery(Journal, Layout);
        Assert.True(recovery.CanStart());
        Assert.Null(recovery.Prepare(true));
        Assert.False(recovery.Pending);
        SessionJournal.Write(Journal, Sample());
        recovery.BeginRestore();
        recovery.Finish(false);
        Assert.False(recovery.CanStart());
        for (var i = 1; i <= SessionJournal.MaxRecoveryAttempts; i++)
        {
            recovery = new SessionRecovery(Journal, Layout);
            Assert.Equal(i, recovery.Prepare(true)!.RecoveryAttempts);
            recovery.Finish(false);
        }
        Assert.Null(recovery.Prepare(true));
        Assert.True(recovery.Pending);
        Assert.False(recovery.CanStart());
        for (var i = 0; i < 4; i++)
            Assert.Equal(SessionJournal.MaxRecoveryAttempts, recovery.Prepare(false)!.RecoveryAttempts);
        recovery.Finish(true);
        Assert.False(recovery.Pending);
        Assert.True(recovery.CanStart());
        Assert.False(File.Exists(Journal));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("not json")]
    [InlineData("""{"fullscreenMode":"steam"}""")]
    [InlineData("""{"startedAt":"2026-03-09T10:00:00","fullscreenMode":"  "}""")]
    [InlineData("""{"startedAt":"2026-03-09T10:00:00","fullscreenMode":"test","recoveryAttempts":-1}""")]
    [InlineData("""{"startedAt":"2026-03-09T10:00:00","fullscreenMode":"test","desktopIcons":[{}]}""")]
    public void Invalid_journal_never_applies_an_unrelated_backup_and_is_preserved(string content)
    {
        File.WriteAllText(Journal, content);
        var recovery = new SessionRecovery(Journal, Layout, Audio);
        Assert.Null(recovery.Prepare(true));
        Assert.True(recovery.Pending);
        Assert.False(recovery.CanStart());
        Assert.Null(recovery.Prepare(false));
        Assert.Equal(content, File.ReadAllText(Journal));
        var archived = recovery.Archive()!;
        Assert.Equal(content, File.ReadAllText(Path.Combine(archived, "session.json")));
        Assert.True(recovery.CanStart());
        Assert.Null(recovery.Archive());
    }

    [Fact]
    public void Restart_uses_the_layout_bound_to_the_session_even_if_separate_files_were_replaced()
    {
        var saved = Sample();
        LayoutEntry[] entries =
        [
            new("A", "desk", "", 32, 2560, 1440, 144, 0, 0),
            new("B", "tv", "", 0, 0, 0, 0, 0, 0)
        ];
        saved.Displays = new SessionDisplays(DisplayIdentity.FormatLayout(entries), entries.Length, new()
        {
            OriginalPrimary = "A", FocusMonitor = "B", FocusWasInactive = true,
            HideMonitors = ["A"], HideStrategy = "turnOff"
        });
        SessionJournal.Write(Journal, saved);
        File.WriteAllText(Layout, "unrelated");
        var recovered = new SessionRecovery(Journal, Layout).Prepare(true)!.Displays!;
        var plan = DisplayRestorePlan.Create(recovered.ReadLayout(), recovered.Context, [
            new MonitorInfo { Name = "A", MonitorId = "tv", IsActive = true, IsPrimary = true },
            new MonitorInfo { Name = "B", MonitorId = "desk" }
        ]);
        Assert.Equal("B", plan.Primary);
        Assert.Equal(["B"], plan.Enable);
        Assert.Equal(["B"], plan.PowerOn);
        Assert.False(plan.CanDetach);
        Assert.Equal("144", plan.Active["B"]["DisplayFrequency"]);
        Assert.Equal(saved.Displays.Layout, SessionJournal.Read(Journal)!.Displays!.Layout);
    }

    [Fact]
    public void Incomplete_embedded_layout_does_not_authorize_a_partial_restore()
    {
        const string layout = "[Monitor0]\r\nName=A\r\nWidth=1920\r\nHeight=1080";
        var complete = new SessionDisplays(layout, 1, new() { OriginalPrimary = "A" });
        Assert.Single(complete.ReadLayout());
        Assert.Empty((complete with { Count = 2 }).ReadLayout());
        Assert.Empty((complete with { Layout = null! }).ReadLayout());
        Assert.Empty((complete with { Context = null! }).ReadLayout());
        Assert.Empty((complete with { Context = new() { OriginalPrimary = "B" } }).ReadLayout());
        Assert.Empty((complete with { Context = new() { OriginalPrimary = "A", HideMonitors = null! } }).ReadLayout());
        var damaged = Sample();
        damaged.Displays = complete with { Count = 2 };
        SessionJournal.Write(Journal, damaged);
        File.WriteAllText(Layout, layout);
        var recovery = new SessionRecovery(Journal, Layout);
        Assert.Null(recovery.Prepare(true));
        Assert.True(recovery.Pending);
        Assert.Equal(0, SessionJournal.Read(Journal)!.RecoveryAttempts);
        SessionJournal.Write(Journal, Sample());
        Assert.Null(new SessionRecovery(Journal, Layout).Prepare(false)!.Displays);
    }

    [Fact]
    public void Archiving_copies_before_releasing_originals_and_does_not_inherit_stale_audio()
    {
        SessionJournal.Write(Journal, Sample());
        File.WriteAllText(Layout, "original");
        File.WriteAllText(Audio, "old-audio");
        var recovery = new SessionRecovery(Journal, Layout, Audio);
        Assert.Null(recovery.Prepare(false)!.BackupAudioId);
        var folder = recovery.Archive()!;
        Assert.True(recovery.CanStart());
        Assert.Equal("original", File.ReadAllText(Layout));
        File.WriteAllText(Layout, "new");
        Assert.Equal("original", File.ReadAllText(Path.Combine(folder, "display.cfg")));
        Assert.Equal("old-audio", File.ReadAllText(Path.Combine(folder, "audio.txt")));
        Assert.NotNull(SessionJournal.Read(Path.Combine(folder, "session.json")));
    }

    [Fact]
    public void Failed_archive_keeps_the_journal_and_prevents_overwriting_the_desktop()
    {
        SessionJournal.Write(Journal, Sample());
        File.WriteAllText(Layout, "original");
        var recovery = new SessionRecovery(Journal, Layout, Layout); // second copy cannot overwrite the first
        Assert.ThrowsAny<IOException>(() => recovery.Archive());
        Assert.True(recovery.Pending);
        Assert.False(recovery.CanStart());
        Assert.NotNull(SessionJournal.Read(Journal));
        Assert.Equal("original", File.ReadAllText(Layout));
    }

    [Fact]
    public void Oversized_journal_blocks_new_sessions_but_can_be_archived_without_loading_it()
    {
        var size = RecoveryFile.JournalBytes + 1;
        using (var file = File.Create(Journal)) file.SetLength(size);
        var recovery = new SessionRecovery(Journal, Layout);
        Assert.False(recovery.CanStart());
        Assert.Null(recovery.Prepare(true));
        Assert.Null(recovery.Prepare(false));
        Assert.True(recovery.Pending);
        var archive = recovery.Archive()!;
        Assert.Equal(size, new FileInfo(Path.Combine(archive, "session.json")).Length);
        Assert.True(recovery.CanStart());
    }

    [Fact]
    public void Recovery_limits_are_in_bytes_and_a_failed_replacement_preserves_the_original()
    {
        const string text = "Zażółć";
        var size = System.Text.Encoding.UTF8.GetByteCount(text);
        RecoveryFile.WriteText(Journal, text, size);
        Assert.Equal(text, RecoveryFile.ReadText(Journal, size));
        Assert.Throws<RecoveryFile.TooLargeException>(() => RecoveryFile.ReadText(Journal, size - 1));
        Assert.Throws<RecoveryFile.TooLargeException>(() => RecoveryFile.WriteText(Journal, text + "!", size));
        Assert.Equal(text, File.ReadAllText(Journal));
    }

    [Fact]
    public void An_unreadable_journal_is_not_the_same_as_a_clean_start()
    {
        Directory.CreateDirectory(Journal);
        var recovery = new SessionRecovery(Journal);
        Assert.ThrowsAny<UnauthorizedAccessException>(() => recovery.CanStart());
        Assert.True(recovery.Pending);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Only_confirmed_displays_allow_tv_standby_even_if_the_driver_throws(bool success, bool throws)
    {
        List<string> messages = [];
        var steps = new RestoreSteps(messages.Add);
        var changes = new List<string>();
        steps.RestoreDisplays(() => throws ? throw new IOException("driver") : new RestoreResult { Success = success });
        steps.Run("áudio", () => changes.Add("audio"));
        Assert.False(steps.Run("falha", () => throw new InvalidOperationException("backend")));
        steps.Run("ícones", () => changes.Add("icons"));
        steps.RestoreTv(() => changes.Add("standby"));
        Assert.Equal(success && !throws, steps.ScreensRestored);
        Assert.Equal(success && !throws, changes.Contains("standby"));
        Assert.Equal(["audio", "icons"], changes.Take(2));
        Assert.True(steps.HadError);
        Assert.NotEmpty(messages);
    }

    [Fact]
    public void A_reported_issue_is_not_a_success_even_if_the_flag_was_left_true()
    {
        var steps = new RestoreSteps(_ => { });
        var result = new RestoreResult();
        result.Issues.Add("mode");
        steps.RestoreDisplays(() => result);
        Assert.False(steps.ScreensRestored);
    }
}
