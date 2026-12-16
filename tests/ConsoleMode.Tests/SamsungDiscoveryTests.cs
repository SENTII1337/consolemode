using System.Net;
using System.Text.Json;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class SamsungDiscoveryTests
{
    private static string Info(string network, string wifiMac = "00:11:22:33:44:55", string type = "Samsung SmartTV") =>
        JsonSerializer.Serialize(new
        {
            type, device = new { name = "Living room", modelName = "QE55Q77D", networkType = network, wifiMac,
                mac = "00:AA:BB:CC:DD:EE", ip = "203.0.113.1" }
        });

    [Fact]
    public void Wireless_uses_tv_wifi_mac_and_the_actual_responding_ip()
    {
        var tv = SamsungDiscovery.Parse(Info("wireless"), "192.168.1.50", "02:11:22:33:44:99")!;
        Assert.Equal("00:11:22:33:44:55", tv.MacAddress);
        Assert.Equal("192.168.1.50", tv.Host);
        Assert.Equal("QE55Q77D", tv.Model);
    }

    [Fact]
    public void Tv_names_decode_entities_for_display()
    {
        var json = Info("wireless").Replace("Living room", "55&amp;quot; QLED");
        Assert.Equal("55&quot; QLED", SamsungDiscovery.Parse(json, "192.168.1.50", null)!.Name);
        json = Info("wireless").Replace("Living room", "55&quot; QLED");
        Assert.Equal("55\" QLED", SamsungDiscovery.Parse(json, "192.168.1.50", null)!.Name);
    }

    [Fact]
    public void Wired_uses_neighbor_mac_not_inactive_wifi_or_access_point_mac()
    {
        var tv = SamsungDiscovery.Parse(Info("wired"), "192.168.1.50", "02-11-22-33-44-99")!;
        Assert.Equal("02:11:22:33:44:99", tv.MacAddress);
        Assert.Empty(SamsungDiscovery.Parse(Info("wired"), "192.168.1.50", null)!.MacAddress);
    }

    [Fact]
    public void Missing_network_type_does_not_assume_wifi()
    {
        Assert.Empty(SamsungDiscovery.Parse(Info(""), "192.168.1.50", null)!.MacAddress);
        Assert.Equal("02:11:22:33:44:99", SamsungDiscovery.Parse(Info("wireless", "invalid"),
            "192.168.1.50", "02:11:22:33:44:99")!.MacAddress);
    }

    [Theory]
    [InlineData("{}")] [InlineData("[]")]
    [InlineData("{\"type\":\"Samsung SmartTV\",\"device\":{}}")]
    public void Non_tv_or_incomplete_responses_are_not_devices(string json) =>
        Assert.Null(SamsungDiscovery.Parse(json, "192.168.1.50", null));

    [Fact]
    public void Samsung_name_alone_does_not_identify_a_tv() =>
        Assert.Null(SamsungDiscovery.Parse(Info("wired", type: "Samsung Printer"), "192.168.1.50", null));

    [Theory]
    [InlineData("00:00:00:00:00:00")] [InlineData("FF:FF:FF:FF:FF:FF")]
    [InlineData("01:11:22:33:44:55")] [InlineData("not-a-mac")]
    public void Unusable_mac_is_never_saved_as_valid(string value) => Assert.Empty(SamsungDiscovery.NormalizeMac(value));

    [Fact]
    public void Multiple_tvs_need_selection_but_saved_mac_follows_dhcp()
    {
        SamsungDiscoveredTv[] found = [new("192.168.1.60", "First", "Q77D", "00:11:22:33:44:55"),
            new("192.168.1.70", "Second", "Q77D", "00:11:22:33:44:66")];
        Assert.Null(SamsungDiscovery.ChooseAutomatic(found, "", ""));
        Assert.Equal(found[0], SamsungDiscovery.ChooseAutomatic(found, "192.168.1.50", "00-11-22-33-44-55"));
        Assert.Null(SamsungDiscovery.ChooseAutomatic(found, "192.168.1.60", "00:11:22:33:44:99"));
        Assert.Equal(found[1], SamsungDiscovery.ChooseAutomatic(found, "192.168.1.70", ""));
        Assert.Equal(found[0], SamsungDiscovery.ChooseAutomatic([found[0]], "", ""));
        Assert.Null(SamsungDiscovery.ChooseAutomatic([found[0]], "192.168.1.118", ""));
        Assert.Null(SamsungDiscovery.ChooseAutomatic([found[0]], "", "incomplete"));
        Assert.Null(SamsungDiscovery.ChooseAutomatic(found, "192.168.1.118", ""));
    }

    [Fact]
    public void Scan_respects_small_subnets_and_never_targets_self_or_broadcast()
    {
        var lan = new SamsungDiscovery.Lan(IPAddress.Parse("192.168.1.5"), IPAddress.Parse("255.255.255.248"));
        Assert.Equal(new[] { "192.168.1.1", "192.168.1.2", "192.168.1.3", "192.168.1.4", "192.168.1.6" },
            SamsungDiscovery.ScanAddresses(lan).Select(ip => ip.ToString()));
        Assert.False(SamsungDiscovery.IsOnLink(IPAddress.Parse("192.168.2.1"), lan));
        Assert.False(SamsungDiscovery.IsOnLink(IPAddress.Parse("192.168.1.7"), lan));
    }

    [Fact]
    public void Large_subnet_is_bounded_but_accepts_ssdp_from_other_on_link_ranges()
    {
        var lan = new SamsungDiscovery.Lan(IPAddress.Parse("10.2.3.4"), IPAddress.Parse("255.255.0.0"));
        Assert.Equal(253, SamsungDiscovery.ScanAddresses(lan).Count());
        Assert.True(SamsungDiscovery.IsOnLink(IPAddress.Parse("10.2.9.4"), lan));
        Assert.False(SamsungDiscovery.IsOnLink(IPAddress.Parse("10.3.9.4"), lan));
    }

    [Theory]
    [InlineData("8.8.8.8")] [InlineData("127.0.0.1")]
    [InlineData("239.255.255.250")] [InlineData("::1")]
    public void Discovery_is_restricted_to_private_ipv4_lans(string value) =>
        Assert.False(SamsungDiscovery.IsPrivate(IPAddress.Parse(value)));
}
