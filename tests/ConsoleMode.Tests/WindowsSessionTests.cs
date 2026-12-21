using System.Security.AccessControl;
using ConsoleMode.Native;

namespace ConsoleMode.Tests;

public sealed class WindowsSessionTests
{
    [Fact]
    public void Native_desktop_probe_is_read_only_and_returns_a_valid_current_identity()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.True(WindowsSession.Id >= 0);
        Assert.StartsWith("S-1-", WindowsSession.UserSid);
        Assert.EndsWith("." + WindowsSession.Id, WindowsSession.Suffix);
        var available = WindowsSession.Refresh();
        Assert.Equal(available, WindowsSession.IsInteractive);
    }

    [Fact]
    public void Lock_notification_stays_inactive_until_an_unlock_even_if_the_desktop_switch_is_late()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            WindowsSession.Notify(7);
            Assert.False(WindowsSession.IsInteractive);
            Assert.False(WindowsSession.Refresh());
            WindowsSession.Notify(9);
            Assert.False(WindowsSession.Refresh());
        }
        finally { WindowsSession.Notify(8); }
    }

    [Fact]
    public void Disconnect_notification_stops_input_before_the_console_id_changes()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            WindowsSession.Notify(2);
            Assert.False(WindowsSession.IsInteractive);
            Assert.False(WindowsSession.Refresh());
        }
        finally { WindowsSession.Notify(1); }
    }

    [Fact]
    public void Portable_profile_does_not_inherit_other_users_write_access()
    {
        if (!OperatingSystem.IsWindows()) return;
        var path = Path.Combine(Path.GetTempPath(), "ConsoleMode-private-" + Guid.NewGuid().ToString("N"));
        try
        {
            PortableProfileDirectory.Ensure(path, WindowsSession.UserSid);
            var security = new DirectoryInfo(path).GetAccessControl(System.Security.AccessControl.AccessControlSections.All);
            Assert.True(security.AreAccessRulesProtected);
            Assert.Equal(WindowsSession.UserSid, security.GetOwner(typeof(System.Security.Principal.SecurityIdentifier))!.Value);
            PortableProfileDirectory.Ensure(path, WindowsSession.UserSid);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path); }
    }
}
