using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ConsoleNavigationTests
{
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    public void A_pending_transition_protects_the_current_screen_and_keeps_the_intro_skippable(
        bool settings, bool session, bool update)
    {
        var current = new ConsoleNavigation(Settings: settings, Session: session, Update: update);
        var busy = current with { Transition = true };
        Assert.Equal(ConsoleLayer.Transition, busy.Layer);
        Assert.False(busy.CanSwitchTabs);
        Assert.False(busy.CanToggleSettings);
        Assert.False(busy.CanUseMenuShortcut);
        Assert.False(busy.CanShowActionHint(canStart: true));
        Assert.Equal(ConsoleLayer.Intro, (busy with { Intro = true }).Layer);
        Assert.Equal(ConsoleLayer.Dialog, (busy with { Dialog = true }).Layer);
        Assert.Equal(current.Layer, (busy with { Transition = false }).Layer);
    }

    [Fact]
    public void Focus_and_back_follow_the_visible_stack()
    {
        var nav = new ConsoleNavigation(Dialog: true, Intro: true, Session: true,
            ControllerTest: true, Shortcut: true, Tour: true, Picker: true, Role: true, Settings: true);
        Assert.Equal(ConsoleLayer.Dialog, nav.Layer);
        nav = nav with { Dialog = false };
        Assert.Equal(ConsoleLayer.Intro, nav.Layer);
        nav = nav with { Intro = false };
        Assert.Equal(ConsoleLayer.Session, nav.Layer);
        nav = nav with { Session = false };
        Assert.Equal(ConsoleLayer.ControllerTest, nav.Layer);
        nav = nav with { ControllerTest = false };
        Assert.Equal(ConsoleLayer.Shortcut, nav.Layer);
        nav = nav with { Shortcut = false };
        Assert.Equal(ConsoleLayer.Tour, nav.Layer);
        nav = nav with { Tour = false };
        Assert.Equal(ConsoleLayer.Picker, nav.Layer);
        nav = nav with { Picker = false };
        Assert.Equal(ConsoleLayer.Role, nav.Layer);
        nav = nav with { Role = false };
        Assert.Equal(ConsoleLayer.Settings, nav.Layer);
        nav = nav with { Settings = false };
        Assert.Equal(ConsoleLayer.Page, nav.Layer);
    }

    [Fact]
    public void A_notice_never_captures_navigation_above_a_modal_or_session()
    {
        ConsoleNavigation[] layers =
        [
            new(Dialog: true), new(Intro: true), new(Transition: true), new(Session: true), new(ControllerTest: true),
            new(Shortcut: true), new(Tour: true), new(Picker: true), new(Role: true)
        ];
        foreach (var panel in layers)
        foreach (var update in new[] { false, true })
        foreach (var settings in new[] { false, true })
        {
            var nav = panel with { Update = update, Settings = settings };
            Assert.Equal(panel.Layer, nav.Layer);
            Assert.False(nav.CanSwitchTabs);
            Assert.False(nav.CanUseMenuShortcut);
            Assert.False(nav.CanShowActionHint(canStart: true));
            Assert.False(nav.CanToggleSettings);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Settings_do_not_trap_the_user_or_block_the_update_banner(bool settings, bool update)
    {
        var nav = new ConsoleNavigation(Settings: settings, Update: update);
        Assert.Equal(settings && !update ? ConsoleLayer.Settings : ConsoleLayer.Page, nav.Layer);
        Assert.True(nav.CanSwitchTabs);
        Assert.Equal(!settings && !update, nav.CanUseMenuShortcut);
        Assert.Equal(!update, nav.CanShowActionHint(canStart: true));
        Assert.Equal(settings && !update, nav.CanShowActionHint(canStart: false));
        Assert.Equal(!update, nav.CanToggleSettings);
    }
}
