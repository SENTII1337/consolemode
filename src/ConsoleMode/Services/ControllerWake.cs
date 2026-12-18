using System.Text;
using System.Text.Json;

namespace ConsoleMode.Services;

public enum WakeDeviceKind { None, XboxAdapter, Bluetooth, Controller }

/// <summary>A device Windows can let wake the PC (WMI MSPower_DeviceWakeEnable) and whether it may now.</summary>
public sealed record WakeDevice(string InstanceName, string Name, string PnpClass, bool Armed, bool GamepadUsage = false)
{
    public WakeDeviceKind Kind => ControllerWake.Classify(InstanceName, PnpClass, GamepadUsage);
}

/// <summary>
/// Waking the PC from sleep with the controller (issue #155): what wakes it is the device the
/// controller talks through (the Xbox Wireless Adapter, the Bluetooth radio, or the controller
/// itself on a cable), and Windows only lets it once "Allow this device to wake the computer" is on.
/// Devices are told apart by their instance id, which, unlike the name, isn't translated.
/// </summary>
public static class ControllerWake
{
    // Xbox Wireless Adapter for Windows: the original, the slim one, and the newer revisions.
    private static readonly string[] XboxAdapterIds = ["PID_02E6", "PID_02FE", "PID_02F9", "PID_091E"];

    private static readonly string[] SonyGamepads = ["PID_0CE6", "PID_0DF2", "PID_05C4", "PID_09CC", "PID_0BA0"];

    public static WakeDeviceKind Classify(string? instanceName, string? pnpClass, bool gamepadUsage = false)
    {
        var id = (instanceName ?? "").ToUpperInvariant();
        var cls = (pnpClass ?? "").ToUpperInvariant();
        if (id.Length == 0 || cls.Length == 0 || id.StartsWith(@"USB\ROOT_HUB", StringComparison.Ordinal))
            return WakeDeviceKind.None;
        var usb = id.StartsWith(@"USB\", StringComparison.Ordinal);
        var hid = id.StartsWith(@"HID\", StringComparison.Ordinal);
        if (cls == "BLUETOOTH" && (usb || id.StartsWith(@"PCI\", StringComparison.Ordinal)))
            return WakeDeviceKind.Bluetooth;
        if (!usb && !hid) return WakeDeviceKind.None; // e.g. a paired BTHENUM device

        var hardware = id.Split('\\').ElementAtOrDefault(1)?.Split('&') ?? [];
        if (usb && hardware.Contains("VID_045E") && hardware.Any(XboxAdapterIds.Contains))
            return WakeDeviceKind.XboxAdapter;
        if (cls is "XNACOMPOSITE" or "XBOXCOMPOSITE") return WakeDeviceKind.Controller;
        if (cls is not ("HIDCLASS" or "USB")) return WakeDeviceKind.None;
        if (cls == "HIDCLASS" && (gamepadUsage || id.Contains("&IG_", StringComparison.Ordinal)))
            return WakeDeviceKind.Controller;
        if (hardware.Contains("VID_054C") && hardware.Any(SonyGamepads.Contains)
            && (cls == "HIDCLASS" || !id.Contains("&MI_", StringComparison.Ordinal)))
            return WakeDeviceKind.Controller;
        if (cls == "HIDCLASS" && hardware.Contains("VID_2DC8") && hardware.Contains("PID_3106"))
            return WakeDeviceKind.Controller;
        return WakeDeviceKind.None;
    }

    /// <summary>The controller-related devices, the adapter first, then Bluetooth, then controllers.</summary>
    public static List<WakeDevice> Relevant(IEnumerable<WakeDevice> devices) =>
        [.. devices.Where(d => d.Kind != WakeDeviceKind.None).OrderBy(d => d.Kind).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)];

    public static WakeReport ReadResult(int exitCode, string stdout, string error = "")
    {
        if (exitCode != 0)
            return new(exitCode == 5 || error.Contains("0x80070005", StringComparison.OrdinalIgnoreCase)
                || error.Contains("0x80041003", StringComparison.OrdinalIgnoreCase)
                ? WakeState.AccessDenied : WakeState.ProcessFailed);
        if (string.IsNullOrWhiteSpace(stdout)) return new(WakeState.EmptyOutput);
        try
        {
            using var json = JsonDocument.Parse(stdout);
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() == 0) return new(WakeState.EmptyList);
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("Wake", out var wake) || wake.ValueKind != JsonValueKind.Array
                || !root.TryGetProperty("Present", out var present) || present.ValueKind != JsonValueKind.Array)
                return new(WakeState.InvalidData);

            var nodes = new Dictionary<string, Device>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in present.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || Text(item, "Id") is not { Length: > 0 } id)
                    return new(WakeState.InvalidData);
                var cls = Text(item, "Class");
                if (cls.Length == 0 && Text(item, "Service").Equals("BTHUSB", StringComparison.OrdinalIgnoreCase))
                    cls = "Bluetooth";
                if (!nodes.TryAdd(id, new(id, Text(item, "Name"), cls, Text(item, "Parent"),
                    item.TryGetProperty("Gamepad", out var usage) && usage.ValueKind == JsonValueKind.True)))
                    return new(WakeState.InvalidData);
            }
            return Match(wake, nodes) with { Present = nodes.Count };
        }
        catch (JsonException) { return new(WakeState.InvalidJson); }
    }

