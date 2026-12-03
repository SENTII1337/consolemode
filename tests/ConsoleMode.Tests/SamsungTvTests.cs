using ConsoleMode.Models;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class SamsungTvTests
{
    [Fact]
    public async Task Configured_input_selection_runs_after_wake_and_propagates_failures()
    {
        var actions = new List<string>();
        var controller = new SamsungTvController(
            (_, _) => { actions.Add("wake"); return Task.CompletedTask; },
            (_, _, _) => { actions.Add("select"); throw new TvControlException("unsupported"); });
        await Assert.ThrowsAsync<TvControlException>(() => controller.TurnOnAsync(new()
        {
            MacAddress = "00:11:22:33:44:55", SamsungHost = "192.168.1.50"
        }, TimeSpan.Zero, default));
        Assert.Equal(new[] { "wake", "select" }, actions);
    }

    [Fact]
    public async Task Empty_samsung_address_preserves_wake_only_even_with_old_android_host()
    {
        var selected = false;
        var config = new TvControlConfig
        {
            Host = "192.168.1.20", MacAddress = "00:11:22:33:44:55", SamsungDetectedInput = 3
        };
        var controller = new SamsungTvController((_, _) => Task.CompletedTask,
            (_, _, _) => { selected = true; return Task.CompletedTask; });
        await controller.TurnOnAsync(config, TimeSpan.Zero, default);
        Assert.False(selected);
        Assert.Null(config.SamsungDetectedInput);
    }

    [Fact]
    public void Detected_input_is_not_persisted_as_a_stale_port()
    {
        var config = new TvControlConfig { SamsungHost = "192.168.1.50", SamsungDetectedInput = 3, SamsungMonitorId = "display" };
        var restored = System.Text.Json.JsonSerializer.Deserialize<TvControlConfig>(System.Text.Json.JsonSerializer.Serialize(config))!;
        Assert.Equal(config.SamsungHost, restored.SamsungHost);
        Assert.Null(restored.SamsungDetectedInput);
        Assert.Empty(restored.SamsungMonitorId);
    }

    [Fact]
    public async Task Wake_sends_to_configured_mac_without_requiring_a_host_or_pairing()
    {
        byte[]? sent = null;
        using var cts = new CancellationTokenSource();
        var controller = new SamsungTvController((mac, ct) =>
        {
            sent = mac;
            Assert.Equal(cts.Token, ct);
            return Task.CompletedTask;
        });
        await controller.TurnOnAsync(new() { MacAddress = "00:11:22:33:44:55" }, TimeSpan.Zero, cts.Token);
        Assert.Equal(new byte[] { 0, 0x11, 0x22, 0x33, 0x44, 0x55 }, sent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("00:00:00:00:00:00")]
    [InlineData("FF:FF:FF:FF:FF:FF")]
    [InlineData("01:11:22:33:44:55")]
    public async Task Invalid_or_non_device_mac_never_sends(string mac)
    {
        var calls = 0;
        var controller = new SamsungTvController((_, _) => { calls++; return Task.CompletedTask; });
        await Assert.ThrowsAsync<TvControlException>(() =>
            controller.TurnOnAsync(new() { MacAddress = mac }, TimeSpan.Zero, default));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Restore_ignores_stale_android_commands_and_standby_setting()
    {
        var calls = 0;
        var controller = new SamsungTvController((_, _) => { calls++; return Task.CompletedTask; });
        await controller.RestoreAsync(new() { TurnOffOnRestore = true, RestoreCommand = "input keyevent 3" }, default);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Cancelled_wake_never_sends()
    {
        var calls = 0;
        var controller = new SamsungTvController((_, _) => { calls++; return Task.CompletedTask; });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            controller.TurnOnAsync(new() { MacAddress = "00:11:22:33:44:55" }, TimeSpan.Zero, new(true)));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Send_failure_is_not_reported_as_success()
    {
        var controller = new SamsungTvController((_, _) => Task.FromException(new IOException("send failed")));
        await Assert.ThrowsAsync<IOException>(() =>
            controller.TurnOnAsync(new() { MacAddress = "00:11:22:33:44:55" }, TimeSpan.Zero, default));
    }

    [Fact]
    public void Samsung_settings_survive_serialization()
    {
        var config = new TvControlConfig { Provider = TvControlConfig.Samsung, MacAddress = "00:11:22:33:44:55" };
        var restored = System.Text.Json.JsonSerializer.Deserialize<TvControlConfig>(System.Text.Json.JsonSerializer.Serialize(config))!;
        Assert.Equal(TvControlConfig.Samsung, restored.Provider);
        Assert.Equal(config.MacAddress, restored.MacAddress);
        Assert.True(restored.IsEnabled);
    }
}
