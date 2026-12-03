using ConsoleMode.Models;

namespace ConsoleMode.Services;

public static class GameScreenReadiness
{
    public static bool IsReady(MonitorInfo? monitor, int? currentWidth, int? currentHeight, ScreenRect? bounds) =>
        monitor is { IsActive: true, IsPrimary: true }
        && currentWidth is > 0 && currentHeight is > 0
        && bounds is { Width: > 0, Height: > 0 };
}
