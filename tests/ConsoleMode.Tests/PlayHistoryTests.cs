using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class PlayHistoryTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"history-{Guid.NewGuid():N}.json");
    private readonly List<Exception> _errors = [];
    private readonly PlayHistory _history;
    private static readonly GameKey Game = GameKey.Steam(42);
    private static readonly GameKey Program = GameKey.Program(@"C:\Users\person\Test\game.exe");

    public PlayHistoryTests() => _history = new(_file, _errors.Add);

    private void Read(GameKey? key, long tick, HardwareSample? sample = null) =>
        _history.Observe(key, tick, 1_700_000_000 + tick / 1000, game => game.IsProgram ? "Test" : "Game", sample);

    [Fact]
    public void Default_is_private_and_never_looks_up_a_name_or_creates_a_file()
    {
        Assert.False(new AppConfig().Library.HistoryEnabled);
        Assert.False(GameLibrary.Normalize(null).HistoryEnabled);
        Assert.False(_history.Enabled);
        _history.Observe(Game, 0, 1000, _ => throw new InvalidOperationException(), null);
        Read(Game, 5000);
        _history.Stop();
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void Missing_reads_sleep_and_the_unobserved_tail_do_not_count()
    {
        _history.Configure(true);
        Read(Game, 0);
        Read(Game, 3000, new() { CpuUsage = 10, GpuUsage = 42 });
        Read(null, 5000, new() { CpuUsage = 99 });
        Read(Game, 7000, new() { CpuUsage = 95 });
        Read(Game, 10000, new() { CpuUsage = 30, GpuUsage = double.NaN });
        Read(Game, 45000, new() { GpuUsage = 100 });
        Read(Game, 49500, new() { GpuUsage = 108 });
        Read(GameKey.None, 50500);
        var entry = Assert.Single(_history.Read());
        Assert.Equal(10, entry.Seconds);
        Assert.Equal(20, entry.CpuPercent);
        Assert.Equal(42, entry.GpuPercent);
        Assert.Equal("steam:42", entry.Key);
        Assert.Empty(_errors);
    }

    [Fact]
    public void Only_finished_intervals_survive_and_switching_games_starts_a_new_record()
    {
        _history.Configure(true);
        Read(Game, 0);
        Read(Game, 5000);
        Read(Program, 7000);
        Read(Program, 10000);
        Read(Game, 12000);
        _history.Stop();
        var entries = _history.Read();
        Assert.Equal([3L, 5L], entries.Select(e => e.Seconds));
        Assert.Equal($"exe:{Program.ExecutableId}", entries[0].Key);
        Assert.Null(entries[0].GpuPercent);
        Assert.Null(entries[1].CpuPercent);
        Assert.DoesNotContain("person", File.ReadAllText(_file));
        var old = new LibraryGame("steam:42", "A", 42, LastPlayed: 1_700_000_001);
        var tile = new LibraryGame($"app:reused:{Program.ExecutableId}", "Z", CustomId: "reused");
        var recent = GameLibrary.View([old, tile], new() { Sort = "recent" }, null, false, PlayRecord.Recent(entries));
        Assert.Same(tile, recent[0]);
        Assert.Equal("steam:42", recent[1].HistoryKey);
    }

    [Fact]
    public void A_long_break_splits_sessions_and_a_lone_detection_records_nothing()
    {
        _history.Configure(true);
        Read(Game, 0);
        Read(Game, 1500);
        Read(null, 130000);
        Read(Game, 135000);
        Read(Game, 138500);
        Read(Program, 138600);
        _history.Stop();
        Assert.Equal([3L, 1L], _history.Read().Select(r => r.Seconds));
    }

    [Fact]
    public void Clearing_during_a_game_prevents_recreating_deleted_intervals()
    {
        _history.Configure(true);
        Read(Game, 0);
        Read(Game, 5000);
        Read(Program, 7000);
        Read(Program, 9000);
        _history.Clear();
        Assert.False(File.Exists(_file));
        Read(Program, 12000);
        Read(Program, 17000);
        _history.Stop();
        var only = Assert.Single(_history.Read());
        Assert.Equal(5, only.Seconds);
        _history.Delete(only);
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void Disabling_drops_the_active_interval_and_preserves_old_records()
    {
        _history.Configure(true);
        Read(Game, 0);
        Read(Game, 5000);
        Read(Program, 7000);
        Read(Program, 9000);
        _history.Configure(false);
        Read(Program, 12000);
        _history.Stop();
        Assert.Equal("steam:42", Assert.Single(_history.Read()).Key);
    }

    [Fact]
    public void Storage_is_bounded_and_an_individual_deletion_uses_the_whole_record()
    {
        _history.Configure(true);
        for (var i = 0; i < PlayHistory.Limit + 5; i++)
        {
            Read(Game, i * 5000);
            Read(Game, i * 5000 + 3000);
            Read(GameKey.None, i * 5000 + 4000);
        }
        var entries = _history.Read();
        Assert.Equal(PlayHistory.Limit, entries.Length);
        Assert.Equal(1_700_000_025, entries[^1].StartedUtc);
        _history.Delete(entries[3]);
        _history.Delete(entries[3]);
        Assert.Equal(PlayHistory.Limit - 1, _history.Read().Length);
        Assert.DoesNotContain(entries[3], _history.Read());
        Assert.Empty(_errors);
    }

    [Theory]
    [InlineData(@"C:\Users\Alice\game.exe")]
    [InlineData("D:/Games/Personal")]
    [InlineData("two\nlines")]
    [InlineData("/home/me/game")]
    public void Untrusted_titles_never_write_a_personal_path(string title)
    {
        _history.Configure(true);
        _history.Observe(Game, 0, 1_700_000_000, _ => title, null);
        Read(Game, 5000);
        _history.Stop();
        Assert.Equal("steam:42", Assert.Single(_history.Read()).Name);
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("null")]
    public void Invalid_local_file_is_preserved_and_can_be_explicitly_cleared(string input)
    {
        File.WriteAllText(_file, input);
        _history.Configure(true);
        Read(Game, 0);
        Read(Game, 2000);
        _history.Stop();
        Assert.Single(_errors);
        Assert.True(_history.WriteFailed);
        Assert.Equal(input, File.ReadAllText(_file));
        _history.Clear();
        Assert.False(_history.WriteFailed);
        Assert.Empty(_history.Read());
    }

    public void Dispose() => File.Delete(_file);
}
