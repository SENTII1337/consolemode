using System.Security.Cryptography;
using System.Text;
using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>Identity matching and endpoint recovery, independent of Windows and the UI.</summary>
public static class SamsungRecovery
{
    /// <summary>Apply a selected discovery result to a draft. The IP alone never proves identity.</summary>
    internal static void Select(TvControlConfig draft, SamsungDiscoveredTv found)
    {
        var previousMac = draft.MacAddress ?? "";
        var previousId = draft.SamsungDeviceId ?? "";
        var same = Matches(found, previousMac, previousId);
        var options = SamsungPreferences.For(draft);
        draft.SamsungHost = found.Host;
        draft.MacAddress = same && found.MacAddress.Length == 0 ? previousMac : found.MacAddress;
        draft.SamsungDeviceId = same && found.DeviceId.Length == 0 ? previousId : found.DeviceId;
        if (same && previousId.Length == 0 && draft.SamsungDeviceId.Length > 0
            && SamsungPreferences.Key(draft.MacAddress, draft.SamsungDeviceId) is { } key
            && !draft.SamsungProfiles.ContainsKey(key))
            draft.SamsungProfiles = SamsungPreferences.Remember(draft.SamsungProfiles, draft.MacAddress, draft.SamsungDeviceId, options);
    }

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
        var matches = found.Where(tv => Matches(tv, savedMac, savedDeviceId)).Take(2).ToArray();
        // Never use the UI's single-TV fallback when recovering a configured identity.
        return matches.Length == 1 ? matches[0] : null;
    }

    public static async Task<SamsungDiscoveredTv?> ResolveAsync(string savedHost, string savedMac,
        string savedDeviceId, Func<string, CancellationToken, Task<SamsungDiscoveredTv?>> read,
        Func<CancellationToken, Task<IReadOnlyList<SamsungDiscoveredTv>>> discover, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (SamsungDiscovery.NormalizeMac(savedMac).Length == 0 && string.IsNullOrWhiteSpace(savedDeviceId))
            return null;
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(22));
        try
        {
            var current = await read(savedHost, budget.Token);
            budget.Token.ThrowIfCancellationRequested();
            if (current is null && SamsungDiscovery.IsLocalHost(savedHost))
            {
                // WoL can wake the saved endpoint just after the first connection
                // attempt. Give it a moment before doing full LAN discovery.
                await Task.Delay(400, budget.Token);
                current = await read(savedHost, budget.Token);
                budget.Token.ThrowIfCancellationRequested();
            }
            if (current is not null && Matches(current, savedMac, savedDeviceId)) return current;
            var found = await discover(budget.Token);
            budget.Token.ThrowIfCancellationRequested();
            // Ambiguity is a hard stop, even if the old IP begins responding now.
            if (found.Any(tv => Matches(tv, savedMac, savedDeviceId)))
                return FindMatch(found, savedMac, savedDeviceId);
            // WoL may have brought the saved address up while discovery was running.
            current = await read(savedHost, budget.Token);
            budget.Token.ThrowIfCancellationRequested();
            return current is not null && Matches(current, savedMac, savedDeviceId) ? current : null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    public static string TokenFileName(string mac, string deviceId) => $"samsung-device-{Identity(mac, deviceId)}.token";

    internal static string Identity(string mac, string deviceId)
    {
        var id = deviceId.Trim();
        var key = id.Length > 0 ? $"id:{id}" : $"mac:{SamsungDiscovery.NormalizeMac(mac)}";
        return Hash(key);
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
