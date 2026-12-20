using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

internal static class TvWakeAddresses
{
    internal static string For(TvControlConfig tv, string provider)
    {
        if (provider == tv.Provider) return tv.MacAddress ?? "";
        var stored = provider switch
        {
            TvControlConfig.Samsung => tv.SamsungMacAddress,
            TvControlConfig.AndroidTv => tv.AndroidMacAddress,
            _ => null
        };
        if (stored is not null) return stored;

        // Older versions left the last address in MacAddress even with control off.
        // Never send a wake packet based on a guess when both hosts are configured.
        if (tv.Provider != TvControlConfig.None || string.IsNullOrWhiteSpace(tv.MacAddress)) return "";
        var samsung = !string.IsNullOrWhiteSpace(tv.SamsungHost) || !string.IsNullOrWhiteSpace(tv.SamsungDeviceId);
        var android = !string.IsNullOrWhiteSpace(tv.Host);
        if (samsung == android) return "";
        return provider == (samsung ? TvControlConfig.Samsung : TvControlConfig.AndroidTv) ? tv.MacAddress : "";
    }

    internal static string? Inactive(TvControlConfig previous, string selected, string provider)
    {
        if (selected == provider) return null;
        return For(previous, provider) is { Length: > 0 } address ? address : null;
    }

    internal static void Switch(TvControlConfig tv, string provider)
    {
        if (provider == tv.Provider) return;
        var active = For(tv, provider);
        tv.SamsungMacAddress = Inactive(tv, provider, TvControlConfig.Samsung);
        tv.AndroidMacAddress = Inactive(tv, provider, TvControlConfig.AndroidTv);
        tv.MacAddress = active;
        tv.Provider = provider;
    }
}
