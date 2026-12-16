using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class PowerPlanSessionTests : IDisposable
{
    private static readonly Guid Original = Guid.NewGuid(), Game = Guid.NewGuid(), Other = Guid.NewGuid();
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"consolemode-{Guid.NewGuid():N}.json");
    private readonly List<PowerPlan> _plans = [new(Original, "one"), new(Game, "two"), new(Other, "three")];
    private readonly List<Exception> _errors = [];
    private readonly List<Guid> _writes = [];
    private Guid _active = Original;
    private PowerInventory Read() => new(_active, _plans.ToArray());
    private bool Set(Guid expected, Guid requested)
    {
        Assert.True(File.Exists(_file));
        Assert.Equal(expected, _active);
        _writes.Add(requested);
        _active = requested;
        return true;
    }

    private PowerPlanSession Open() => new(_file, Read, Set, _errors.Add);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("automatic")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("{381b4222-f694-41f0-9685-ff5bb260df2e}")]
    public void Default_or_invalid_config_does_not_query_or_switch_plans(string? setting)
    {
        var session = new PowerPlanSession(_file, () => throw new Exception(), Set, _errors.Add);
        session.Begin(setting);
        session.Restore();
        Assert.False(session.Pending);
        Assert.False(session.Skipped);
        Assert.Empty(_errors);
        Assert.Empty(_writes);
    }

    [Fact]
    public void Normalizes_only_existing_format_without_guessing_an_alias()
    {
        var store = new ConfigStore(_file, new JsonSerializerOptions(JsonSerializerDefaults.Web), _ => { });
        File.WriteAllText(_file, "{}");
        Assert.Null(store.Read(2).Settings.SessionPowerPlan);
        File.WriteAllText(_file, """{"sessionPowerPlan":"SCHEME_MAX"}""");
        Assert.Null(store.Read(2).Settings.SessionPowerPlan);
        store.Save(new() { SessionPowerPlan = Game.ToString("D").ToUpperInvariant() });
        Assert.Equal(Game.ToString("D"), store.Read(2).Settings.SessionPowerPlan);
    }

    [Fact]
    public void Same_plan_or_missing_target_never_creates_a_checkpoint()
    {
        var session = Open();
        session.Begin(Original.ToString());
        Assert.False(session.Skipped);
        session.Begin(Guid.NewGuid().ToString());
        Assert.True(session.Skipped);
        Assert.False(session.Pending);
        Assert.Empty(_writes);
    }

    [Fact]
    public void The_next_process_recovers_a_switch_once_and_only_after_a_durable_checkpoint()
    {
        Open().Begin(Game.ToString());
        Assert.Equal(Game, _active);
        var second = Open();
        second.Begin(Other.ToString());
        Assert.True(second.Skipped);
        Assert.True(second.Pending);
        second.Restore();
        second.Restore();
        Assert.Equal(Original, _active);
        Assert.False(second.Pending);
        Assert.Equal([Game, Original], _writes);
    }

    [Fact]
    public void A_later_manual_selection_is_preserved()
    {
        var session = Open();
        session.Begin(Game.ToString());
        _active = Other;
        session.Restore();
        Assert.Equal(Other, _active);
        Assert.False(session.Pending);
        Assert.Equal([Game], _writes);
    }

    [Fact]
    public void A_removed_plan_keeps_recovery_independent_until_the_user_picks_a_new_one()
    {
        var session = Open();
        session.Begin(Game.ToString());
        _plans.RemoveAt(0);
        Assert.Throws<InvalidOperationException>(session.Restore);
        Assert.True(session.Pending);
        _active = Other;
        session.Restore();
        Assert.False(session.Pending);
        Assert.Equal([Game], _writes);
    }

    [Fact]
    public void Denial_does_not_claim_a_future_manual_selection()
    {
        var session = new PowerPlanSession(_file, Read, (_, _) => false, _errors.Add);
        session.Begin(Game.ToString());
        Assert.True(session.Skipped);
        Assert.False(session.Pending);
        _active = Game;
        Open().Restore();
        Assert.Empty(_writes);
    }

    [Fact]
    public void Readback_failure_after_an_accepted_switch_remains_recoverable()
    {
        var session = new PowerPlanSession(_file, () => _active == Original ? Read() : null, Set, _errors.Add);
        session.Begin(Game.ToString());
        Assert.True(session.Skipped);
        Assert.Throws<InvalidOperationException>(session.Restore);
        Assert.True(session.Pending);
        Open().Restore();
        Assert.Equal(Original, _active);
        Assert.False(session.Pending);
    }

    [Fact]
    public void Unconfirmed_restore_is_retried_without_reapplying_the_game_plan()
    {
        Open().Begin(Game.ToString());
        var failed = new PowerPlanSession(_file, Read, (_, _) => true, _errors.Add);
        Assert.Throws<InvalidOperationException>(failed.Restore);
        Assert.True(failed.Pending);
        Open().Restore();
        Assert.Equal([Game, Original], _writes);
    }

    [Fact]
    public void Cannot_save_before_switching_prevents_mutation()
    {
        var session = new PowerPlanSession(Path.Combine(_file, "missing"), Read, Set, _errors.Add);
        session.Begin(Game.ToString());
        Assert.True(session.Skipped);
        Assert.Single(_errors);
        Assert.Empty(_writes);
    }

    [Fact]
    public void Corrupt_or_oversized_backup_never_authorizes_a_switch_or_overwrite()
    {
        var session = Open();
        File.WriteAllText(_file, "{}");
        Assert.Throws<InvalidDataException>(session.Restore);
        File.WriteAllText(_file, new string('x', 4097));
        session.Begin(Game.ToString());
        Assert.Throws<RecoveryFile.TooLargeException>(session.Restore);
        Assert.True(session.Pending);
        Assert.Empty(_writes);
    }

    public void Dispose()
    {
        File.Delete(_file);
        File.Delete(_file + ".bak");
    }
}
