using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ConsoleMenuSessionTests
{
    [Theory]
    [InlineData("language")]
    [InlineData("controllerlayout")]
    [InlineData("launch")]
    [InlineData("introstyle")]
    [InlineData("startpage")]
    public void The_native_home_screen_keeps_its_own_preferences_accessible(string key)
    {
        Assert.True(ConsoleMenuSession.CanOpenPicker(key, active: true, native: true));
        Assert.False(ConsoleMenuSession.CanOpenPicker(key, active: true, native: false));
    }

    [Theory]
    [InlineData("mode")]
    [InlineData("audio")]
    [InlineData("tvprovider")]
    [InlineData("samsungInput")]
    [InlineData("fps")]
    [InlineData("overlay")]
    [InlineData("powerplan")]
    public void Session_setup_is_only_editable_from_the_desktop(string key)
    {
        Assert.False(ConsoleMenuSession.CanOpenPicker(key, active: true, native: true));
        Assert.False(ConsoleMenuSession.CanOpenPicker(key, active: true, native: false));
        Assert.True(ConsoleMenuSession.CanOpenPicker(key, active: false, native: false));
    }

    private static ConsoleRuntimeState Waiting() => new()
    {
        IsActive = true, NativeMenuSession = true, FullscreenMode = ConsoleMenuSession.Mode
    };

    [Theory]
    [InlineData("bigPicture")]
    [InlineData("playnite")]
    [InlineData("xboxMode")]
    [InlineData(CustomApp.Mode)]
    public void Native_menu_starts_one_launcher_then_accepts_another_only_after_return(string mode)
    {
        var state = Waiting();
        Assert.True(ConsoleMenuSession.CanLaunch(state));
        Assert.True(ConsoleMenuSession.TryBeginLauncher(state, mode));
        Assert.Equal(mode, state.FullscreenMode);
        Assert.False(ConsoleMenuSession.CanLaunch(state));
        Assert.False(ConsoleMenuSession.TryBeginLauncher(state, "playnite"));
        Assert.Equal(mode, state.FullscreenMode);
        Assert.True(ConsoleMenuSession.TryReturnToMenu(state));
        Assert.True(ConsoleMenuSession.CanLaunch(state));
        Assert.True(ConsoleMenuSession.TryBeginLauncher(state, "playnite"));
    }

    [Theory]
    [InlineData("consoleMenu")]
    [InlineData("")]
    [InlineData("unknown")]
    public void Invalid_or_recursive_launcher_does_not_change_the_menu(string mode)
    {
        var state = Waiting();
        Assert.False(ConsoleMenuSession.TryBeginLauncher(state, mode));
        Assert.Equal(ConsoleMenuSession.Mode, state.FullscreenMode);
        Assert.True(ConsoleMenuSession.CanLaunch(state));
    }

    [Fact]
    public void Inactive_legacy_and_restoring_sessions_cannot_launch_or_return_as_native_menu()
    {
        var state = Waiting();
        state.IsActive = false;
        Assert.False(ConsoleMenuSession.TryBeginLauncher(state, "bigPicture"));
        Assert.False(ConsoleMenuSession.TryReturnToMenu(state));
        state.IsActive = true;
        state.NativeMenuSession = false;
        Assert.False(ConsoleMenuSession.TryBeginLauncher(state, "bigPicture"));
        Assert.False(ConsoleMenuSession.TryReturnToMenu(state));
        state.NativeMenuSession = true;
        state.RestoreInProgress = true;
        Assert.False(ConsoleMenuSession.TryBeginLauncher(state, "bigPicture"));
        Assert.False(ConsoleMenuSession.TryReturnToMenu(state));
    }

    [Fact]
    public void Return_clears_the_previous_launcher_exit_and_window_watch_state()
    {
        var state = Waiting();
        state.FullscreenMode = "playnite";
        state.ShouldExit = true;
        state.HasAppeared = state.ModeLaunched = state.SteamMoved = state.BigPictureWatchActive = true;
        state.MoveCount = state.AbsenceCount = 8;
        state.CachedBigPictureHandle = 123;
        state.CachedLauncherProcessId = 42;
        state.PlayniteLastHiddenCheck = 1234;
        state.CachedXboxHandle = 456;
        state.PlayniteWindow = 789;
        state.PlayniteWindowMissingSince = DateTime.Now;
        state.PlayniteWindowPutAway = true;
        state.CustomAppWatchName = "game";
        state.CustomAppGoneSince = DateTime.Now;
        state.CustomAppLaunchPid = 999;
        state.CustomAppFollowChildren = state.CustomAppHandedOff = state.CustomAppTimeoutLogged = true;
        state.LaunchTime = DateTime.Now;

        Assert.True(ConsoleMenuSession.TryReturnToMenu(state));

        Assert.Equal(ConsoleMenuSession.Mode, state.FullscreenMode);
        Assert.False(state.ShouldExit);
        Assert.False(state.HasAppeared);
        Assert.False(state.ModeLaunched);
        Assert.False(state.SteamMoved);
        Assert.False(state.BigPictureWatchActive);
        Assert.Equal(0, state.MoveCount);
        Assert.Equal(0, state.AbsenceCount);
        Assert.Equal(nint.Zero, state.CachedBigPictureHandle);
        Assert.Equal(0u, state.CachedLauncherProcessId);
        Assert.Null(state.PlayniteLastHiddenCheck);
        Assert.Equal(nint.Zero, state.CachedXboxHandle);
        Assert.Equal(nint.Zero, state.PlayniteWindow);
        Assert.Null(state.PlayniteWindowMissingSince);
        Assert.False(state.PlayniteWindowPutAway);
        Assert.Empty(state.CustomAppWatchName);
        Assert.Null(state.CustomAppGoneSince);
        Assert.Null(state.CustomAppLaunchPid);
        Assert.False(state.CustomAppFollowChildren);
        Assert.False(state.CustomAppHandedOff);
        Assert.False(state.CustomAppTimeoutLogged);
        Assert.Null(state.LaunchTime);
    }

    [Fact]
    public void Launcher_round_trip_keeps_original_desktop_audio_video_tv_and_game_restore_state()
    {
        var state = Waiting();
        var tv = new TvControlConfig { Provider = TvControlConfig.Samsung, SamsungHost = "192.168.1.50" };
        var bounds = new ScreenRect { X = 1920, Width = 3840, Height = 2160 };
        state.Tv = tv;
        state.FocusMonitor = "TV";
        state.FocusMonitorRect = bounds;
        state.OriginalPrimary = "DESK";
        state.HideMonitors = ["DESK"];
        state.FocusWasInactive = true;
        state.BackupAudioId = "desk-audio";
        state.AudioDeviceId = "tv-audio";
        state.AudioAutoSwitch = true;
        state.FpsLimit = 120;
        state.HdrApplied = state.VrrApplied = true;
        state.HdrMonitor = "TV";
        state.DesktopIconsHidden = true;
        state.PointerBefore = (100, 200);
        state.PointerParks = 2;
        state.RunningGameId = 42;
        state.GameProfileApplied = true;
        state.GameProfiles = [new() { SteamAppId = 42, Name = "Game" }];
        var started = state.SessionStartedAt = DateTime.Now;

        Assert.True(ConsoleMenuSession.TryBeginLauncher(state, "bigPicture"));
        Assert.True(ConsoleMenuSession.TryReturnToMenu(state));

        Assert.True(state.IsActive);
        Assert.True(state.NativeMenuSession);
        Assert.Same(tv, state.Tv);
        Assert.Same(bounds, state.FocusMonitorRect);
        Assert.Equal("TV", state.FocusMonitor);
        Assert.Equal("DESK", state.OriginalPrimary);
        Assert.Equal(new[] { "DESK" }, state.HideMonitors);
        Assert.True(state.FocusWasInactive);
        Assert.Equal("desk-audio", state.BackupAudioId);
        Assert.Equal("tv-audio", state.AudioDeviceId);
        Assert.True(state.AudioAutoSwitch);
        Assert.Equal(120, state.FpsLimit);
        Assert.True(state.HdrApplied);
        Assert.True(state.VrrApplied);
        Assert.Equal("TV", state.HdrMonitor);
        Assert.True(state.DesktopIconsHidden);
        Assert.Equal((100, 200), state.PointerBefore);
        Assert.Equal(2, state.PointerParks);
        Assert.Equal(42, state.RunningGameId);
        Assert.True(state.GameProfileApplied);
        Assert.Single(state.GameProfiles);
        Assert.Equal(started, state.SessionStartedAt);
    }
}
