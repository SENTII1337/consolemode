using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ConsoleMode.Services.Tv;

public sealed record SamsungDiscoveredTv(string Host, string Name, string Model, string MacAddress)
{
    /// <summary>Opaque device identity from Samsung's API; remains stable across DHCP changes.</summary>
    public string DeviceId { get; init; } = "";
    public string Label => $"{Name} · {Model} · {Host}";
}

/// <summary>Read-only Samsung discovery: SSDP plus a bounded scan of directly connected LANs.</summary>
public static class SamsungDiscovery
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly string[] DeviceIdKeys = ["id", "duid", "DUID"];
    public sealed record Lan(IPAddress Address, IPAddress Mask);

    internal static bool IsLocalHost(string? host) =>
        IPAddress.TryParse(host?.Trim(), out var ip) && IsPrivate(ip) && host!.Trim() == ip.ToString();

    public static bool IsPrivate(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = address.GetAddressBytes();
        return b[0] == 10 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 192 && b[1] == 168;
    }

    public static bool IsOnLink(IPAddress address, Lan lan)
    {
        if (!IsPrivate(address) || address.Equals(lan.Address)) return false;
        var ip = Number(address);
        var local = Number(lan.Address);
        var mask = Number(lan.Mask);
        var network = local & mask;
        return (ip & mask) == network && ip != network && ip != (network | ~mask);
    }

    /// <summary>At most 254 hosts per interface; SSDP can find hosts elsewhere in a larger subnet.</summary>
    public static IEnumerable<IPAddress> ScanAddresses(Lan lan)
    {
        if (!IsPrivate(lan.Address)) yield break;
        var start = Number(lan.Address) & 0xffffff00;
        for (uint n = 1; n < 255; n++)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, start + n);
            var ip = new IPAddress(bytes);
            if (IsOnLink(ip, lan)) yield return ip;
        }
    }

    private static uint Number(IPAddress ip) => BinaryPrimitives.ReadUInt32BigEndian(ip.GetAddressBytes());

    public static SamsungDiscoveredTv? ChooseAutomatic(IReadOnlyList<SamsungDiscoveredTv> found, string host, string mac,
        string deviceId = "")
    {
        if (!string.IsNullOrWhiteSpace(deviceId)) return SamsungRecovery.FindMatch(found, mac, deviceId);
        var knownMac = NormalizeMac(mac);
        if (knownMac.Length == 0 && !string.IsNullOrWhiteSpace(mac)) return null;
        var matches = knownMac.Length > 0
            ? found.Where(tv => tv.MacAddress == knownMac).ToArray()
            : !string.IsNullOrWhiteSpace(host)
                ? found.Where(tv => tv.Host == host.Trim()).ToArray()
                : found.ToArray();
        // A saved IP without a MAC is not consent to switch to the only other TV.
        return matches.Length == 1 ? matches[0] : null;
    }

    public static string NormalizeMac(string? text) =>
        WakeOnLan.TryParseMac(text, out var bytes) && bytes.Any(b => b != 0) && (bytes[0] & 1) == 0
            ? string.Join(":", bytes.Select(b => b.ToString("X2"))) : "";

    public static SamsungDiscoveredTv? Parse(string json, string respondingHost, string? neighborMac)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Text(root, "type") != "Samsung SmartTV"
            || !root.TryGetProperty("device", out var device) || device.ValueKind != JsonValueKind.Object) return null;
        var model = Text(device, "modelName");
        if (model.Length == 0) model = Text(device, "model");
        if (model.Length == 0) return null;
        var name = Text(device, "name");
        if (name.Length == 0) name = Text(root, "name");
        if (name.Length == 0) name = model;
        // wifiMac can describe the unused Wi-Fi interface on a wired TV. Never use it
        // for Ethernet, and never use the access point's MAC ("mac" on some firmwares).
        var mac = Text(device, "networkType").Equals("wireless", StringComparison.OrdinalIgnoreCase)
            ? NormalizeMac(Text(device, "wifiMac")) : "";
        if (mac.Length == 0) mac = NormalizeMac(neighborMac);
        var id = DeviceIdentity(device);
        if (id is null) return null;
        return new(respondingHost, name, model, mac) { DeviceId = id };
    }

    // Display labels may be decoded and shortened. Distinct opaque IDs must never
    // become the same identity through HTML decoding, filtering or truncation.
    private static string? DeviceIdentity(JsonElement device)
    {
        foreach (var key in DeviceIdKeys)
        {
            if (!device.TryGetProperty(key, out var value)) continue;
            if (device.EnumerateObject().Count(p => p.NameEquals(key)) != 1) return null;
            if (value.ValueKind == JsonValueKind.Null) continue;
            if (value.ValueKind != JsonValueKind.String) return null;
            var id = value.GetString() ?? "";
            if (id.Any(char.IsControl) || id.Length > 256) return null;
            if (!string.IsNullOrWhiteSpace(id)) return id.Trim();
        }
        return "";
    }

    private static string Text(JsonElement item, string key) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? new string(WebUtility.HtmlDecode(value.GetString() ?? "").Where(c => !char.IsControl(c)).Take(128).ToArray()).Trim() : "";

    /// <summary>Verifies one saved endpoint without scanning a healthy TV's network on every start.</summary>
    public static async Task<SamsungDiscoveredTv?> ReadAsync(string host, Func<IPAddress, string?> neighborMac,
        CancellationToken ct)
    {
        if (!IsLocalHost(host)) return null;
        var ip = IPAddress.Parse(host.Trim());
        using var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        return await ProbeAsync(http, ip, neighborMac, ct);
    }

    public static async Task<IReadOnlyList<SamsungDiscoveredTv>> FindAsync(Func<IPAddress, string?> neighborMac, CancellationToken ct)
    {
        var lans = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => IsPrivate(a.Address))
            .Select(a => new Lan(a.Address, a.IPv4Mask)).Distinct().Take(8).ToArray();
        var found = new ConcurrentDictionary<string, SamsungDiscoveredTv>();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(18));
        using var handler = new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        try
        {
            var replies = await Task.WhenAll(lans.Select(lan => SsdpAsync(lan, budget.Token)));
            // Confirm all candidates against the Samsung API; do not follow SSDP LOCATION URLs.
            var candidates = replies.SelectMany(r => r).Concat(lans.SelectMany(ScanAddresses)).Distinct().ToArray();
            await Parallel.ForEachAsync(candidates, new ParallelOptions { MaxDegreeOfParallelism = 32, CancellationToken = budget.Token },
                async (ip, token) =>
                {
                    var tv = await ProbeAsync(http, ip, neighborMac, token);
                    if (tv is not null) found[tv.Host] = tv;
                });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { /* Return discoveries made within the budget. */ }
        ct.ThrowIfCancellationRequested();
        return found.Values.OrderBy(tv => tv.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(tv => tv.Host).ToArray();
    }

    private static async Task<IPAddress[]> SsdpAsync(Lan lan, CancellationToken ct)
    {
        var found = new HashSet<IPAddress>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            using var udp = new UdpClient(new IPEndPoint(lan.Address, 0));
            udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, lan.Address.GetAddressBytes());
            var query = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: ssdp:all\r\n\r\n");
            await udp.SendAsync(query, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900), timeout.Token);
            while (found.Count < 256)
            {
                var response = await udp.ReceiveAsync(timeout.Token);
                if (IsOnLink(response.RemoteEndPoint.Address, lan)
                    && response.Buffer.AsSpan().StartsWith("HTTP/1.1 200"u8)) found.Add(response.RemoteEndPoint.Address);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        catch (SocketException) { /* Scanning still works when multicast is blocked. */ }
        return found.ToArray();
    }

    private static async Task<SamsungDiscoveredTv?> ProbeAsync(HttpClient http, IPAddress ip,
        Func<IPAddress, string?> neighborMac, CancellationToken ct)
    {
        try
        {
            using var connect = CancellationTokenSource.CreateLinkedTokenSource(ct);
            connect.CancelAfter(TimeSpan.FromMilliseconds(500));
            using (var tcp = new TcpClient()) await tcp.ConnectAsync(ip, 8001, connect.Token);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            using var response = await http.GetAsync($"http://{ip}:8001/api/v2/", HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 65536) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var data = new MemoryStream();
            var buffer = new byte[4096];
            int read;
            while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (data.Length + read > 65536) return null;
                data.Write(buffer, 0, read);
            }
            var json = StrictUtf8.GetString(data.GetBuffer(), 0, (int)data.Length);
            var tv = Parse(json, ip.ToString(), null);
            return tv is { MacAddress.Length: 0 } ? tv with { MacAddress = NormalizeMac(neighborMac(ip)) } : tv;
        }
        catch (Exception ex) when (ex is SocketException or HttpRequestException or IOException or JsonException
            or InvalidOperationException or DecoderFallbackException) { return null; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }
}
