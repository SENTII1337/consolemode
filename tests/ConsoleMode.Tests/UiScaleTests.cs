using ConsoleMode.Services;
using Xunit;

namespace ConsoleMode.Tests;

public class UiScaleTests
{
    [Theory]
    // A 1080p screen at 100 %: as laid out.
    [InlineData(1920, 1080, 1)]
    // The same screen at 150 %: Windows gives 1280 × 720 units, the interface shrinks them back to the same pixels.
    [InlineData(1280, 720, 1280.0 / 1920)]
    // A 4K TV at 100 %: twice as big, the same share of the screen.
    [InlineData(3840, 2160, 2)]
    // A 1440p monitor at 125 %.
    [InlineData(2048, 1152, 1152.0 / 1080)]
    public void GrowsWithTheWindowsHeight(double width, double height, double expected) =>
        Assert.Equal(expected, UiScale.For(width, height), 6);

    [Fact]
    public void SameLayoutWhateverWindowsScale()
    {
        // A 4K TV at 100 %, 150 % and 200 %: the interface is laid out at the same size every time.
        Assert.Equal((1920, 1080), UiScale.LayoutSize(3840, 2160));
        Assert.Equal((1920, 1080), UiScale.LayoutSize(2560, 1440));
        Assert.Equal((1920, 1080), UiScale.LayoutSize(1920, 1080));
    }

    [Fact]
    public void ANarrowWindowShrinksToTheMinimumWidth()
    {
        var (width, height) = UiScale.LayoutSize(960, 1000);
        Assert.Equal(UiScale.MinimumWidth, width, 6);
        Assert.True(height > UiScale.DesignHeight);
    }

    [Fact]
    public void NoSizeYetLeavesItAlone() => Assert.Equal(1, UiScale.For(0, 0));

    [Theory]
    [InlineData(0, 1080, 1)]
    [InlineData(1920, -1, 1)]
    [InlineData(double.NaN, 1080, 1)]
    [InlineData(1280, double.PositiveInfinity, 1)]
    [InlineData(3840, 2160, 0)]
    [InlineData(1920, 1080, double.NaN)]
    public void Invalid_transient_bounds_do_not_produce_a_layout(double w, double h, double dpi) =>
        Assert.Null(UiScale.Measure(w, h, dpi));

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(3840, 2160)]
    [InlineData(3440, 1440)]
    [InlineData(1600, 1200)]
    [InlineData(900, 640)]
    public void Dpi_does_not_change_physical_layout_or_allow_tabs_under_the_drag_region(double w, double h)
    {
        var physical = UiScale.Measure(w, h, 1)!.Value;
        foreach (var dpi in new[] { 1, 1.25, 1.5, 1.75, 2, 2.5, 3 })
        {
            var view = UiScale.Measure(w / dpi, h / dpi, dpi)!.Value;
            Assert.Equal(physical.Width, view.Width, 6);
            Assert.Equal(physical.Height, view.Height, 6);
            Assert.Equal(physical.PixelScale, view.PixelScale, 6);
            Assert.Equal(w, view.Width * view.PixelScale, 6);
            Assert.Equal(h, view.Height * view.PixelScale, 6);
            Assert.Equal(16, UiScale.HomeTopMargin(view.Scale, fullscreen: true));
            var top = UiScale.HomeTopMargin(view.Scale, fullscreen: false);
            Assert.True((48 + top) * view.Scale >= 48);
            Assert.True(top >= 16);
        }
    }

    [Fact]
    public void Scale_changes_are_detected_even_when_the_logical_window_size_stays_the_same()
    {
        var hd = UiScale.Measure(1920, 1080, 1);
        Assert.Equal(hd, UiScale.Measure(1920, 1080, 1));
        Assert.NotEqual(hd, UiScale.Measure(1920, 1080, 2));
    }
}
