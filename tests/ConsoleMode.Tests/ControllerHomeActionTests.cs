using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ControllerHomeActionTests
{
    [Theory]
    [InlineData(0, false, false, false)]
    [InlineData(0, true, true, false)]
    [InlineData(ControllerShortcuts.Guide, false, true, false)]
    [InlineData(ControllerShortcuts.Guide, true, true, true)]
    [InlineData(ControllerShortcuts.Start | ControllerShortcuts.Back, false, false, false)]
    [InlineData(ControllerShortcuts.Start | ControllerShortcuts.Back, true, true, false)]
    [InlineData(ControllerShortcuts.Guide | ControllerShortcuts.A, true, true, false)]
    public void Only_guide_can_fire_instantly_but_the_preference_can_always_be_turned_off(
        ushort home, bool enabled, bool canToggle, bool immediate)
    {
        Assert.Equal(canToggle, ControllerHomeAction.CanToggleShortPress(home, enabled));
        Assert.Equal(immediate, ControllerHomeAction.ShortPressActive(home, enabled));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_denied_game_bar_change_never_saves_the_new_preference(bool enabling)
    {
        var saved = false;
        Assert.Throws<UnauthorizedAccessException>(() => ControllerHomeAction.SaveShortPress(
            enabling, enabling, _ => throw new UnauthorizedAccessException(), () => saved = true));
        Assert.False(saved);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_failed_config_save_restores_only_the_game_bar_change_we_made(bool enabling)
    {
        var writes = new List<bool>();
        Assert.False(ControllerHomeAction.SaveShortPress(enabling, enabling, writes.Add, () => false));
        Assert.Equal([!enabling, enabling], writes);
        writes.Clear();
        Assert.False(ControllerHomeAction.SaveShortPress(enabling, !enabling, writes.Add, () => false));
        Assert.Empty(writes);
    }

    [Fact]
    public void The_toggle_is_committed_after_the_windows_change_succeeds()
    {
        var opensGameBar = true;
        Assert.True(ControllerHomeAction.SaveShortPress(true, opensGameBar,
            value => opensGameBar = value, () => !opensGameBar));
        Assert.False(opensGameBar);
    }

    [Theory]
    [InlineData("show", true, false, true)]
    [InlineData("show", false, false, false)]
    [InlineData("start", true, false, false)]
    [InlineData("start", false, true, true)]
    public void Closing_a_configured_menu_keeps_the_home_shortcut_available(string action, bool shortcut, bool active, bool expected) =>
        Assert.Equal(expected, ControllerHomeAction.KeepInTray(action, shortcut, active));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unexpected")]
    [InlineData("start")]
    public void Missing_or_unknown_action_retains_session_start(string? action)
    {
        Assert.Equal(ControllerHomeAction.Start, ControllerHomeAction.Normalize(action));
        Assert.False(ControllerHomeAction.ShowsMenu(action));
    }

    [Fact]
    public void Showing_the_menu_is_a_distinct_action_from_starting_a_launcher()
    {
        Assert.Equal(ControllerHomeAction.Show, ControllerHomeAction.Normalize("show"));
        Assert.True(ControllerHomeAction.ShowsMenu("show"));
    }

    [Theory]
    [InlineData("start", false, true)]
    [InlineData("start", true, false)]
    [InlineData("show", false, true)]
    [InlineData("show", true, true)]
    [InlineData("unknown", true, false)]
    public void Menu_action_remains_available_during_a_session_but_start_does_not(string action, bool active, bool enabled) =>
        Assert.Equal(enabled, ControllerHomeAction.ShouldWatch(action, hasShortcut: true, isCapturingShortcut: false, isConsoleActive: active));

    [Theory]
    [InlineData("start")]
    [InlineData("show")]
    public void Capturing_or_unset_shortcuts_never_fire(string action)
    {
        Assert.False(ControllerHomeAction.ShouldWatch(action, hasShortcut: false, isCapturingShortcut: false, isConsoleActive: false));
        Assert.False(ControllerHomeAction.ShouldWatch(action, hasShortcut: true, isCapturingShortcut: true, isConsoleActive: false));
        Assert.False(ControllerHomeAction.ShouldWatch(action, hasShortcut: true, isCapturingShortcut: true, isConsoleActive: true));
    }

    [Fact]
    public void Old_config_defaults_to_start_and_selected_menu_action_survives_reload()
    {
        var oldConfig = JsonSerializer.Deserialize<AppConfig>("{}")!;
        Assert.Equal(ControllerHomeAction.Start, oldConfig.HomeShortcutAction);
        var saved = new AppConfig { HomeShortcut = ControllerShortcuts.Guide, HomeShortcutAction = ControllerHomeAction.Show };
        var reloaded = JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(saved))!;
        Assert.Equal(ControllerHomeAction.Show, reloaded.HomeShortcutAction);
        Assert.Equal((int)ControllerShortcuts.Guide, reloaded.HomeShortcut);
    }
}
