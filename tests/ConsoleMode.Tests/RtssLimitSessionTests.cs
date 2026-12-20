using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class RtssLimitSessionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-rtss-").FullName;
    private string Backup => Path.Combine(_dir, "backup_rtss_fps.json");
    private readonly ConsoleRuntimeState _state = new();
    private int _limit = 75;
    private bool _enabled;
    private bool _ready = true;
    private bool _ignoreLimit;
    private string? _fail;
    private string? _invalid;
    private int _writes;

    private RtssLimitSession NewSession() => new(Backup, () => _ready, Cli);

    private string Cli(string[] args)
    {
        if (_fail == args[0]) throw new TimeoutException();
        if (_invalid == args[0]) return "unexpected";
        switch (args[0])
        {
            case "limit:get": return _limit.ToString();
            case "limiter:get": return _enabled ? "1" : "0";
            case "limit:set":
                Assert.True(File.Exists(Backup));
                _writes++;
                if (!_ignoreLimit) _limit = int.Parse(args[1]);
                return "OK";
            case "limiter:set":
                Assert.True(File.Exists(Backup));
                _writes++;
                _enabled = args[1] == "1";
                return "OK";
            default: throw new InvalidOperationException();
        }
    }

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_game_requesting_no_limit_temporarily_disables_a_preexisting_global_cap()
    {
        _enabled = true;
        var session = NewSession();
        var before = new GameBaseline { FpsLimit = _state.FpsLimit, HadSessionLimit = _state.RtssLimitApplied };
        var profile = new GameProfile { FpsLimit = 0 };
        GameProfiles.Track(before, profile);
        Assert.True(GameProfiles.NeedsLimit(before, 0));
        Assert.True(session.SetLimit(0, _state, preserveExternal: true));
        Assert.False(_enabled);
        Assert.True(GameProfiles.StillOwned(before, null, _state.FpsLimit, null).HasFlag(ProfileFields.Fps));
        session.Restore(_state);
        Assert.Equal((75, true), (_limit, _enabled));
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(60, 60, false)]
    [InlineData(60, 0, true)]
    [InlineData(0, 120, true)]
    public void The_game_need_not_reapply_a_known_session_limit(int current, int requested, bool change) =>
        Assert.Equal(change, GameProfiles.NeedsLimit(new GameBaseline { FpsLimit = current, HadSessionLimit = true }, requested));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Menu_and_profile_changes_retain_the_original_pair_after_a_crash(bool wasEnabled)
    {
        _enabled = wasEnabled;
        var session = NewSession();
        session.SetLimit(120, _state);
        var original = File.ReadAllText(Backup);
        session.SetLimit(0, _state);
        Assert.False(_enabled);
        session.SetLimit(60, _state);
        Assert.Equal(original, File.ReadAllText(Backup));
        NewSession().Restore(new ConsoleRuntimeState());
        Assert.Equal((75, wasEnabled), (_limit, _enabled));
        Assert.False(File.Exists(Backup));
    }

    [Theory]
    [InlineData(true, 144, true)]
    [InlineData(true, 120, false)]
    [InlineData(false, 85, false)]
    [InlineData(false, 165, true)]
    public void An_external_choice_after_a_verified_apply_survives_even_a_crash(bool capped, int chosen, bool enabled)
    {
        var session = NewSession();
        session.SetLimit(capped ? 120 : 0, _state);
        _limit = chosen;
        _enabled = enabled;
        var writes = _writes;
        var next = NewSession();
        next.Restore(new ConsoleRuntimeState());
        Assert.Equal((chosen, enabled), (_limit, _enabled));
        Assert.Equal(writes, _writes);
        Assert.False(next.RestorePending);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Changing_the_cap_again_in_the_menu_captures_the_latest_outside_choice()
    {
        var session = NewSession();
        session.SetLimit(120, _state);
        _limit = 144;
        session.SetLimit(60, _state);
        session.Restore(_state);
        Assert.Equal((144, true), (_limit, _enabled));
    }

    [Fact]
    public void Profile_rollback_cannot_take_over_a_manual_change_in_rtss()
    {
        var session = NewSession();
        session.SetLimit(120, _state);
        Assert.True(session.SetLimit(60, _state, preserveExternal: true));
        _limit = 144;
        var writes = _writes;
        Assert.False(session.SetLimit(120, _state, preserveExternal: true));
        Assert.False(_state.RtssLimitApplied);
        Assert.Equal(144, _state.FpsLimit);
        session.Restore(_state);
        Assert.Equal(writes, _writes);
        Assert.Equal((144, true), (_limit, _enabled));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void An_unreadable_or_unrelated_receipt_cannot_discard_the_original_or_change_rtss()
    {
        var session = NewSession();
        session.SetLimit(120, _state);
        var writes = _writes;
        var receipt = File.ReadAllText(Backup + ".applied");
        File.WriteAllText(Backup + ".applied", """{"framerateLimit":30,"limiterEnabled":true,"savedAt":"wrong"}""");
        Assert.Throws<InvalidDataException>(() => session.Restore(_state));
        File.WriteAllText(Backup + ".applied", new string('x', RecoveryFile.StateBytes + 1));
        Assert.Throws<RecoveryFile.TooLargeException>(() => session.Restore(_state));
        Assert.True(session.RestorePending);
        Assert.True(File.Exists(Backup));
        Assert.Equal(writes, _writes);
        File.WriteAllText(Backup + ".applied", receipt);
        NewSession().Restore(new ConsoleRuntimeState());
        Assert.Equal((75, false), (_limit, _enabled));
    }

    [Fact]
    public void A_pre_receipt_backup_recovers_the_pair_as_before()
    {
        File.WriteAllText(Backup, """{"framerateLimit":88,"limiterEnabled":true}""");
        NewSession().Restore(_state);
        Assert.Equal((88, true), (_limit, _enabled));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void An_ignored_write_is_not_reported_as_an_applied_cap()
    {
        _ignoreLimit = true;
        var session = NewSession();
        Assert.Throws<InvalidOperationException>(() => session.SetLimit(120, _state));
        Assert.False(_state.RtssLimitApplied);
        _ignoreLimit = false;
        session.Restore(_state);
        Assert.Equal((75, false), (_limit, _enabled));
    }

    [Fact]
    public void A_failed_game_change_marks_the_old_session_value_as_unconfirmed()
    {
        var session = NewSession();
        session.SetLimit(90, _state);
        _fail = "limiter:set";
        Assert.Throws<TimeoutException>(() => session.SetLimit(144, _state));
        Assert.Equal(144, _limit);
        Assert.Equal(90, _state.FpsLimit);
        Assert.False(_state.RtssLimitApplied);
        _fail = null;
        session.SetLimit(90, _state);
        Assert.Equal(90, _limit);
        Assert.True(_state.RtssLimitApplied);
        session.Restore(_state);
        Assert.Equal((75, false), (_limit, _enabled));
    }

    [Fact]
    public void A_game_that_first_used_rtss_returns_ownership_after_exit()
    {
        _enabled = true;
        var session = NewSession();
        session.SetLimit(120, _state);
        session.Restore(_state);
        Assert.Equal((75, true), (_limit, _enabled));
        Assert.False(_state.RtssLimitApplied);
        Assert.Equal(0, _state.FpsLimit);
        Assert.Null(_state.RtssBackup);
        Assert.False(File.Exists(Backup));
        _limit = 85;
        session.SetLimit(60, _state);
        session.Restore(_state);
        Assert.Equal((85, true), (_limit, _enabled));
    }

    [Fact]
    public void A_partial_apply_followed_by_a_retry_does_not_replace_the_original()
    {
        var session = NewSession();
        _fail = "limiter:set";
        Assert.Throws<TimeoutException>(() => session.SetLimit(120, _state));
        Assert.Equal(120, _limit);
        Assert.False(_state.RtssLimitApplied);
        _fail = null;
        session.SetLimit(60, _state);
        session.Restore(_state);
        Assert.Equal((75, false), (_limit, _enabled));
        Assert.Null(_state.RtssBackup);
        Assert.False(File.Exists(Backup));
    }

    [Theory]
    [InlineData("limit:get")]
    [InlineData("limiter:get")]
    public void Unknown_original_values_block_all_changes(string invalid)
    {
        _invalid = invalid;
        Assert.Throws<InvalidDataException>(() => NewSession().SetLimit(25, _state));
        Assert.Equal(0, _writes);
        Assert.False(File.Exists(Backup));
    }

    [Theory]
    [InlineData("limit:set")]
    [InlineData("limiter:set")]
    [InlineData("limit:get")]
    [InlineData("limiter:get")]
    public void Any_failed_restore_step_preserves_the_original_for_a_fresh_process(string failure)
    {
        var session = NewSession();
        session.SetLimit(90, _state);
        _fail = failure;
        Assert.Throws<TimeoutException>(() => session.Restore(_state));
        Assert.True(session.RestorePending);
        Assert.True(File.Exists(Backup));
        _fail = null;
        Assert.Throws<InvalidOperationException>(() => session.SetLimit(30, _state));
        NewSession().Restore(new ConsoleRuntimeState());
        Assert.Equal((75, false), (_limit, _enabled));
        Assert.False(File.Exists(Backup));
    }

    [Fact]
    public void An_oversized_backup_never_starts_rtss_or_changes_the_limit()
    {
        using (var stream = File.Create(Backup)) stream.SetLength(RecoveryFile.StateBytes + 1);
        var session = new RtssLimitSession(Backup, () => throw new Exception("unexpected start"), Cli);
        Assert.Throws<RecoveryFile.TooLargeException>(() => session.Restore(_state));
        Assert.True(session.RestorePending);
        Assert.Equal(0, _writes);
        Assert.Equal(RecoveryFile.StateBytes + 1, new FileInfo(Backup).Length);
    }

    [Fact]
    public void An_unavailable_helper_or_unconfirmed_write_can_be_retried()
    {
        var session = NewSession();
        session.SetLimit(120, _state);
        _ready = false;
        Assert.Throws<InvalidOperationException>(() => session.Restore(_state));
        Assert.True(File.Exists(Backup));
        _ready = true;
        _ignoreLimit = true;
        Assert.Throws<InvalidOperationException>(() => session.Restore(_state));
        Assert.True(session.RestorePending);
        Assert.True(File.Exists(Backup));
        _ignoreLimit = false;
        session.Restore(_state);
        Assert.False(session.RestorePending);
        Assert.False(File.Exists(Backup));
        var writes = _writes;
        session.Restore(_state);
        Assert.Equal(writes, _writes);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"framerateLimit\":75}")]
    [InlineData("{\"limiterEnabled\":true}")]
    [InlineData("invalid")]
    public void Bad_or_incomplete_backups_never_disable_the_limiter(string text)
    {
        File.WriteAllText(Backup, text);
        var session = NewSession();
        Assert.Throws<JsonException>(() => session.Restore(_state));
        Assert.Throws<InvalidOperationException>(() => NewSession().SetLimit(120, _state));
        Assert.Equal(text, File.ReadAllText(Backup));
        Assert.Equal(0, _writes);
    }
}