    private sealed record Device(string Id, string Name, string Class, string Parent, bool Gamepad)
    {
        internal WakeDeviceKind Kind => Classify(Id, Class, Gamepad);
        internal bool BluetoothChild => Id.StartsWith("BTH", StringComparison.OrdinalIgnoreCase)
            || Parent.StartsWith("BTH", StringComparison.OrdinalIgnoreCase);
        internal bool UnknownTransport => Kind == WakeDeviceKind.Controller
            && Id.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase) && !BluetoothChild
            && !Parent.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase);
    }

    private static WakeReport Match(JsonElement wake, Dictionary<string, Device> nodes)
    {
        int count = wake.GetArrayLength(), matched = 0;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var devices = new List<WakeDevice>();
        foreach (var item in wake.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || Text(item, "InstanceName") is not { Length: > 0 } key
                || !item.TryGetProperty("Enable", out var enabled) || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return new(WakeState.InvalidData, count, matched);
            var id = DeviceId(key);
            if (!nodes.TryGetValue(id, out var node) || node.Class.Length == 0) continue;
            matched++;
            if (node.BluetoothChild || node.UnknownTransport || node.Kind == WakeDeviceKind.None) continue;
            if (!ids.Add(id)) return new(WakeState.Unmatched, count, matched);
            devices.Add(new(key, string.IsNullOrWhiteSpace(node.Name) ? id : node.Name, node.Class, enabled.GetBoolean(), node.Gamepad));
        }

        // A paired device is a clue to which radio is relevant, never a writable target.
        var linked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paired = false;
        foreach (var node in nodes.Values.Where(n => n.BluetoothChild
            && (n.Gamepad || n.Kind == WakeDeviceKind.Controller || n.Id.Contains("VID&0002054C_PID&0CE6", StringComparison.OrdinalIgnoreCase)
                || n.Id.Contains("VID&0002054C_PID&0DF2", StringComparison.OrdinalIgnoreCase))))
        {
            paired = true;
            var parent = node.Parent;
            for (var depth = 0; depth < 8 && nodes.TryGetValue(parent, out var ancestor); depth++)
            {
                if (ancestor.Kind == WakeDeviceKind.Bluetooth) { linked.Add(ancestor.Id); break; }
                parent = ancestor.Parent;
            }
        }
        bool Related(string id) => !paired || linked.Contains(id);
        devices.RemoveAll(d => d.Kind == WakeDeviceKind.Bluetooth && !Related(DeviceId(d.InstanceName)));
        var radio = nodes.Values.FirstOrDefault(n => n.Kind == WakeDeviceKind.Bluetooth && Related(n.Id));
        var state = devices.Count > 0 ? (devices.All(d => d.Armed) ? WakeState.Armed : WakeState.Available)
            : count == 0 ? WakeState.EmptyList
            : matched < count || paired && linked.Count == 0 || nodes.Values.Any(n => n.UnknownTransport) ? WakeState.Unmatched
            : paired && radio is not null ? WakeState.RadioUnavailable
            : nodes.Values.Any(n => !n.BluetoothChild && n.Kind == WakeDeviceKind.Controller) ? WakeState.ControllerUnavailable
            : radio is not null ? WakeState.RadioUnavailable
            : WakeState.Filtered;
        return new(state, count, matched, Relevant(devices), radio?.Name, linked.Count);
    }

    /// <summary>WMI names wake entries after the device with an "_N" suffix.</summary>
    public static string DeviceId(string instanceName)
    {
        var cut = instanceName.LastIndexOf('_');
        return cut > 0 && cut < instanceName.Length - 1 && instanceName[(cut + 1)..].All(char.IsAsciiDigit)
            ? instanceName[..cut]
            : instanceName;
    }

    // Query the present devices independently of WMI. A radio can be present without a wake entry.
    public const string QueryScript = """
        [Console]::OutputEncoding = [Text.Encoding]::UTF8
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        try {
            $stage = 10
            $wake = @(Get-CimInstance -Namespace root\wmi -ClassName MSPower_DeviceWakeEnable |
                Select-Object InstanceName,Enable)
            $ids = @{}
            foreach ($w in $wake) { $ids[($w.InstanceName -replace '_\d+$', '')] = $true }
            $stage = 11
            $pnp = @(Get-CimInstance Win32_PnPEntity -Filter 'Present = TRUE' -Property DeviceID,Name,PNPClass,Service,CompatibleID,ConfigManagerErrorCode |
                Where-Object { $_.ConfigManagerErrorCode -eq 0 -and ($ids.ContainsKey($_.DeviceID) -or
                    $_.PNPClass -in 'Bluetooth','HIDClass','USB','XboxComposite','XnaComposite','XboxWirelessAdapter' -or
                    $_.Service -eq 'BTHUSB' -or $_.DeviceID -like 'BTH*') })
            $stage = 12
            $parents = @{}
            foreach ($node in $pnp) {
                if ($node.DeviceID -notlike 'BTH*' -and $node.DeviceID -notlike 'HID\*') { continue }
                $property = Invoke-CimMethod -InputObject $node -MethodName GetDeviceProperties -ErrorAction SilentlyContinue -Arguments @{
                    devicePropertyKeys=[string[]]@('DEVPKEY_Device_Parent') }
                if ($property.ReturnValue -eq 0) { $parents[$node.DeviceID] = $property.deviceProperties[0].Data }
            }
            $present = @(foreach ($d in $pnp) {
                [pscustomobject]@{ Id=$d.DeviceID; Name=$d.Name; Class=$d.PNPClass; Service=$d.Service
                    Parent=$parents[$d.DeviceID]; Gamepad=[bool]($d.CompatibleID -match '^HID_DEVICE_(SYSTEM_GAME|UP:0001_U:000[45])$') }
            })
            ConvertTo-Json -InputObject @{ Wake=$wake; Present=$present } -Depth 4 -Compress
        } catch {
            if ($_.CategoryInfo.Category -eq 'PermissionDenied' -or $_.Exception -is [UnauthorizedAccessException] -or
                $_.Exception.HResult -in -2147024891,-2147217405) { exit 5 }
            exit $stage
        }
        """;

    public const int NotFoundExitCode = 2;

    // One immutable instance, rechecked after UAC. No wildcard or user text in the command.
    public static string EnableScript(WakeDevice device)
    {
        if (device.Armed || device.Kind == WakeDeviceKind.None) throw new ArgumentException(nameof(device));
        return $$"""
            $ErrorActionPreference = 'Stop'
            $id = [Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('{{Encode(device.InstanceName)}}'))
            $pnpId = $id -replace '_\d+$', ''
            $class = [Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('{{Encode(device.PnpClass)}}'))
            $node = @(Get-CimInstance Win32_PnPEntity -Filter 'Present = TRUE' -Property DeviceID,PNPClass,Service,ConfigManagerErrorCode |
                Where-Object { $_.DeviceID -eq $pnpId -and $_.ConfigManagerErrorCode -eq 0 -and
                    ($_.PNPClass -eq $class -or (!$_.PNPClass -and $_.Service -eq 'BTHUSB' -and $class -eq 'Bluetooth')) })
            $found = @(Get-CimInstance -Namespace root\wmi -ClassName MSPower_DeviceWakeEnable |
                Where-Object { $_.InstanceName -eq $id })
            if ($found.Count -ne 1 -or $node.Count -ne 1) { exit {{NotFoundExitCode}} }
            if ($found[0].Enable -eq $false) { $found[0] | Set-CimInstance -Property @{ Enable = $true } }
            """;
    }

    /// <summary>
    /// The devices that were meant to be turned on and, read again afterwards, still can't wake the PC
    /// (or are gone). Empty means the change really took.
    /// </summary>
    public static List<WakeDevice> StillOff(IEnumerable<WakeDevice> attempted, IReadOnlyCollection<WakeDevice>? after)
    {
        if (after is null) return [.. attempted];
        var armed = after.Where(d => d.Armed).Select(d => d.InstanceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. attempted.Where(d => !armed.Contains(d.InstanceName))];
    }

    /// <summary>The argument for powershell -EncodedCommand (UTF-16LE in Base64).</summary>
    public static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    private static string Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
}

public enum WakeState
{
    ProcessFailed, AccessDenied, Timeout, EmptyOutput, InvalidJson, InvalidData, EmptyList,
    Unmatched, Filtered, RadioUnavailable, ControllerUnavailable, Available, Armed
}

public sealed record WakeReport(WakeState State, int Records = 0, int Matched = 0,
    IReadOnlyList<WakeDevice>? Candidates = null, string? Radio = null, int LinkedRadios = 0)
{
    public int Present { get; init; }
    public IReadOnlyList<WakeDevice> Devices => Candidates ?? [];
}
