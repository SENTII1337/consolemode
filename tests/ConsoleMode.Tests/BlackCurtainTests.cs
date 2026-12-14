using ConsoleMode.Native;

namespace ConsoleMode.Tests;

public sealed class BlackCurtainTests
{
    [Fact]
    public void The_native_class_can_be_registered_and_reused_without_showing_any_windows()
    {
        if (!OperatingSystem.IsWindows()) return;

        // Empty targets exercise the actual system imports without covering the test desktop.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try { Assert.True(BlackCurtain.Show([], () => Assert.Fail())); }
            finally { BlackCurtain.Close(); }
        }
    }
}
