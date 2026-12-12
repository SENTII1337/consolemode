using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.Controls;

/// <summary>
/// Draws a window's interface in proportion to the window, like a console (see <see cref="UiScale"/>): the content is
/// laid out at a size 1080 tall and the <see cref="Viewbox"/> grows or shrinks it to fill <paramref name="area"/>.
/// </summary>
public static class UiScaleHost
{
    /// <summary>
    /// Keeps <paramref name="content"/> (the Viewbox's child) at the layout size for <paramref name="area"/>, and tells
    /// <paramref name="changed"/> the screen pixels per layout pixel (for images drawn to the pixel).
    /// </summary>
    internal static void Attach(FrameworkElement area, Viewbox box, FrameworkElement content, Action<UiViewport>? changed = null)
    {
        box.Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform;
        XamlRoot? subscribed = null;
        UiViewport? last = null;
        void Update()
        {
            if (subscribed is null || UiScale.Measure(area.ActualWidth, area.ActualHeight,
                    subscribed.RasterizationScale) is not { } view || last == view) return;
            last = view;
            if (content.Width != view.Width) content.Width = view.Width;
            if (content.Height != view.Height) content.Height = view.Height;
            changed?.Invoke(view);
        }
        void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Update();
        void Detach()
        {
            if (subscribed is not null) subscribed.Changed -= OnRootChanged;
            subscribed = null;
            last = null;
        }

        area.SizeChanged += (_, _) => Update();
        area.Unloaded += (_, _) => Detach();
        area.Loaded += (_, _) =>
        {
            Detach();
            subscribed = area.XamlRoot;
            if (subscribed is not null) subscribed.Changed += OnRootChanged;
            Update();
        };
    }
}
