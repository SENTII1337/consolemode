using System.Runtime.InteropServices;

namespace ConsoleMode.Native;

/// <summary>
/// Strips the classic Windows frame from a borderless overlay window. WinUI's
/// <c>SetBorderAndTitleBar(false, false)</c> removes the title bar and the resize border but leaves
/// <c>WS_DLGFRAME</c> and <c>WS_EX_WINDOWEDGE</c> on, which Windows draws as a light 3 px frame and
/// which also makes the client area smaller than the window (1914x1074 inside 1920x1080).
/// </summary>
public static class WindowChrome
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const uint WsBorder = 0x00800000;
    private const uint WsDlgFrame = 0x00400000;
    private const uint WsThickFrame = 0x00040000;
    private const uint WsSysMenu = 0x00080000;
    private const uint WsExWindowEdge = 0x00000100;
    private const uint WsExClientEdge = 0x00000200;
    private const uint WsExDlgModalFrame = 0x00000001;
    private const uint WsExStaticEdge = 0x00020000;
    private const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002, SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010, SwpFrameChanged = 0x0020;

    /// <summary>Removes every frame style; call before sizing the window so the client area is the whole window.</summary>
    public static void Strip(nint hwnd)
    {
        var style = GetWindowLongW(hwnd, GwlStyle);
        var exStyle = ExtendedStyle(hwnd);
        style &= ~(WsBorder | WsDlgFrame | WsThickFrame | WsSysMenu);
        exStyle &= ~(WsExWindowEdge | WsExClientEdge | WsExDlgModalFrame | WsExStaticEdge);
        SetWindowLongW(hwnd, GwlStyle, style);
        SetWindowLongW(hwnd, GwlExStyle, exStyle);
        // Tell Windows the frame changed, or the old one stays until the next resize.
        SetWindowPos(hwnd, 0, 0, 0, 0, 0, SwpNoSize | SwpNoMove | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    // Both style fields are 32-bit flags on every supported architecture.
    // The ...LongPtrW exports only exist in 64-bit user32.
    internal static uint ExtendedStyle(nint hwnd) => GetWindowLongW(hwnd, GwlExStyle);

    internal static void AddExtendedStyle(nint hwnd, uint flags) =>
        SetWindowLongW(hwnd, GwlExStyle, ExtendedStyle(hwnd) | flags);

    // Unlike a style, an icon is a handle and must keep all pointer bits.
    internal static nint ClassIcon(nint hwnd, int index) => Environment.Is64BitProcess
        ? GetClassLongPtrW(hwnd, index) : unchecked((nint)GetClassLongW(hwnd, index));

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowLongW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint SetWindowLongW(nint hwnd, int index, uint value);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetClassLongPtrW(nint hwnd, int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetClassLongW(nint hwnd, int index);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint insertAfter, int x, int y, int cx, int cy, uint flags);
}
