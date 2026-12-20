using System.Globalization;

namespace ConsoleMode.Services;

internal static class FpsLimits
{
    private static readonly int[] Presets = [0, 30, 48, 50, 59, 60, 72, 75, 90, 120, 144];

    // No limit is an explicit choice. An empty or invalid editor must never select it.
    internal static int? ParseCustom(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var fps) && fps > 0 ? fps : null;

    internal static int[] Choices(params int?[] extra) =>
        Presets.Concat(extra.OfType<int>().Where(fps => fps > 0)).Distinct().Order().ToArray();

    internal static int[] Profile(bool ready, int configured, int? saved) =>
        ready ? Choices(configured, saved) : saved is >= 0 ? [saved.Value] : [];

    internal static string Label(int fps) => fps == 0 ? LocalizationService.Get("FpsNoLimit") : $"{fps} FPS";
}
