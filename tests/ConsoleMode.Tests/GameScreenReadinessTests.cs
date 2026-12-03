using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class GameScreenReadinessTests
{
    [Fact]
    public void Cached_active_tv_and_edid_resolution_without_current_mode_do_not_allow_launch()
    {
        var tv = new MonitorInfo { IsActive = true, IsPrimary = true, Width = 3840, Height = 2160 };
        Assert.False(GameScreenReadiness.IsReady(tv, null, null, new() { Width = 3840, Height = 2160 }));
    }

    [Fact]
    public void Target_must_have_a_real_desktop_surface_and_be_primary()
    {
        var tv = new MonitorInfo { IsActive = true, IsPrimary = true };
        Assert.False(GameScreenReadiness.IsReady(tv, 3840, 2160, null));
        Assert.True(GameScreenReadiness.IsReady(tv, 3840, 2160, new() { Width = 3840, Height = 2160 }));
        tv.IsPrimary = false;
        Assert.False(GameScreenReadiness.IsReady(tv, 3840, 2160, new() { Width = 3840, Height = 2160 }));
        tv.IsPrimary = true;
        tv.IsActive = false;
        Assert.False(GameScreenReadiness.IsReady(tv, 3840, 2160, new() { Width = 3840, Height = 2160 }));
    }
}
