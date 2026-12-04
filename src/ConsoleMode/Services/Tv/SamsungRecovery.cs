using System.Security.Cryptography;
using System.Text;

namespace ConsoleMode.Services.Tv;

/// <summary>Identity matching and endpoint recovery, independent of Windows and the UI.</summary>
public static class SamsungRecovery
{
    public static bool Matches(SamsungDiscoveredTv tv, string savedMac, string savedDeviceId)
    {
        var id = savedDeviceId.Trim();
        // A contradictory device ID is stronger evidence than a reused address/MAC.
        if (id.Length > 0 && tv.DeviceId.Length > 0)
            return string.Equals(id, tv.DeviceId, StringComparison.Ordinal);
        var mac = SamsungDiscovery.NormalizeMac(savedMac);
        return mac.Length > 0 && mac == SamsungDiscovery.NormalizeMac(tv.MacAddress);
    }

    public static SamsungDiscoveredTv? FindMatch(IReadOnlyList<SamsungDiscoveredTv> found,
        string savedMac, string savedDeviceId)
    {
        var matches = found.Where(tv => Matches(tv, savedMac, savedDeviceId)).ToArray();
        // Never use the UI's single-TV fallback when recovering a configured identity.
        return matches.Length == 1 ? matches[0] : null;
    }

    public static async Task<SamsungDiscoveredTv?> ResolveAsync(string savedHost, string savedMac,
        string savedDeviceId, Func<string, CancellationToken, Task<SamsungDiscoveredTv?>> read,
        Func<CancellationToken, Task<IReadOnlyList<SamsungDiscoveredTv>>> discover, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(22));
        try
        {
            var current = await read(savedHost, budget.Token);
            if (current is not null && Matches(current, savedMac, savedDeviceId)) return current;
            if (SamsungDiscovery.NormalizeMac(savedMac).Length == 0 && string.IsNullOrWhiteSpace(savedDeviceId))
                return null;
            var found = await discover(budget.Token);
            var recovered = FindMatch(found, savedMac, savedDeviceId);
            if (recovered is not null) return recovered;
            // WoL may have brought the saved address up while discovery was running.
            current = await read(savedHost, budget.Token);
            return current is not null && Matches(current, savedMac, savedDeviceId) ? current : null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    public static string TokenFileName(string mac, string deviceId)
    {
        var id = deviceId.Trim();
        var key = id.Length > 0 ? $"id:{id}" : $"mac:{SamsungDiscovery.NormalizeMac(mac)}";
        return $"samsung-device-{Hash(key)}.token";
    }

    public static IReadOnlyList<string> TokenCandidates(string oldHost, string newHost,
        string oldMac, string newMac, string oldDeviceId, string newDeviceId) =>
        new[]
        {
            TokenFileName(newMac, newDeviceId),
            TokenFileName(oldMac, oldDeviceId),
            TokenFileName(oldMac, ""),
            LegacyTokenFileName(oldHost),
            LegacyTokenFileName(newHost)
        }.Distinct(StringComparer.Ordinal).ToArray();

    public static string LegacyTokenFileName(string host) => $"samsung-ip-{Hash(host.Trim())}.token";

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
