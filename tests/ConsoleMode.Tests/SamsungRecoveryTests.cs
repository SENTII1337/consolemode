using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class SamsungRecoveryTests
{
    private const string SavedMac = "00:11:22:33:44:55";
    private static SamsungDiscoveredTv Tv(string host = "192.168.1.50", string mac = SavedMac, string id = "tv-1") =>
        new(host, "Living room", "QE55Q77D", mac) { DeviceId = id };

    [Theory]
    [InlineData("", "tv-1", SavedMac, "tv-1")]
    [InlineData(SavedMac, "", SavedMac, "tv-1")]
    [InlineData("00:11:22:33:44:66", "tv-1", "00:11:22:33:44:66", "tv-1")]
    [InlineData("", "tv-2", "", "tv-2")]
    [InlineData("00:11:22:33:44:66", "", "00:11:22:33:44:66", "")]
    [InlineData("", "", "", "")]
    public void Discovery_only_fills_missing_fields_when_the_same_tv_is_identified(
        string mac, string id, string expectedMac, string expectedId)
    {
        var saved = new TvControlConfig { Provider = TvControlConfig.Samsung, MacAddress = SavedMac, SamsungDeviceId = "tv-1" };
        var found = Tv("192.168.1.80", mac, id);
        SamsungRecovery.Select(saved, found);
        Assert.Equal(found.Host, saved.SamsungHost);
        Assert.Equal(expectedMac, saved.MacAddress);
        Assert.Equal(expectedId, saved.SamsungDeviceId);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public void Learning_a_stable_id_keeps_mac_preferences_without_overwriting_a_known_device(bool known, int hdmi)
    {
        var saved = new TvControlConfig { Provider = TvControlConfig.Samsung, MacAddress = SavedMac };
        saved.SamsungProfiles = SamsungPreferences.Remember(null, SavedMac, "", new() { HdmiOverride = 3 });
        if (known) saved.SamsungProfiles = SamsungPreferences.Remember(saved.SamsungProfiles, SavedMac, "tv-1", new() { HdmiOverride = 2 });
        SamsungRecovery.Select(saved, Tv());
        Assert.Equal(hdmi, SamsungPreferences.For(saved).HdmiOverride);
    }

    [Fact]
    public async Task Healthy_verified_endpoint_does_not_scan_the_network()
    {
        var saved = Tv();
        var scans = 0;
        var result = await SamsungRecovery.ResolveAsync(saved.Host, "00-11-22-33-44-55", saved.DeviceId,
            (host, _) => { Assert.Equal(saved.Host, host); return Task.FromResult<SamsungDiscoveredTv?>(saved); },
            _ => { scans++; return Task.FromResult<IReadOnlyList<SamsungDiscoveredTv>>([]); }, default);
        Assert.Equal(saved, result);
        Assert.Equal(0, scans);
    }

    [Fact]
    public async Task Reused_ip_is_rejected_and_saved_identity_follows_dhcp()
    {
        var unrelated = Tv(mac: "00:11:22:33:44:66", id: "tv-2");
        var moved = Tv(host: "192.168.1.80");
        var result = await SamsungRecovery.ResolveAsync("192.168.1.50", SavedMac, "tv-1",
            (_, _) => Task.FromResult<SamsungDiscoveredTv?>(unrelated),
            _ => Task.FromResult<IReadOnlyList<SamsungDiscoveredTv>>([unrelated, moved]), default);
        Assert.Equal(moved, result);
    }

    [Fact]
    public async Task A_single_unrelated_tv_never_replaces_the_configured_one()
    {
        var unrelated = Tv(mac: "00:11:22:33:44:66", id: "tv-2");
        var result = await SamsungRecovery.ResolveAsync("192.168.1.50", SavedMac, "tv-1",
            (_, _) => Task.FromResult<SamsungDiscoveredTv?>(null),
            _ => Task.FromResult<IReadOnlyList<SamsungDiscoveredTv>>([unrelated]), default);
        Assert.Null(result);
        Assert.Null(SamsungDiscovery.ChooseAutomatic([unrelated], "192.168.1.50", SavedMac, "tv-1"));
    }

    [Fact]
    public void Opaque_device_identity_can_follow_a_change_of_network_interface()
    {
        var wired = Tv(mac: "02:11:22:33:44:99");
        Assert.True(SamsungRecovery.Matches(wired, SavedMac, "tv-1"));
        Assert.False(SamsungRecovery.Matches(Tv(id: "tv-2"), SavedMac, "tv-1"));
        Assert.True(SamsungRecovery.Matches(Tv(id: ""), SavedMac, "tv-1"));
        Assert.True(SamsungRecovery.Matches(Tv(), "00-11-22-33-44-55", ""));
    }

    [Fact]
    public void Ambiguous_discoveries_and_missing_identity_do_not_select_any_tv()
    {
        Assert.Null(SamsungRecovery.FindMatch([Tv(), Tv(host: "192.168.1.80")], SavedMac, "tv-1"));
        Assert.Null(SamsungRecovery.FindMatch([Tv()], "", ""));
    }

    [Fact]
    public async Task Saved_address_that_wakes_promptly_avoids_discovery()
    {
        var reads = 0;
        var result = await SamsungRecovery.ResolveAsync("192.168.1.50", SavedMac, "tv-1",
            (_, _) => Task.FromResult<SamsungDiscoveredTv?>(++reads == 1 ? null : Tv()),
            _ => throw new InvalidOperationException("discovery should not run"), default);
        Assert.Equal(Tv(), result);
        Assert.Equal(2, reads);
    }

    [Fact]
    public async Task Saved_address_is_rechecked_when_it_wakes_during_discovery()
    {
        var scanned = false;
        var result = await SamsungRecovery.ResolveAsync("192.168.1.50", SavedMac, "tv-1",
            (_, _) => Task.FromResult<SamsungDiscoveredTv?>(scanned ? Tv() : null),
            _ => { scanned = true; return Task.FromResult<IReadOnlyList<SamsungDiscoveredTv>>([]); }, default);
        Assert.Equal(Tv(), result);
    }

    [Fact]
    public async Task Ambiguity_cannot_be_overridden_by_a_late_answer_on_the_old_ip()
    {
        var reads = 0;
        var result = await SamsungRecovery.ResolveAsync("192.168.1.50", SavedMac, "tv-1",
            (_, _) => Task.FromResult<SamsungDiscoveredTv?>(++reads == 1 ? Tv(id: "different") : Tv()),
            _ => Task.FromResult<IReadOnlyList<SamsungDiscoveredTv>>([Tv(), Tv("192.168.1.60")]), default);
        Assert.Null(result);
        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task No_identity_never_starts_network_work()
    {
        var result = await SamsungRecovery.ResolveAsync("192.168.1.50", "", "",
            (_, _) => throw new InvalidOperationException(), _ => throw new InvalidOperationException(), default);
        Assert.Null(result);
    }

    [Fact]
    public async Task A_result_arriving_after_cancellation_is_ignored()
    {
        using var cts = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SamsungRecovery.ResolveAsync(
            "192.168.1.50", SavedMac, "tv-1",
            (_, _) => { cts.Cancel(); return Task.FromResult<SamsungDiscoveredTv?>(Tv()); },
            _ => throw new InvalidOperationException(), cts.Token));
    }

    [Fact]
    public void Identity_is_not_decoded_as_a_display_label_or_silently_truncated()
    {
        static SamsungDiscoveredTv? Parse(string id) =>
            SamsungDiscovery.Parse(JsonSerializer.Serialize(new { type = "Samsung SmartTV", device = new { model = "q", id } }),
                "192.168.1.50", SavedMac);
        Assert.Equal("tv&amp;1", Parse("tv&amp;1")!.DeviceId);
        Assert.NotEqual(Parse("tv&amp;1")!.DeviceId, Parse("tv&1")!.DeviceId);
        Assert.Null(Parse("tv\r1"));
        Assert.Null(Parse(new string('t', 257)));
        Assert.Null(SamsungDiscovery.Parse("""{"type":"Samsung SmartTV","device":{"model":"a","id":"a","id":"b"}}""",
            "192.168.1.50", SavedMac));
        Assert.Null(SamsungDiscovery.Parse("""{"type":"Samsung SmartTV","device":{"model":"a","id":"a","id":null}}""",
            "192.168.1.50", SavedMac));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("192.168.123")]
    [InlineData("203.0.113.1")]
    [InlineData("example.invalid")]
    [InlineData("0xa000001")]
    public void Remote_commands_require_a_canonical_private_ipv4_address(string host) =>
        Assert.Throws<TvControlException>(() => SamsungIpControl.Endpoint(host));

    [Fact]
    public void Only_the_selected_unambiguous_samsung_display_can_supply_the_hdmi_input()
    {
        var selected = new MonitorInfo { Name = "D1", MonitorId = "tv", ShortId = "SAM123", HdmiInput = 2 };
        var other = new MonitorInfo { Name = "D2", MonitorId = "desk", ShortId = "DEL", HdmiInput = 4 };
        Assert.Equal(2, HdmiEdid.SamsungInput([other, selected], "tv"));
        Assert.Null(HdmiEdid.SamsungInput([other], "tv"));
        Assert.Null(HdmiEdid.SamsungInput([other, selected], "desk"));
        Assert.Null(HdmiEdid.SamsungInput([selected, selected], "tv"));
        selected.HdmiInput = 5;
        Assert.Null(HdmiEdid.SamsungInput([selected], "tv"));
    }

    [Fact]
    public async Task Cancellation_during_discovery_propagates_without_falling_back()
    {
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SamsungRecovery.ResolveAsync("192.168.1.50", SavedMac, "tv-1",
            (_, _) => Task.FromResult<SamsungDiscoveredTv?>(null),
            ct => { cancellation.Cancel(); return Task.FromCanceled<IReadOnlyList<SamsungDiscoveredTv>>(ct); }, cancellation.Token));
    }

    [Fact]
    public void Token_names_are_stable_across_dhcp_and_normalize_mac_format()
    {
        Assert.Equal(SamsungRecovery.TokenFileName(SavedMac, "tv-1"),
            SamsungRecovery.TokenFileName("02:11:22:33:44:99", "tv-1"));
        Assert.Equal(SamsungRecovery.TokenFileName(SavedMac, ""),
            SamsungRecovery.TokenFileName("00-11-22-33-44-55", ""));
        Assert.NotEqual(SamsungRecovery.TokenFileName(SavedMac, "tv-1"),
            SamsungRecovery.TokenFileName(SavedMac, "tv-2"));
    }

    [Fact]
    public void Token_migration_tries_new_identity_then_old_identity_and_legacy_ips()
    {
        var paths = SamsungRecovery.TokenCandidates("192.168.1.50", "192.168.1.80", SavedMac, SavedMac, "", "tv-1");
        Assert.Equal(SamsungRecovery.TokenFileName(SavedMac, "tv-1"), paths[0]);
        Assert.Contains(SamsungRecovery.TokenFileName(SavedMac, ""), paths);
        Assert.Contains(SamsungRecovery.LegacyTokenFileName("192.168.1.50"), paths);
        Assert.Contains(SamsungRecovery.LegacyTokenFileName("192.168.1.80"), paths);
        Assert.Equal(paths.Count, paths.Distinct().Count());
    }

    [Fact]
    public void Device_id_persists_but_connection_update_flag_does_not()
    {
        var config = new TvControlConfig { SamsungDeviceId = "tv-1", SamsungConnectionUpdated = true };
        var restored = JsonSerializer.Deserialize<TvControlConfig>(JsonSerializer.Serialize(config))!;
        Assert.Equal("tv-1", restored.SamsungDeviceId);
        Assert.False(restored.SamsungConnectionUpdated);
    }

    [Fact]
    public void Discovery_reads_device_id_without_trusting_the_reported_ip()
    {
        const string json = """
            {"type":"Samsung SmartTV","device":{"modelName":"QE55Q77D","id":"tv-1","ip":"203.0.113.1"}}
            """;
        var tv = SamsungDiscovery.Parse(json, "192.168.1.50", null)!;
        Assert.Equal("tv-1", tv.DeviceId);
        Assert.Equal("192.168.1.50", tv.Host);
    }
}
