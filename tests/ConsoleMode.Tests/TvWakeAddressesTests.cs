using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class TvWakeAddressesTests
{
    private const string Samsung = "AA:BB:CC:11:22:33";
    private const string Android = "22:33:44:55:66:77";
    private static TvControlConfig Reload(TvControlConfig tv) =>
        JsonSerializer.Deserialize<TvControlConfig>(JsonSerializer.Serialize(tv))!;

    [Theory]
    [InlineData(TvControlConfig.Samsung, TvControlConfig.AndroidTv)]
    [InlineData(TvControlConfig.AndroidTv, TvControlConfig.Samsung)]
    public void A_legacy_active_address_is_only_for_its_original_provider(string original, string other)
    {
        var tv = new TvControlConfig { Provider = original, MacAddress = Samsung };
        Assert.Equal(Samsung, TvWakeAddresses.For(tv, original));
        TvWakeAddresses.Switch(tv, other);
        Assert.Empty(tv.MacAddress);
        TvWakeAddresses.Switch(tv, original);
        Assert.Equal(Samsung, tv.MacAddress);
    }

    [Fact]
    public void Two_addresses_and_the_stable_device_identity_survive_disabling_and_reloading()
    {
        var tv = new TvControlConfig { Provider = TvControlConfig.Samsung, MacAddress = Samsung, SamsungDeviceId = "screen" };
        tv.SamsungProfiles = SamsungPreferences.Remember(null, Samsung, "screen", new() { HdmiOverride = 3 });
        TvWakeAddresses.Switch(tv, TvControlConfig.AndroidTv);
        tv.MacAddress = Android;
        TvWakeAddresses.Switch(tv, TvControlConfig.None);
        Assert.Empty(tv.MacAddress);
        tv = Reload(tv);
        TvWakeAddresses.Switch(tv, TvControlConfig.Samsung);
        Assert.Equal(Samsung, tv.MacAddress);
        Assert.Equal("screen", tv.SamsungDeviceId);
        Assert.Equal(3, SamsungPreferences.For(tv).HdmiOverride);
        TvWakeAddresses.Switch(tv, TvControlConfig.AndroidTv);
        Assert.Equal(Android, tv.MacAddress);
    }

    [Fact]
    public void Clearing_an_address_or_recovering_a_new_one_cannot_revive_a_stale_value()
    {
        var tv = new TvControlConfig { Provider = TvControlConfig.Samsung, MacAddress = Samsung };
        TvWakeAddresses.Switch(tv, TvControlConfig.None);
        TvWakeAddresses.Switch(tv, TvControlConfig.Samsung);
        tv.MacAddress = "";
        TvWakeAddresses.Switch(tv, TvControlConfig.None);
        TvWakeAddresses.Switch(tv, TvControlConfig.Samsung);
        Assert.Empty(tv.MacAddress);
        tv.MacAddress = Android;
        TvWakeAddresses.Switch(tv, TvControlConfig.None);
        Assert.Equal(Android, TvWakeAddresses.For(Reload(tv), TvControlConfig.Samsung));
    }

    [Theory]
    [InlineData("tv.invalid", "", Samsung, "")]
    [InlineData("", "tv.invalid", "", Samsung)]
    [InlineData("one.invalid", "two.invalid", "", "")]
    [InlineData("", "", "", "")]
    public void A_disabled_legacy_address_requires_an_unambiguous_host(
        string hostSamsung, string hostAndroid, string expectedSamsung, string expectedAndroid)
    {
        var tv = new TvControlConfig { SamsungHost = hostSamsung, Host = hostAndroid, MacAddress = Samsung };
        Assert.Equal(expectedSamsung, TvWakeAddresses.For(tv, TvControlConfig.Samsung));
        Assert.Equal(expectedAndroid, TvWakeAddresses.For(tv, TvControlConfig.AndroidTv));
        Assert.Equal(Samsung, tv.MacAddress);
    }
}
