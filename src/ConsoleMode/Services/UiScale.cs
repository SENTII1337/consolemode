namespace ConsoleMode.Services;

internal readonly record struct UiViewport(double Width, double Height, double Scale, double PixelScale);

/// <summary>
/// The interface's size, like a console's: it is laid out for a screen 1080 tall and drawn in proportion to the
/// window, so it looks the same on a 1080p monitor, a 1440p one or a 4K TV, whatever scale Windows is set to.
/// Kept apart so it is tested.
/// </summary>
public static class UiScale
{
    /// <summary>The height the interface is laid out for (in its own pixels).</summary>
    public const double DesignHeight = 1080;

    /// <summary>The narrowest it is laid out for: on a narrow window it shrinks to this width instead of cutting.</summary>
    public const double MinimumWidth = 1280;

    /// <summary>
    /// How much the interface is grown (or shrunk) in a window of <paramref name="width"/> × <paramref name="height"/>
    /// (in Windows' own units): the window's height over 1080, or less when the window is too narrow for the layout.
    /// Windows' scale needs no part here: its units already grow with it, and this divides it back out.
    /// </summary>
    public static double For(double width, double height)
    {
        if (!Valid(width) || !Valid(height)) return 1;
        return Math.Min(height / DesignHeight, width / MinimumWidth);
    }

    /// <summary>The size the interface is laid out at to fill that window once grown by <see cref="For"/>.</summary>
    public static (double Width, double Height) LayoutSize(double width, double height)
    {
        var scale = For(width, height);
        return (width / scale, height / scale);
    }

    private static bool Valid(double value) => double.IsFinite(value) && value > 0;

    /// <summary>Ignore transient invalid sizes during minimize and DPI changes.</summary>
    internal static UiViewport? Measure(double width, double height, double rasterization)
    {
        if (!Valid(width) || !Valid(height) || !Valid(rasterization)) return null;
        var scale = For(width, height);
        var view = new UiViewport(width / scale, height / scale, scale, scale * rasterization);
        return Valid(view.Width) && Valid(view.Height) && Valid(view.PixelScale) ? view : null;
    }

    /// <summary>The draggable title bar uses window units. The Home grid already
    /// has 48 design pixels of top padding, with another 16 before the tabs.</summary>
    internal static double HomeTopMargin(double scale, bool fullscreen) =>
        fullscreen || !Valid(scale) ? 16 : Math.Max(16, Math.Ceiling(48 / scale) + 8 - 48);
}
