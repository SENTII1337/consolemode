using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class GameResumeRulesTests
{
    [Fact]
    public void Actual_rdr2_window_wins_over_the_foreground_launcher()
    {
        ResumeWindowIdentity launcher = new(10, 20, 100, "Launcher");
        ResumeWindowIdentity game = new(11, 21, 200, "RDR2");
        Assert.Equal(game, GameResumeRules.Select([launcher, game], launcher.Handle, 1));
    }

    [Fact]
    public void Other_games_use_only_the_previous_foreground_window()
    {
        ResumeWindowIdentity game = new(10, 20, 100, "OtherGame");
        ResumeWindowIdentity background = new(11, 21, 200, "Discord");
        Assert.Equal(game, GameResumeRules.Select([background, game], game.Handle, 1));
        Assert.Null(GameResumeRules.Select([background, game], 99, 1));
    }

    [Fact]
    public void Own_window_and_rockstar_launcher_stubs_are_never_resume_targets()
    {
        Assert.Null(GameResumeRules.Select([new(10, 1, 100, "ConsoleMode")], 10, 1));
        foreach (var name in new[] { "Launcher", "LauncherPatcher", "PlayRDR2", "SocialClubHelper" })
            Assert.Null(GameResumeRules.Select([new(10, 20, 100, name)], 10, 1));
    }

    [Fact]
    public void Recycled_window_handles_and_process_ids_cannot_resume_a_different_process()
    {
        ResumeWindowIdentity saved = new(10, 20, 100, "RDR2");
        Assert.True(GameResumeRules.IsSameWindow(saved, saved with { ProcessName = "rdr2" }));
        Assert.False(GameResumeRules.IsSameWindow(saved, saved with { Handle = 11 }));
        Assert.False(GameResumeRules.IsSameWindow(saved, saved with { ProcessId = 21 }));
        Assert.False(GameResumeRules.IsSameWindow(saved, saved with { ProcessStartedTicks = 200 }));
        Assert.False(GameResumeRules.IsSameWindow(saved, saved with { ProcessName = "Launcher" }));
        Assert.False(GameResumeRules.IsSameWindow(default, default));
    }

    [Fact]
    public void Recreated_window_can_belong_to_the_same_game_process()
    {
        ResumeWindowIdentity saved = new(10, 20, 100, "RDR2");
        var recreated = saved with { Handle = 11, ProcessName = "rdr2" };
        Assert.True(GameResumeRules.IsSameProcess(saved, recreated));
        Assert.False(GameResumeRules.IsSameWindow(saved, recreated));
    }

    [Fact]
    public void Reacquisition_rejects_different_process_ids_instances_and_names()
    {
        ResumeWindowIdentity saved = new(10, 20, 100, "RDR2");
        Assert.False(GameResumeRules.IsSameProcess(saved, new(11, 21, 100, "RDR2")));
        Assert.False(GameResumeRules.IsSameProcess(saved, new(11, 20, 200, "RDR2")));
        Assert.False(GameResumeRules.IsSameProcess(saved, new(11, 20, 100, "Launcher")));
        Assert.False(GameResumeRules.IsSameProcess(saved, new(0, 20, 100, "RDR2")));
        Assert.False(GameResumeRules.IsSameProcess(default, default));
    }

    [Fact]
    public void The_foreground_game_takes_priority_over_a_background_copy_of_rdr2()
    {
        ResumeWindowIdentity game = new(12, 21, 200, "AnotherGame");
        ResumeWindowIdentity rdr = new(13, 22, 300, "RDR2");
        Assert.Equal(game, GameResumeRules.Select([rdr, game], game.Handle, 1));
    }

    [Theory]
    [InlineData("gameoverlayui", true)]
    [InlineData("GameOverlayUI64", true)]
    [InlineData("steam", false)]
    [InlineData("RDR2", false)]
    [InlineData(null, false)]
    public void Only_the_actual_steam_overlay_is_excluded(string? process, bool blocked) =>
        Assert.Equal(blocked, GameResumeRules.IsSteamOverlay(process));

    [Fact]
    public void An_unavailable_foreground_or_overlay_does_not_redirect_to_a_background_game()
    {
        ResumeWindowIdentity rdr = new(13, 22, 300, "RDR2");
        ResumeWindowIdentity overlay = new(10, 23, 310, "GameOverlayUI");
        Assert.Null(GameResumeRules.Select([rdr], 99, 1));
        Assert.Null(GameResumeRules.Select([rdr, overlay], overlay.Handle, 1));
    }
}
