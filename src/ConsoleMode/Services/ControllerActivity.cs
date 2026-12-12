namespace ConsoleMode.Services;

/// <summary>Global shortcuts and connection notifications have their own lifetimes.
/// Only the visible UI needs live diagnostics. A game still needs low-battery warnings.</summary>
internal readonly record struct ControllerActivity(bool MainActive, bool SessionActive, bool MenuOpen, bool TestOpen)
{
    public bool Hints => MainActive || MenuOpen;
    public bool Battery => Hints || SessionActive;
    public bool Diagnostics => MainActive && TestOpen;
}
