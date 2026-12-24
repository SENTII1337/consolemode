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

    [Theory]
    [InlineData(true, false, false, false, false, -1, false, false, false, false)]
    [InlineData(true, false, true, true, true, 0, false, false, true, true)]
    [InlineData(true, true, true, false, false, 101, true, false, false, false)]
    [InlineData(true, true, false, true, true, 100, false, true, true, true)]
    [InlineData(false, false, false, false, false, -1, true, true, true, true)]
    public void Quick_view_only_shows_confirmed_controls(bool quick, bool display, bool modes, bool hdr, bool outputs,
        int volume, bool showMode, bool showHdr, bool showAudio, bool showVolume)
    {
        var options = new QuickMenuOptions(quick, display, modes, hdr, outputs, volume);
        Assert.Equal((showMode, showHdr, showAudio, showVolume),
            (options.ShowMode, options.ShowHdr, options.ShowAudio, options.ShowVolume));
    }
}
