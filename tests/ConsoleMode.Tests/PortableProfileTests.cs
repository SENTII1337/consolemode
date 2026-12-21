using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class PortableProfileTests
{
    [Theory]
    [InlineData("hdr_backup.json")]
    [InlineData("vrr_backup.json")]
    [InlineData("focus_mode_backup.json")]
    [InlineData("display-trial.json")]
    [InlineData("cursor-hidden")]
    [InlineData("adbkey.pem")]
    public void Migration_keeps_owned_recovery_and_pairing_files(string name)
    {
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-migrate-state-" + Guid.NewGuid().ToString("N"));
        var target = PortableProfiles.DirectoryFor(root, "S-1-5-21-1");
        Directory.CreateDirectory(root);
        try
        {
            var source = Path.Combine(root, name);
            File.WriteAllText(source, "synthetic recovery or pairing data");
            PortableProfiles.Migrate(root, target, _ => true);
            Assert.True(File.Exists(Path.Combine(target, name)));
            Assert.Equal(File.ReadAllText(source), File.ReadAllText(Path.Combine(target, name)));
            File.Delete(Path.Combine(target, name));
            PortableProfiles.Migrate(root, target, _ => true);
            Assert.False(File.Exists(Path.Combine(target, name)));
            Assert.True(File.Exists(source));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Shared_portable_has_distinct_user_profiles_and_preserves_legacy_files()
    {
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-profiles-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var original = Path.Combine(root, "config.json");
            var journal = Path.Combine(root, "session.json");
            File.WriteAllText(original, "parent settings");
            File.WriteAllText(journal, "parent restore journal");
            var parent = PortableProfiles.DirectoryFor(root, "S-1-5-21-1");
            var child = PortableProfiles.DirectoryFor(root, "S-1-5-21-2");
            Assert.NotEqual(parent, child);
            PortableProfiles.Migrate(root, child, _ => false);
            Assert.False(File.Exists(Path.Combine(child, "config.json")));
            Assert.False(File.Exists(Path.Combine(child, "session.json")));
            PortableProfiles.Migrate(root, parent, _ => true);
            Assert.Equal("parent settings", File.ReadAllText(Path.Combine(parent, "config.json")));
            Assert.Equal("parent restore journal", File.ReadAllText(Path.Combine(parent, "session.json")));
            File.WriteAllText(original, "old version edited");
            PortableProfiles.Migrate(root, parent, _ => true);
            Assert.Equal("parent settings", File.ReadAllText(Path.Combine(parent, "config.json")));
            Assert.Equal("old version edited", File.ReadAllText(original));
            Assert.Throws<ArgumentException>(() => PortableProfiles.DirectoryFor(root, "../other"));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Migration_never_overwrites_an_existing_user_profile()
    {
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-profile-" + Guid.NewGuid().ToString("N"));
        var target = PortableProfiles.DirectoryFor(root, "S-1-5-21-3");
        Directory.CreateDirectory(target);
        try
        {
            File.WriteAllText(Path.Combine(root, "config.json"), "legacy");
            File.WriteAllText(Path.Combine(target, "config.json"), "current");
            PortableProfiles.Migrate(root, target, _ => true);
            Assert.Equal("current", File.ReadAllText(Path.Combine(target, "config.json")));
            Assert.Equal("legacy", File.ReadAllText(Path.Combine(root, "config.json")));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void Media_without_private_ACLs_uses_user_local_storage_without_copying_other_profiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "ConsoleMode-fallback-" + Guid.NewGuid().ToString("N"));
        var fallback = PortableProfiles.Fallback(root, Path.Combine(root, "first"));
        try
        {
            var selected = PortableProfiles.Prepare(Path.Combine(root, "shared"), "S-1-5-21-1", fallback,
                _ => throw new NotSupportedException());
            Assert.Equal(fallback, selected);
            Assert.True(Directory.Exists(selected));
            Assert.NotEqual(fallback, PortableProfiles.Fallback(root, Path.Combine(root, "second")));
            Assert.False(File.Exists(Path.Combine(selected, "config.json")));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
