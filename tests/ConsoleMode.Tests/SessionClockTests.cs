using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class SessionClockTests
{
    private static readonly DateTime Noon = new(2026, 12, 12, 12, 0, 0);

    [Theory]
    [InlineData(0, 60000)]
    [InlineData(5000, 55000)]
    [InlineData(59600, 400)]
    [InlineData(59999, 50)]
    [InlineData(60000, 60000)]
    public void A_clock_without_elapsed_time_waits_for_the_next_wall_minute(int offset, int delay) =>
        Assert.Equal(TimeSpan.FromMilliseconds(delay), SessionMenuMath.NextHeaderDelay(Noon.AddMilliseconds(offset)));

    [Theory]
    [InlineData(10, -45, 5)]
    [InlineData(45, 10, 15)]
    [InlineData(10, 10, 50)]
    [InlineData(15, -100, 5)]
    [InlineData(55, 59, 5)]
    public void Elapsed_minutes_can_change_before_or_after_the_wall_clock(int now, int start, int delay) =>
        Assert.Equal(TimeSpan.FromSeconds(delay),
            SessionMenuMath.NextHeaderDelay(Noon.AddSeconds(now), Noon.AddSeconds(start)));

    [Fact]
    public void A_five_minute_session_updates_on_ten_distinct_boundaries()
    {
        var time = Noon;
        var start = Noon.AddSeconds(-25);
        var ticks = 0;
        while (time < Noon.AddMinutes(5))
        {
            time += SessionMenuMath.NextHeaderDelay(time, start);
            ticks++;
        }
        Assert.Equal(10, ticks);
    }

    [Fact]
    public void Midnight_and_clock_rollback_keep_the_delay_bounded()
    {
        var now = Noon.Date.AddDays(1).AddMilliseconds(-125);
        Assert.Equal(TimeSpan.FromMilliseconds(125), SessionMenuMath.NextHeaderDelay(now, Noon));
        Assert.Equal(TimeSpan.FromMinutes(1), SessionMenuMath.NextHeaderDelay(Noon, Noon.AddHours(1)));
    }
}
