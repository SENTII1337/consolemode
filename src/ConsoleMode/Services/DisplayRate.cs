using System.Globalization;
using System.Text.Json.Serialization;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>A frequency as reported by DXGI or CCD. Never infer 60000/1001 from the GDI number 59.</summary>
public readonly record struct DisplayRate(uint Numerator, uint Denominator)
{
    [JsonIgnore] public double Hertz => Denominator == 0 ? 0 : (double)Numerator / Denominator;
    [JsonIgnore] public bool Valid => Hertz is >= 1 and <= 2000;
    internal bool Equivalent(DisplayRate? other) => Valid && other is { Valid: true } actual
        && Math.Abs(actual.Hertz - Hertz) < 0.005;

    internal static string Label(int nominal, DisplayRate? actual) => actual is { Valid: true } value
        ? value.Hertz.ToString("0.###", CultureInfo.GetCultureInfo(LocalizationService.Language))
        : nominal.ToString(CultureInfo.InvariantCulture);

    internal static string Key(int nominal, DisplayRate? actual) => actual is { Valid: true } rate
        ? $"{nominal}~{rate.Numerator}/{rate.Denominator}" : nominal.ToString(CultureInfo.InvariantCulture);

    internal static bool ReadBackup(IReadOnlyDictionary<string, string> spec, out DisplayRate? rate)
    {
        rate = null;
        if (!spec.ContainsKey("RateNumerator") && !spec.ContainsKey("RateDenominator")) return true;
        if (!uint.TryParse(spec.GetValueOrDefault("RateNumerator"), out var numerator)
            || !uint.TryParse(spec.GetValueOrDefault("RateDenominator"), out var denominator)
            || !int.TryParse(spec.GetValueOrDefault("DisplayFrequency"), out var nominal)) return false;
        var saved = new DisplayRate(numerator, denominator);
        if (!saved.Valid || Math.Abs(nominal - saved.Hertz) >= 1) return false;
        rate = saved;
        return true;
    }

    internal static bool Matches(SavedDisplayMode request, int frequency, DisplayRate? measured, bool accepted) =>
        request.ExactRate is { } exact ? exact.Equivalent(measured)
        : request.Frequency == 0 || request.Frequency == frequency || accepted && request.Frequency - 1 == frequency;
}

internal readonly record struct DriverTiming(int Width, int Height, DisplayRate Rate);

internal static class DisplayTimings
{
    // Every usable GDI mode contributes at least one choice. DXGI only refines
    // those choices, so probing the row never needs to open a DXGI factory.
    internal static bool Usable(CachedDisplayMode mode) => mode.Width > 0 && mode.Height > 0 && mode.Frequency > 0;

    // DXGI describes progressive driver timings. GDI supplies the legacy integer
    // and excludes dimensions Windows doesn't offer on this desktop.
    internal static SavedDisplayMode[] Merge(IEnumerable<CachedDisplayMode> gdi, IEnumerable<DriverTiming> precise)
    {
        var bySize = precise.Where(t => t.Rate.Valid).ToLookup(t => (t.Width, t.Height));
        var result = new List<SavedDisplayMode>();
        foreach (var group in gdi.Where(Usable).GroupBy(m => (m.Width, m.Height)))
        {
            var (width, height) = group.Key;
            var rates = group.Select(m => m.Frequency).Distinct().OrderDescending().ToArray();
            var reported = new List<DisplayRate>();
            foreach (var item in bySize[group.Key].OrderByDescending(t => t.Rate.Hertz))
            {
                if (reported.Any(rate => rate.Equivalent(item.Rate))) continue;
                var hz = item.Rate.Hertz;
                var nominal = rates.FirstOrDefault(r => r == Math.Floor(hz));
                if (nominal == 0) nominal = rates.FirstOrDefault(r => Math.Abs(r - hz) < 1);
                if (nominal <= 0) continue;
                reported.Add(item.Rate);
                result.Add(new() { Width = width, Height = height, Frequency = nominal, ExactRate = item.Rate });
            }
            foreach (var rate in rates)
            {
                if (reported.Any(item => (int)item.Hertz == rate || Math.Abs(item.Hertz - rate) < 0.5)) continue;
                result.Add(new() { Width = width, Height = height, Frequency = rate });
            }
        }
        return result.OrderByDescending(m => m.Width).ThenByDescending(m => m.Height)
            .ThenByDescending(m => m.ExactRate?.Hertz ?? m.Frequency).ToArray();
    }

    internal static SavedDisplayMode? Offered(IEnumerable<SavedDisplayMode> live,
        SavedDisplayMode requested, int currentWidth, int currentHeight)
    {
        if (!GameDisplayMode.Valid(requested)) return null;
        var width = requested.Width > 0 ? requested.Width : currentWidth;
        var height = requested.Height > 0 ? requested.Height : currentHeight;
        return live.FirstOrDefault(mode => width == mode.Width && height == mode.Height
            && DisplayRate.Matches(requested, mode.Frequency, mode.ExactRate, false));
    }
}
