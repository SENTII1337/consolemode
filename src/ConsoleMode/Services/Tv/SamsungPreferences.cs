using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

internal static class SamsungPreferences
{
    internal const int MaxDevices = 32;

    internal static string? Key(string? mac, string? id)
    {
        if (string.IsNullOrWhiteSpace(id) && SamsungDiscovery.NormalizeMac(mac).Length == 0) return null;
        return SamsungRecovery.Identity(mac ?? "", id ?? "");
    }

    private static SamsungTvOptions Validated(SamsungTvOptions? value) => value is null ? new() : value with
    {
        WakeAttempts = value.WakeAttempts is >= 1 and <= 5 ? value.WakeAttempts : 1,
        ConfirmationSeconds = value.ConfirmationSeconds is >= 5 and <= 60 ? value.ConfirmationSeconds : 0,
        HdmiOverride = value.HdmiOverride is >= 1 and <= 4 ? value.HdmiOverride : 0
    };

    internal static Dictionary<string, SamsungTvOptions> Normalize(Dictionary<string, SamsungTvOptions>? profiles)
    {
        var result = new Dictionary<string, SamsungTvOptions>(StringComparer.Ordinal);
        if (profiles is null) return result;
        foreach (var (key, profile) in profiles)
        {
            if (key.Length == 64 && key.All(char.IsAsciiHexDigit) && profile is not null)
                result[key.ToUpperInvariant()] = Validated(profile);
            if (result.Count >= MaxDevices) break;
        }
        return result;
    }

    internal static SamsungTvOptions For(TvControlConfig tv) => Find(tv.SamsungProfiles, tv.MacAddress, tv.SamsungDeviceId);

    internal static SamsungTvOptions Find(Dictionary<string, SamsungTvOptions>? profiles, string? mac, string? id) =>
        Key(mac, id) is { } key && profiles is not null && profiles.TryGetValue(key, out var saved)
            ? Validated(saved) : new();

    internal static Dictionary<string, SamsungTvOptions> Remember(Dictionary<string, SamsungTvOptions>? profiles,
        string? mac, string? id, SamsungTvOptions selected)
    {
        var result = Normalize(profiles);
        if (Key(mac, id) is not { } key) return result;
        var options = Validated(selected);
        if (string.IsNullOrWhiteSpace(id)) options = options with { StandbyAfterWake = false };
        result.Remove(key);
        if (options == new SamsungTvOptions()) return result;
        if (result.Count == MaxDevices) result.Remove(result.Keys.First());
        result.Add(key, options);
        return result;
    }

    internal static Task<int> ResolveInputAsync(SamsungTvOptions options,
        Func<CancellationToken, Task<int>> detect, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return options.HdmiOverride is >= 1 and <= 4 ? Task.FromResult(options.HdmiOverride) : detect(token);
    }
}
