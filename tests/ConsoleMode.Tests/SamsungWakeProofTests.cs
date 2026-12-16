using System.Text.Json;
using ConsoleMode.Models;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public class SamsungWakeProofTests
{
    private const string Id = "stable-id";
    private const string Host = "192.168.1.50";
    private static readonly string Peer = new('A', 64);
    private static TvControlConfig Tv(bool optIn = true) => new()
    {
        Provider = TvControlConfig.Samsung,
        SamsungHost = Host,
        SamsungDeviceId = Id,
        SamsungMonitorId = "display",
        SamsungDetectedInput = 3,
        SamsungProgress = SamsungStage.InputConfirmed,
        SamsungProfiles = SamsungPreferences.Remember(null, null, Id, new(StandbyAfterWake: optIn))
    };

    private static MonitorInfo Screen(string id = "display", int port = 3, string path = "") => new()
    {
        DevicePath = path, MonitorId = id, ShortId = "SAM1234", HdmiInput = port, IsPrimary = true, IsActive = true,
        ActiveLayout = new("desktop", id, "", 32, 1920, 1080, 240, 0, 0)
    };

    [Fact]
    public void Authority_requires_explicit_opt_in_a_confirmed_wake_input_and_identity()
    {
        Assert.Null(SamsungWakeProof.Create(Tv(false), Id, Peer, true));
        Assert.Null(SamsungWakeProof.Create(Tv(), Id, Peer, false));
        Assert.Null(SamsungWakeProof.Create(Tv(), "other", Peer, true));
        Assert.Null(SamsungWakeProof.Create(Tv(), Id, null, true));
        var tv = Tv();
        tv.SamsungProgress = SamsungStage.PowerConfirmed;
        Assert.Null(SamsungWakeProof.Create(tv, Id, Peer, true));
        tv.SamsungProgress = SamsungStage.InputConfirmed;
        tv.SamsungDeviceId = "";
        Assert.Null(SamsungWakeProof.Create(tv, "", Peer, true));
        Assert.Empty(SamsungPreferences.Remember(null, "00:11:22:33:44:55", null, new(StandbyAfterWake: true)));
    }

    [Fact]
    public void Only_the_matching_screen_can_arm_standby_and_it_needs_another_desktop()
    {
        var proof = SamsungWakeProof.Create(Tv(), Id, Peer, true)!;
        Assert.False(proof.Armed);
        proof.Arm(Screen("other"));
        Assert.False(proof.Armed);
        proof.Arm(Screen(port: 2));
        Assert.False(proof.Armed);
        proof.Arm(Screen());
        Assert.True(proof.Armed);
        Assert.False(proof.HasRestoredDesktop([]));
        Assert.False(proof.HasRestoredDesktop([Screen()]));
        Assert.True(proof.HasRestoredDesktop([Screen("desk")]));
        Assert.False(proof.HasRestoredDesktop([Screen("desk"), Screen("other")]));
        Assert.False(proof.HasRestoredDesktop([Screen("desk"), Screen()]));
        Assert.False(proof.HasRestoredDesktop([new MonitorInfo
        {
            IsActive = true, IsPrimary = true, Name = @"\\.\DISPLAY1",
            ActiveLayout = new("desktop", "", "", 32, 1920, 1080, 240, 0, 0)
        }]));
        proof.Arm(Screen(path: "same-connector"));
        Assert.False(proof.HasRestoredDesktop([Screen("new-id", path: "SAME-CONNECTOR")]));
        Assert.True(proof.HasRestoredDesktop([Screen("desk", path: "other-connector")]));
        Assert.False(proof.Matches(null));
        Assert.False(proof.Matches(new(Host, "", "", "") { DeviceId = "other" }));
        Assert.True(proof.Matches(new(Host, "", "", "") { DeviceId = Id }));
    }

    [Fact]
    public async Task Test_and_recovery_cannot_send_standby_and_real_session_consumes_authority_once()
    {
        var calls = 0;
        var controller = new SamsungTvController((_, _) => Task.CompletedTask,
            standby: (_, _) => { calls++; return Task.CompletedTask; });
        var tv = Tv();
        tv.SamsungWake = SamsungWakeProof.Create(tv, Id, Peer, true)!;
        tv.TurnOffOnRestore = true;
        Assert.False(tv.HasRestoreStep);
        await controller.RestoreAsync(tv, default);
        Assert.Equal(0, calls);
        tv.SamsungWake = SamsungWakeProof.Create(tv, Id, Peer, true)!;
        tv.SamsungWake.Arm(Screen());
        Assert.True(tv.HasRestoreStep);
        var saved = JsonSerializer.Serialize(tv);
        Assert.DoesNotContain(Peer, saved);
        var recovered = JsonSerializer.Deserialize<TvControlConfig>(saved)!;
        Assert.Null(recovered.SamsungWake);
        Assert.False(recovered.HasRestoreStep);
        await controller.RestoreAsync(recovered, default);
        Assert.Equal(0, calls);
        await controller.RestoreAsync(tv, default);
        await controller.RestoreAsync(tv, default);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Endpoint_and_certificate_cannot_change_mid_session()
    {
        var endpoint = SamsungIpControl.Endpoint(Host);
        var peer = new SamsungSessionCertificate(endpoint);
        Assert.False(peer.Accept(new Uri("https://192.168.1.51:1516/"), Peer));
        Assert.False(peer.Accept(endpoint, "bogus"));
        Assert.True(peer.Accept(endpoint, Peer));
        Assert.False(peer.Accept(endpoint, new string('B', 64)));
        Assert.True(peer.Accept(endpoint, Peer));
        var proof = SamsungWakeProof.Create(Tv(), Id, Peer, true)!;
        proof.Arm(Screen());
        var changed = Tv();
        changed.SamsungHost = "192.168.1.51";
        Assert.False(proof.Consume(changed));
        Assert.False(proof.Consume(Tv()));
    }
}
