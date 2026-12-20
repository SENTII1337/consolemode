using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class FpsLimitsTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("1.5", null)]
    [InlineData("99 FPS", null)]
    [InlineData("2147483648", null)]
    [InlineData(" 117 ", 117)]
    [InlineData("165", 165)]
    [InlineData("1", 1)]
    public void A_draft_is_a_positive_integer_or_cannot_be_submitted(string? draft, int? expected) =>
        Assert.Equal(expected, FpsLimits.ParseCustom(draft));

    [Fact]
    public void Live_choices_keep_session_and_game_limits_after_switching_to_a_preset()
    {
        var choices = FpsLimits.Choices(60, 117, 165);
        Assert.Equal([0, 30, 48, 50, 59, 60, 72, 75, 90, 117, 120, 144, 165], choices);
        Assert.Equal(FpsLimits.Choices(), FpsLimits.Choices(null, -1, 0, 144));
    }

    [Fact]
    public void Without_the_cli_an_existing_profile_can_be_kept_or_cleared_but_no_cap_can_be_added()
    {
        var status = new RtssStatus("RTSS.exe", "7", true, false);
        Assert.True(status.Installed);
        Assert.Empty(FpsLimits.Profile(status.Ready, 117, null));
        Assert.Equal([165], FpsLimits.Profile(status.Ready, 117, 165));
        Assert.Equal([0], FpsLimits.Profile(status.Ready, 117, 0));
        Assert.Empty(FpsLimits.Profile(status.Ready, 117, -1));
    }

    [Fact]
    public void A_ready_profile_includes_the_session_cap_and_its_own_cap_once_each()
    {
        var choices = FpsLimits.Profile(true, 117, 165);
        Assert.Contains(117, choices);
        Assert.Contains(165, choices);
        Assert.Contains(0, choices);
        Assert.Equal(choices, choices.Distinct().Order());
    }
}
