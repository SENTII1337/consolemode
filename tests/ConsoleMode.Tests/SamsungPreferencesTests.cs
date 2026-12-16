using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public class SamsungPreferencesTests
{
    private const string Mac = "00:11:22:33:44:55";
    private static readonly SamsungTvOptions Custom = new(3, 25, 4);
    private static TvControlConfig Tv() => new()
    {
        Provider = TvControlConfig.Samsung,
        MacAddress = Mac,
        SamsungHost = "192.168.1.50",
        SamsungDeviceId = "one",
        SamsungProfiles = SamsungPreferences.Remember(null, Mac, "one", Custom)
    };

    [Fact]
    public void Saved_preferences_follow_a_stable_id_and_do_not_leak_to_a_different_tv()
    {
        var config = Tv();
        config.SamsungProgress = SamsungStage.InputConfirmed;
        config.SamsungAttemptsSent = 3;
        var restored = JsonSerializer.Deserialize<TvControlConfig>(JsonSerializer.Serialize(config))!;
        Assert.Equal(SamsungStage.None, restored.SamsungProgress);
        Assert.Equal(0, restored.SamsungAttemptsSent);
        restored.SamsungHost = "192.168.1.101";
        restored.MacAddress = "00:11:22:33:44:66";
        Assert.Equal(Custom, SamsungPreferences.For(restored));
        restored.SamsungDeviceId = "other";
        Assert.Equal(new SamsungTvOptions(), SamsungPreferences.For(restored));
        Assert.DoesNotContain("one", restored.SamsungProfiles.Keys.Single());
        Assert.Empty(SamsungPreferences.Remember(restored.SamsungProfiles, null, "one", new()));
    }

    [Fact]
    public void Old_settings_and_invalid_values_default_to_one_send_and_automatic_hdmi()
    {
        var old = JsonSerializer.Deserialize<TvControlConfig>("""{"HdmiInput":3,"TurnOffOnRestore":true}""")!;
        Assert.Equal(new SamsungTvOptions(), SamsungPreferences.For(old));
        var profiles = SamsungPreferences.Remember(null, Mac, "", new(500, 300, 9));
        Assert.Equal(new SamsungTvOptions(), SamsungPreferences.Find(profiles, Mac, ""));
        Assert.Empty(SamsungPreferences.Remember(null, "bogus", "", Custom));
        profiles = SamsungPreferences.Remember(null, Mac, "", Custom);
        Assert.Equal(Custom, SamsungPreferences.Find(profiles, "00-11-22-33-44-55", ""));
        Assert.Equal(new SamsungTvOptions(), SamsungPreferences.Find(profiles, Mac, "different"));
        Assert.Empty(SamsungPreferences.Normalize(new() { ["raw-name"] = Custom }));
    }

    [Fact]
    public void Retention_is_bounded_and_reading_other_devices_does_not_mutate_a_saved_snapshot()
    {
        var settings = Tv().SamsungProfiles;
        var before = settings;
        for (var i = 0; i < 80; i++)
            settings = SamsungPreferences.Remember(settings, null, $"tv-{i}", Custom);
        Assert.Equal(SamsungPreferences.MaxDevices, settings.Count);
        Assert.Equal(Custom, SamsungPreferences.Find(settings, null, "tv-79"));
        Assert.Single(before);
    }

    [Fact]
    public async Task Manual_selection_skips_edid_and_never_uses_an_android_input()
    {
        var reads = 0;
        Task<int> Detect(CancellationToken _) { reads++; return Task.FromResult(2); }
        Assert.Equal(4, await SamsungPreferences.ResolveInputAsync(Custom, Detect, default));
        Assert.Equal(0, reads);
        Assert.Equal(2, await SamsungPreferences.ResolveInputAsync(new(), Detect, default));
        Assert.Equal(1, reads);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await SamsungPreferences.ResolveInputAsync(Custom, Detect, new(true)));
    }

    [Fact]
    public async Task Wake_retries_transient_failures_without_repeating_selection_or_pairing()
    {
        var attempts = 0;
        var selections = 0;
        var delays = 0;
        var controller = new SamsungTvController((_, _) =>
        {
            if (++attempts == 1) throw new IOException();
            return Task.CompletedTask;
        }, (_, _, _) => { selections++; return Task.CompletedTask; }, (_, _) => { delays++; return Task.CompletedTask; });
        var config = Tv();
        await controller.TurnOnAsync(config, TimeSpan.Zero, default);
        Assert.Equal((3, 2, 1, 2), (attempts, delays, selections, config.SamsungAttemptsSent));
        Assert.Equal(SamsungStage.WakeSent, config.SamsungProgress);
    }

    [Fact]
    public async Task Cancellation_between_wakes_stops_without_another_packet_or_hdmi_command()
    {
        using var cts = new CancellationTokenSource();
        var sends = 0;
        var controller = new SamsungTvController((_, _) => { sends++; return Task.CompletedTask; },
            (_, _, _) => throw new InvalidOperationException(), (_, _) => { cts.Cancel(); return Task.CompletedTask; });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => controller.TurnOnAsync(Tv(), TimeSpan.Zero, cts.Token));
        Assert.Equal(1, sends);
    }
}
