using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class QuickMenuProbeTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Only_eligible_rows_probe_their_devices(bool screen, bool restorableAudio)
    {
        int modes = 0, audio = 0;
        var result = QuickMenuOptions.Probe(screen, restorableAudio, () => ++modes > 0, () => ++audio > 0,
            ex => throw ex);
        Assert.Equal((screen, restorableAudio), result);
        Assert.Equal(screen ? 1 : 0, modes);
        Assert.Equal(restorableAudio ? 1 : 0, audio);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void A_failed_probe_does_not_hide_the_other_device(bool badDisplay, bool badAudio)
    {
        var errors = new List<Exception>();
        var result = QuickMenuOptions.Probe(true, true,
            () => badDisplay ? throw new IOException() : true,
            () => badAudio ? throw new InvalidOperationException() : true, errors.Add);
        Assert.Equal((!badDisplay, !badAudio), result);
        Assert.Equal(badDisplay && badAudio ? 2 : 1, errors.Count);
    }

    [Fact]
    public void An_empty_inventory_does_not_offer_a_picker()
    {
        var result = QuickMenuOptions.Probe(true, true, () => false, () => false, ex => throw ex);
        Assert.Equal((false, false), result);
    }
}
