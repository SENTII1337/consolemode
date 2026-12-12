using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class SamsungPairingStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("cm-tv-pairing-").FullName;
    private static readonly string[] Names = ["current", "old-id", "old-address"];
    private string Current => Path.Combine(_dir, Names[0]);
    private string Old => Path.Combine(_dir, Names[1]);
    private string Legacy => Path.Combine(_dir, Names[2]);

    // Simulate protection and the unreadable result from a different Windows account.
    private SamsungPairingStore Store() => new(_dir, Names, s => "saved-" + s,
        s => s.StartsWith("saved-", StringComparison.Ordinal) ? s[6..] : "");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void A_legacy_pairing_is_only_migrated_after_confirmation()
    {
        File.WriteAllText(Legacy, "saved-first");
        var store = Store();
        var value = store.Load(out var migrate);
        Assert.True(migrate);
        Assert.NotNull(value);
        Assert.Equal("first", value);
        Assert.False(File.Exists(Current));
        Assert.True(store.Save(value));
        Assert.Equal("saved-first", File.ReadAllText(Current));
        Assert.Equal("saved-first", File.ReadAllText(Legacy));
        Assert.Equal("first", Store().Load(out migrate));
        Assert.False(migrate);
    }

    [Fact]
    public void Rejection_cannot_delete_a_different_pairing_or_reimport_the_old_value()
    {
        File.WriteAllText(Old, "saved-outdated");
        File.WriteAllText(Legacy, "saved-other");
        var store = Store();
        Assert.Equal("outdated", store.Load(out _));
        Assert.True(store.Reject());
        Assert.Equal("saved-other", File.ReadAllText(Legacy));
        Assert.Equal("saved-outdated", File.ReadAllText(Old));
        var retry = Store();
        Assert.Null(retry.Load(out var migrate));
        Assert.False(migrate);
        Assert.True(retry.Save("new"));
        Assert.Equal("new", Store().Load(out _));
        Assert.True(retry.Reject());
        Assert.Null(Store().Load(out _));
    }

    [Fact]
    public void A_newer_pairing_survives_late_rejection_or_migration()
    {
        var store = Store();
        Assert.Null(store.Load(out _));
        File.WriteAllText(Current, "saved-newer");
        Assert.False(store.Reject());
        Assert.False(store.Save("older"));
        Assert.Equal("saved-newer", File.ReadAllText(Current));
    }

    [Fact]
    public void Unreadable_device_file_never_falls_back_to_another_devices_address()
    {
        File.WriteAllText(Current, "unreadable");
        File.WriteAllText(Legacy, "saved-other");
        Assert.Null(Store().Load(out _));
        Assert.Equal("unreadable", File.ReadAllText(Current));
    }

    [Fact]
    public void Failed_protection_never_writes_plaintext_or_replaces_a_working_pairing()
    {
        File.WriteAllText(Current, "saved-old");
        var store = new SamsungPairingStore(_dir, Names, s => s, s => s);
        store.Load(out _);
        Assert.Throws<InvalidDataException>(() => store.Save("new"));
        Assert.Equal("saved-old", File.ReadAllText(Current));
    }

    [Fact]
    public void Oversized_files_and_invalid_values_are_refused()
    {
        File.WriteAllText(Current, new string('x', 65537));
        Assert.Throws<InvalidDataException>(() => Store().Load(out _));
        Assert.False(SamsungPairingStore.ValidToken(" "));
        Assert.False(SamsungPairingStore.ValidToken("value\n"));
        Assert.False(SamsungPairingStore.ValidToken(new string('t', 4097)));
    }
}
