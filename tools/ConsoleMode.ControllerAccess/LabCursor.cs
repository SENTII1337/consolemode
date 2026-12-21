#if CONTROLLER_ACCESS_LAB
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ConsoleMode.ControllerAccess;

// Hyper-V can render only the host cursor. This diagnostic overlay exists only in the lab build.
internal sealed class LabCursor : Form
{
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var value = base.CreateParams; value.ExStyle |= 0x08000000 | 0x20 | 0x80; return value; }
    }
    internal LabCursor()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        ClientSize = new(25, 25);
        StartPosition = FormStartPosition.Manual;
    }
    internal void Tick(bool visible)
    {
        if (visible)
        {
            var position = Cursor.Position;
            Location = new(position.X - 12, position.Y - 12);
            if (!Visible) Show();
            SetWindowPos(Handle, -1, position.X - 12, position.Y - 12, 0, 0, 0x0011);
        }
        else if (Visible) Hide();
        Application.DoEvents();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var outer = new Pen(Color.Black, 5);
        using var inner = new Pen(Color.Yellow, 2);
        e.Graphics.DrawEllipse(outer, 4, 4, 16, 16);
        e.Graphics.DrawEllipse(inner, 4, 4, 16, 16);
    }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
#endif
