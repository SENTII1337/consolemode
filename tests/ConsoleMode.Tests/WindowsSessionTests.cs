using System.Security.AccessControl;
using System.Runtime.InteropServices;
using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class WindowsSessionTests
{
    [Fact]
    public void Migrated_pairing_file_keeps_the_private_destination_permissions()
    {
        if (!OperatingSystem.IsWindows()) return;
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-migrate-private-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var user = new System.Security.Principal.SecurityIdentifier(WindowsSession.UserSid);
            var users = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null);
            var source = Path.Combine(root, "adbkey.pem");
            File.WriteAllText(source, "synthetic pairing placeholder");
            var security = new FileSecurity();
            security.SetOwner(user);
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(users, FileSystemRights.Read, AccessControlType.Allow));
            new FileInfo(source).SetAccessControl(security);
            var target = PortableProfiles.DirectoryFor(root, WindowsSession.UserSid);
            PortableProfileDirectory.Ensure(target, WindowsSession.UserSid);
            PortableProfiles.Migrate(root, target, _ => true);
            var copy = new FileInfo(Path.Combine(target, "adbkey.pem"));
            Assert.Equal("synthetic pairing placeholder", File.ReadAllText(copy.FullName));
            var rules = copy.GetAccessControl().GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier));
            foreach (FileSystemAccessRule rule in rules)
                Assert.False(rule.IdentityReference.Value == users.Value && rule.AccessControlType == AccessControlType.Allow);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Window_notifications_ignore_other_sessions_and_stop_after_disposal()
    {
        if (!OperatingSystem.IsWindows()) return;
        var window = CreateWindowExW(0, "STATIC", "", 0x80000000, 0, 0, 1, 1, 0, 0, 0, 0);
        Assert.NotEqual(0, window);
        try
        {
            var available = WindowsSession.Refresh();
            using var signals = new SessionSignals(window, () => { }, () => { }, _ => { });
            SendMessageW(window, 0x2B1, 7, WindowsSession.Id + 1);
            Assert.Equal(available, WindowsSession.IsInteractive);
            SendMessageW(window, 0x2B1, 7, WindowsSession.Id);
            Assert.False(WindowsSession.IsInteractive);
            SendMessageW(window, 0x2B1, 8, WindowsSession.Id + 1);
            Assert.False(WindowsSession.Refresh());
            SendMessageW(window, 0x2B1, 8, WindowsSession.Id);
            Assert.Equal(available, WindowsSession.IsInteractive);
            signals.Dispose();
            SendMessageW(window, 0x2B1, 7, WindowsSession.Id);
            Assert.Equal(available, WindowsSession.IsInteractive);
        }
        finally { WindowsSession.Notify(8); Assert.True(DestroyWindow(window)); }
    }

    [Fact]
    public void Failed_window_attachment_releases_the_fallback_timer_on_dispose()
    {
        if (!OperatingSystem.IsWindows()) return;
        var signals = new SessionSignals(0, () => { }, () => { }, _ => { });
        var field = typeof(SessionSignals).GetField("_sessionFallback", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var timer = Assert.IsType<System.Threading.Timer>(field.GetValue(signals));
        try
        {
            signals.Dispose();
            signals.Dispose();
            Assert.False(timer.Change(Timeout.Infinite, Timeout.Infinite));
        }
        finally { signals.Dispose(); timer.Dispose(); }
    }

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
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);
}
