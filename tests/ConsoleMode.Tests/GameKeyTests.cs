using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameKeyTests
{
    private static readonly GameKey A = GameKey.Program(@"C:\Grý\A\Game.exe");
    private static readonly GameKey B = GameKey.Program(@"C:\Grý\B\Game.exe");
    private static readonly GameKey Steam = GameKey.Steam(42);

    private static GameProfile Profile(GameKey game, int fps = 60) => new()
    {
        SteamAppId = game.SteamAppId, ExecutableId = game.ExecutableId, Name = "Game", FpsLimit = fps
    };

    [Fact]
    public void Full_program_path_is_case_insensitive_and_never_part_of_the_profile_json()
    {
        Assert.Equal(A, GameKey.Program("c:/grÝ/A/game.EXE"));
        Assert.NotEqual(A, B);
        Assert.NotEqual(A.PickerValue, B.PickerValue);
        Assert.NotEqual(A.PickerValue, Steam.PickerValue);
        var json = JsonSerializer.Serialize(Profile(A));
        Assert.DoesNotContain("Gr", json);
        Assert.DoesNotContain("C:", json);
        Assert.Equal(A, GameKey.From(JsonSerializer.Deserialize<GameProfile>(json)!));
        Assert.Equal(64, A.ExecutableId!.Length);
    }

    [Fact]
    public void Existing_steam_profile_json_has_no_new_required_fields()
    {
        var old = JsonSerializer.Deserialize<GameProfile>("""{"SteamAppId":42,"Name":"Example","FpsLimit":60}""")!;
        Assert.Equal(Steam, GameKey.From(old));
        Assert.DoesNotContain("ExecutableId", JsonSerializer.Serialize(old));
        Assert.Equal(42, GameProfiles.Find([old, Profile(A)], 42)?.SteamAppId);
        Assert.Null(GameProfiles.Find([Profile(A)], 0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Demo.exe")]
    [InlineData(@"C:\Games\Demo.exe -private")]
    [InlineData(@"C:\Games\Demo.cmd")]
    [InlineData("app:123")]
    public void No_profile_from_a_name_argument_string_or_launcher_identifier(string input) =>
        Assert.Equal(GameKey.None, GameKey.Program(input));

    [Fact]
    public void Invalid_or_mixed_saved_ids_never_match_a_game()
    {
        var mixed = Profile(A);
        mixed.SteamAppId = 42;
        var bad = new GameProfile { ExecutableId = new string('Z', 64) };
        Assert.Null(GameProfiles.Find([mixed, bad], 42));
        Assert.Null(GameProfiles.Find([mixed, bad], A));
        Assert.Equal(GameKey.None, GameKey.From(bad));
        Assert.Equal(GameKey.None, GameKey.From(new GameProfile()));
        Assert.Single(GameProfiles.Upsert([Profile(A)], bad));
        Assert.Single(GameProfiles.Remove([bad], 0));
    }

    [Fact]
    public void Saving_deleting_or_replacing_one_program_preserves_the_other_and_steam()
    {
        var list = GameProfiles.Upsert([Profile(A), Profile(Steam), Profile(B)], Profile(A, 120));
        Assert.Equal(3, list.Count);
        Assert.Equal(120, GameProfiles.Find(list, A)?.FpsLimit);
        Assert.Equal(60, GameProfiles.Find(list, B)?.FpsLimit);
        list = GameProfiles.Remove(list, A);
        Assert.Null(GameProfiles.Find(list, A));
        Assert.NotNull(GameProfiles.Find(list, B));
        Assert.NotNull(GameProfiles.Find(list, Steam));
        Assert.Single(GameProfiles.Remove(list, 42));
    }

    [Fact]
    public void Steam_has_priority_and_transitions_do_not_apply_two_profiles()
    {
        Assert.Equal(A, GameKey.Resolve(GameKey.None, null, A));
        Assert.Equal(A, GameKey.Resolve(GameKey.None, 0, A));
        Assert.Equal(Steam, GameKey.Resolve(A, 42, A));
        Assert.Same(Steam, GameKey.Resolve(Steam, 42, B));
        Assert.Null(GameKey.Resolve(Steam, null, A));
        Assert.Equal(GameKey.None, GameKey.Resolve(A, 0, null));
        Assert.Equal(GameChange.Started, GameProfiles.Change(GameKey.None, A));
        Assert.Equal(GameChange.Switched, GameProfiles.Change(A, B));
        Assert.Equal(GameChange.Switched, GameProfiles.Change(A, Steam));
        Assert.Equal(GameChange.None, GameProfiles.Change(Steam, null));
        Assert.Equal(GameChange.Ended, GameProfiles.Change(B, GameKey.None));
    }

    [Fact]
    public void Restart_grace_keeps_existing_settings_without_authorizing_edits_for_a_missing_process()
    {
        Assert.True(GameKey.HoldForRestart(A, GameKey.None, DateTime.UtcNow));
        Assert.False(GameProfiles.CanEdit(A, A, () => GameKey.None));
        Assert.False(GameKey.HoldForRestart(A, Steam, DateTime.UtcNow));
        Assert.False(GameKey.HoldForRestart(A, B, DateTime.UtcNow));
        Assert.False(GameKey.HoldForRestart(A, GameKey.None, null));
        Assert.False(GameKey.HoldForRestart(Steam, GameKey.None, DateTime.UtcNow));
    }

    [Fact]
    public void A_program_switch_or_steam_start_during_capture_cancels_the_edit()
    {
        foreach (var after in new[] { B, Steam, GameKey.None })
        {
            var queue = new Queue<GameKey>([A, after]);
            Assert.Null(GameProfiles.Capture(A, A, queue.Dequeue, () => Profile(A)));
        }
        Assert.False(GameProfiles.CanEdit(A, B, () => A));
        Assert.True(GameProfiles.CanEdit(A, A, () => A));
        Assert.NotNull(GameProfiles.Capture(A, A, () => A, () => Profile(A)));
    }
}
