using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class ControllerWakeTests
{
    [Theory]
    [InlineData(@"USB\VID_045E&PID_02FE\6&1A2B3C&0&3_0", "XboxWirelessAdapter", WakeDeviceKind.XboxAdapter)]
    [InlineData(@"USB\VID_045E&PID_02E6\5&ABC&0&2_0", "Net", WakeDeviceKind.XboxAdapter)]
    [InlineData(@"USB\VID_8087&PID_0033\5&2A&0&10_0", "Bluetooth", WakeDeviceKind.Bluetooth)]
    [InlineData(@"PCI\VEN_8086&DEV_51F1\3&11583659&1&A3_0", "Bluetooth", WakeDeviceKind.Bluetooth)]
    [InlineData(@"BTHENUM\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002045E_PID&0B13\8&1_0", "Bluetooth", WakeDeviceKind.None)]
    [InlineData(@"HID\VID_045E&PID_0B12&IG_00\8&2A&0&0000_0", "HIDClass", WakeDeviceKind.Controller)]
    [InlineData(@"USB\VID_045E&PID_0B12\3032363030303536_0", "XnaComposite", WakeDeviceKind.Controller)]
    [InlineData(@"USB\VID_054C&PID_0CE6&MI_03\7&1_0", "HIDClass", WakeDeviceKind.Controller)]
    [InlineData(@"USB\VID_2DC8&PID_3106\8&1_0", "HIDClass", WakeDeviceKind.Controller)]
    [InlineData(@"HID\VID_046D&PID_C547&MI_00\A&26C66045&0&0000_0", "Mouse", WakeDeviceKind.None)]
    [InlineData(@"HID\VID_045E&PID_07B2&MI_00\8&1_0", "Keyboard", WakeDeviceKind.None)]
    [InlineData(@"PCI\VEN_10EC&DEV_8168&SUBSYS_E0001458&REV_16\1CF_0", "Net", WakeDeviceKind.None)]
    [InlineData(@"USB\VID_054C&PID_1234\1_0", "HIDClass", WakeDeviceKind.None)]
    [InlineData(@"USB\VID_054C&PID_0CE6\1_0", "AudioEndpoint", WakeDeviceKind.None)]
    [InlineData(@"USB\ROOT_HUB30\0_0", "USB", WakeDeviceKind.None)]
    [InlineData(@"HID\VID_046D&PID_C547&MI_02\foo_0", "HIDClass", WakeDeviceKind.None)]
    [InlineData(@"BTHENUM\DEV_054C\id_0", "Bluetooth", WakeDeviceKind.None)]
    [InlineData("", "Bluetooth", WakeDeviceKind.None)]
    public void Devices_are_told_apart_by_instance_id_and_class(string instance, string pnpClass, WakeDeviceKind expected) =>
        Assert.Equal(expected, ControllerWake.Classify(instance, pnpClass));

    [Fact]
    public void Only_controller_devices_are_kept_adapter_first()
    {
        var devices = new[]
        {
            new WakeDevice(@"HID\VID_046D&PID_C547&MI_00\A_0", "Mouse", "Mouse", true),
            new WakeDevice(@"USB\VID_8087&PID_0033\5_0", "Intel Bluetooth", "Bluetooth", false),
            new WakeDevice(@"USB\VID_045E&PID_02FE\6_0", "Xbox Wireless Adapter", "XboxWirelessAdapter", false),
        };
        var relevant = ControllerWake.Relevant(devices);
        Assert.Equal(["Xbox Wireless Adapter", "Intel Bluetooth"], relevant.Select(d => d.Name));
    }

    [Theory]
    [InlineData(@"USB\VID_8087&PID_0033\5&2A&0&10_0", @"USB\VID_8087&PID_0033\5&2A&0&10")]
    [InlineData(@"USB\X\Y_12", @"USB\X\Y")]
    [InlineData(@"USB\X\Y_ab", @"USB\X\Y_ab")]
    [InlineData(@"USB\X\Y", @"USB\X\Y")]
    public void The_wmi_suffix_is_dropped_from_the_device_id(string instance, string expected) =>
        Assert.Equal(expected, ControllerWake.DeviceId(instance));

    [Fact]
    public void Enable_requires_one_present_unarmed_target_after_the_uac_prompt()
    {
        var device = new WakeDevice(@"USB\VID_045E&PID_02FE\it's_0", "USB", "Net", false);
        var script = ControllerWake.EnableScript(device);
        Assert.Contains(ControllerWake.Encode(device.InstanceName), script);
        Assert.Contains(ControllerWake.Encode(device.PnpClass), script);
        Assert.Contains("$_.PNPClass -eq $class", script);
        Assert.DoesNotContain("it's", script);
        Assert.Contains("$_.InstanceName -eq $id", script);
        Assert.Contains("$found.Count -ne 1 -or $node.Count -ne 1", script);
        Assert.True(script.IndexOf("exit", StringComparison.Ordinal) < script.IndexOf("Set-CimInstance", StringComparison.Ordinal));
        Assert.Throws<ArgumentException>(() => ControllerWake.EnableScript(device with { Armed = true }));
        Assert.Throws<ArgumentException>(() => ControllerWake.EnableScript(device with { InstanceName = @"USB\ROOT_HUB30\x_0" }));
    }

    [Theory]
    [InlineData(5, "", WakeState.AccessDenied)]
    [InlineData(1, "OK", WakeState.ProcessFailed)]
    [InlineData(0, " ", WakeState.EmptyOutput)]
    [InlineData(0, "{", WakeState.InvalidJson)]
    [InlineData(0, "null", WakeState.InvalidData)]
    [InlineData(0, "[]", WakeState.EmptyList)]
    [InlineData(0, "{\"Wake\":[],\"Present\":[]}", WakeState.EmptyList)]
    [InlineData(0, "{\"Wake\":[{}],\"Present\":[]}", WakeState.InvalidData)]
    public void Missing_evidence_is_distinct_from_an_empty_inventory(int exit, string data, WakeState expected) =>
        Assert.Equal(expected, ControllerWake.ReadResult(exit, data).State);

    private static WakeReport Probe(string wake, string present) =>
        ControllerWake.ReadResult(0, $$"""{"Wake":[{{wake}}],"Present":[{{present}}]}""");

    private const string Mouse = """{"InstanceName":"HID\\MOUSE\\1_0","Enable":true}""";
    private const string MousePnp = """{"Id":"HID\\MOUSE\\1","Class":"Mouse","Name":"Mysz zgodna z HID"}""";
    private const string Radio = """{"Id":"USB\\BT\\1","Class":"Bluetooth","Name":"Radio"}""";

    [Fact]
    public void No_pnp_match_filtered_device_and_genuine_radio_without_wake_are_distinct()
    {
        Assert.Equal(WakeState.Unmatched, Probe(Mouse, "").State);
        Assert.Equal(WakeState.Filtered, Probe(Mouse, MousePnp).State);
        var result = Probe(Mouse, MousePnp + "," + Radio);
        Assert.Equal(WakeState.RadioUnavailable, result.State);
        Assert.Empty(result.Devices);
        Assert.Equal(1, result.Matched);
        Assert.Equal("Radio", result.Radio);
    }

    [Fact]
    public void Missing_class_needs_corroboration_and_armed_device_does_not_need_uac()
    {
        const string wake = """{"InstanceName":"usb\\bt\\1_12","Enable":true}""";
        const string missing = """{"Id":"USB\\BT\\1","Name":"Bluetooth"}""";
        Assert.Equal(WakeState.Unmatched, Probe(wake, missing).State);
        var ready = Probe(wake, """{"Id":"USB\\BT\\1","Service":"BTHUSB"}""");
        Assert.Equal(WakeState.Armed, ready.State);
        Assert.True(Assert.Single(ready.Devices).Armed);
        Assert.Equal(WakeState.Unmatched, Probe(wake + "," + wake, Radio).State);
    }

    [Fact]
    public void Trace_the_paired_pad_to_its_actual_radio_even_when_names_are_duplicated()
    {
        var present = Radio + "," + """
            {"Id":"USB\\BT\\2","Class":"Bluetooth","Name":"Radio"},
            {"Id":"BTH\\MS_BTHBRB\\hub","Class":"Bluetooth","Parent":"USB\\BT\\2"},
            {"Id":"BTHENUM\\VID&0002054C_PID&0CE6\\dev","Class":"HIDClass","Parent":"BTH\\MS_BTHBRB\\hub"}
            """;
        var wake = """{"InstanceName":"USB\\BT\\1_0","Enable":true}""";
        Assert.Equal(WakeState.RadioUnavailable, Probe(wake, present).State);
        var linked = Probe(wake + """,{"InstanceName":"USB\\BT\\2_0","Enable":false}""", present);
        Assert.Equal(WakeState.Available, linked.State);
        Assert.Equal(1, linked.LinkedRadios);
        Assert.Equal(@"USB\BT\2_0", Assert.Single(linked.Devices).InstanceName);
    }

    [Fact]
    public void Devices_still_off_after_turning_on_are_reported()
    {
        var adapter = new WakeDevice(@"USB\VID_045E&PID_02FE\6_0", "Xbox Wireless Adapter", "XboxWirelessAdapter", false);
        var radio = new WakeDevice(@"USB\VID_8087&PID_0033\5_0", "Intel Bluetooth", "Bluetooth", false);

        Assert.Empty(ControllerWake.StillOff([adapter, radio], [adapter with { Armed = true }, radio with { Armed = true }]));
        Assert.Equal([radio], ControllerWake.StillOff([adapter, radio], [adapter with { Armed = true }, radio]));
        // Gone from the list (unplugged), or the list couldn't be read: not confirmed.
        Assert.Equal([radio], ControllerWake.StillOff([adapter, radio], [adapter with { Armed = true }]));
        Assert.Equal([adapter, radio], ControllerWake.StillOff([adapter, radio], null));
    }

    [Fact]
    public void Scripts_are_encoded_for_powershell_as_utf16() =>
        Assert.Equal("dwBoAG8AYQBtAGkA", ControllerWake.Encode("whoami"));

    [Fact]
    public void Missing_bluetooth_ancestry_cannot_make_an_arbitrary_radio_a_target()
    {
        const string paired = """{"Id":"BTHENUM\\VID&0002054C_PID&0CE6\\dev","Class":"HIDClass","Parent":"BTH\\missing"}""";
        const string radioWake = """{"InstanceName":"USB\\BT\\1_0","Enable":false}""";
        var report = Probe(radioWake, Radio + "," + paired);
        Assert.Equal(WakeState.Unmatched, report.State);
        Assert.Empty(report.Devices);
    }

    [Fact]
    public void A_cabled_pad_takes_priority_over_unrelated_bluetooth_for_missing_wake()
    {
        const string usb = """{"Id":"USB\\VID_054C&PID_0CE6\\pad","Class":"USB","Name":"Kontroler"}""";
        var report = Probe(Mouse, MousePnp + "," + Radio + "," + usb);
        Assert.Equal(WakeState.ControllerUnavailable, report.State);
        Assert.Empty(report.Devices);
    }

    [Fact]
    public void A_hub_is_never_an_adapter_even_when_its_class_is_wrong()
    {
        Assert.Equal(WakeDeviceKind.None, ControllerWake.Classify(@"USB\ROOT_HUB30\0_0", "Bluetooth"));
        Assert.Equal(WakeDeviceKind.None, ControllerWake.Classify(@"USB\ROOT_HUB\0_0", "XboxComposite"));
    }

    [Fact]
    public async Task A_timeout_a_denied_read_and_a_missing_process_have_separate_results()
    {
        Assert.Equal(WakeState.Timeout, (await ControllerWakeService.ReadAsync(() => throw new TimeoutException())).State);
        Assert.Equal(WakeState.AccessDenied, (await ControllerWakeService.ReadAsync(
            () => throw new System.ComponentModel.Win32Exception(5))).State);
        Assert.Equal(WakeState.ProcessFailed, (await ControllerWakeService.ReadAsync(
            () => throw new System.ComponentModel.Win32Exception(2))).State);
        Assert.Equal(WakeState.AccessDenied, (await ControllerWakeService.ReadAsync(
            () => Task.FromResult((1, "", "0x80041003")))).State);
    }

    [Fact]
    public async Task Pnp_Wmi_and_matching_counts_are_distinct_and_output_is_bounded()
    {
        var data = $$"""{"Wake":[{{Mouse}}],"Present":[{{MousePnp}},{{Radio}}]}""";
        var report = await ControllerWakeService.ReadAsync(() => Task.FromResult((0, data, "")));
        Assert.Equal(1, report.Records);
        Assert.Equal(2, report.Present);
        Assert.Equal(1, report.Matched);
        Assert.Empty(report.Devices);
        var oversized = new string(' ', ProcessRunner.MaxOutputChars + 1);
        Assert.Equal(WakeState.InvalidData, (await ControllerWakeService.ReadAsync(
            () => Task.FromResult((0, oversized, "")))).State);
    }

    [Theory]
    [InlineData("Urządzenie zgodne z HID")]
    [InlineData("HID-compliant device")]
    public void Duplicated_localized_device_names_never_match_a_different_instance(string name)
    {
        var nodes = $$"""
            {"Id":"USB\\VID_054C&PID_0CE6\\a","Class":"USB","Name":"{{name}}"},
            {"Id":"USB\\VID_054C&PID_0CE6\\b","Class":"USB","Name":"{{name}}"}
            """;
        const string wake = """{"InstanceName":"USB\\VID_054C&PID_0CE6\\a_0","Enable":false},{"InstanceName":"USB\\VID_054C&PID_0CE6\\b_12","Enable":true}""";
        var result = Probe(wake, nodes);
        Assert.Equal(WakeState.Available, result.State);
        var selected = Assert.Single(result.Devices, d => !d.Armed);
        Assert.Equal(@"USB\VID_054C&PID_0CE6\a_0", selected.InstanceName);
        Assert.Equal([selected], ControllerWake.StillOff([selected], result.Devices));
    }

    [Fact]
    public void A_bluetooth_hid_collection_and_its_radio_are_not_two_wired_controllers()
    {
        const string hid = """{"Id":"HID\\VID_054C&PID_0CE6\\pad","Class":"HIDClass","Parent":"BTHENUM\\device","Gamepad":true}""";
        const string parent = """{"Id":"BTHENUM\\device","Class":"HIDClass","Parent":"USB\\BT\\1"}""";
        const string wake = """{"InstanceName":"HID\\VID_054C&PID_0CE6\\pad_0","Enable":false}""";
        var devices = hid + "," + parent + "," + Radio;
        var report = Probe(wake, devices);
        Assert.Equal(1, report.LinkedRadios);
        Assert.Equal(WakeState.RadioUnavailable, report.State);
        Assert.Empty(report.Devices);
        var available = Probe(wake + """,{"InstanceName":"USB\\BT\\1_0","Enable":false}""", devices);
        Assert.Equal(WakeDeviceKind.Bluetooth, Assert.Single(available.Devices).Kind);
    }

    [Theory]
    [InlineData("", WakeState.Unmatched)]
    [InlineData(@"ROOT\\VIRTUAL\\1", WakeState.Unmatched)]
    [InlineData(@"BTHENUM\\device", WakeState.Unmatched)]
    [InlineData(@"USB\\VID_054C&PID_0CE6&MI_03\\1", WakeState.Available)]
    public void A_hid_pad_requires_usb_ancestry_to_be_a_wired_target(string parent, WakeState expected)
    {
        var hid = $$"""{"Id":"HID\\VID_054C&PID_0CE6\\pad","Class":"HIDClass","Parent":"{{parent}}"}""";
        const string wake = """{"InstanceName":"HID\\VID_054C&PID_0CE6\\pad_0","Enable":false}""";
        var report = Probe(wake, hid);
        Assert.Equal(expected, report.State);
        if (expected == WakeState.Available) Assert.Equal(WakeDeviceKind.Controller, Assert.Single(report.Devices).Kind);
        else Assert.Empty(report.Devices);
    }
}
