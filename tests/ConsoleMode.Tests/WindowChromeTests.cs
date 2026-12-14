using System.Runtime.InteropServices;
using ConsoleMode.Native;

namespace ConsoleMode.Tests;

public sealed class WindowChromeTests
{
    [Fact]
    public void The_overlay_strips_the_frame_of_its_own_hidden_window()
    {
        if (!OperatingSystem.IsWindows()) return;
        const uint popup = 0x80000000, border = 0x00800000;
        const int style = -16;
        var window = CreateWindowExW(0, "STATIC", "", popup | border, 0, 0, 64, 64, 0, 0, 0, 0);
        Assert.NotEqual(0, window);
        try
        {
            Assert.NotEqual(0u, GetWindowLongW(window, style) & border);
            WindowChrome.Strip(window);
            var current = GetWindowLongW(window, style);
            Assert.Equal(0u, current & border);
            Assert.NotEqual(0u, current & popup);
            const uint toolWindow = 0x80, noActivate = 0x08000000;
            WindowChrome.AddExtendedStyle(window, toolWindow);
            WindowChrome.AddExtendedStyle(window, noActivate);
            Assert.Equal(toolWindow | noActivate, WindowChrome.ExtendedStyle(window) & (toolWindow | noActivate));
            // STATIC does not register a class icon. Both sizes should be readable.
            Assert.Equal(0, WindowChrome.ClassIcon(window, -14));
            Assert.Equal(0, WindowChrome.ClassIcon(window, -34));
        }
        finally { Assert.True(DestroyWindow(window)); }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowLongW(nint window, int index);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);
}
