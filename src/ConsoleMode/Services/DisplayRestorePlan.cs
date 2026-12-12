using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>One read of Windows during restore. Rebuild after a topology change because
/// Windows can give a desktop screen the display number the TV just released.</summary>
internal sealed class DisplayRestorePlan
{
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    public Dictionary<string, Dictionary<string, string>> Active { get; } = new(Names);
    public List<string> Missing { get; } = [];
    public List<string> Enable { get; } = [];
    public List<string> PowerOn { get; } = [];
    public List<string> Disable { get; } = [];
    public List<string> WrongModes { get; } = [];
    public List<string> Misplaced { get; } = [];
    public string? Primary { get; private set; }
    public bool PrimaryRestored { get; private set; } = true;
    public bool Ready => Active.Count > 0 && Missing.Count == 0 && Enable.Count == 0;
    public bool CanDetach => Ready && PrimaryRestored && Disable.Count > 0;
    public bool Complete => Ready && PrimaryRestored && Disable.Count == 0 && WrongModes.Count == 0 && Misplaced.Count == 0;

    public static DisplayRestorePlan Create(Dictionary<string, Dictionary<string, string>> saved,
        MonitorRestoreContext context, IReadOnlyList<MonitorInfo> screens)
    {
        var plan = new DisplayRestorePlan();
        if (!DesktopSnapshot.CanRestore(saved)) return plan;
        var known = new HashSet<string>(Names);
        foreach (var (name, spec) in saved)
        {
            var id = spec.GetValueOrDefault("MonitorID");
            // Only old backups with no ID may fall back to the display number.
            bool Matches(MonitorInfo m) => string.IsNullOrWhiteSpace(id)
                ? Names.Equals(m.Name, name) : Names.Equals(m.MonitorId, id);
            var screen = Unique(screens, Matches);
            var active = int.Parse(spec["Width"]) > 0;
            if (screen is null)
            {
                if (active || screens.Any(Matches)) plan.Missing.Add(name);
                continue;
            }
            if (!known.Add(screen.Name))
            {
                plan.Missing.Add(name);
                continue;
            }
            if (!active)
            {
                if (screen.IsActive) plan.Disable.Add(screen.Name);
                continue;
            }
            plan.Active.Add(screen.Name, spec);
            if (context.HideStrategy == "turnOff" && context.HideMonitors.Contains(name, Names))
                plan.PowerOn.Add(screen.Name);
            if (Names.Equals(name, context.OriginalPrimary))
            {
                plan.Primary = screen.Name;
                plan.PrimaryRestored = screen.IsPrimary;
            }

            if (!screen.IsActive || screen.ActiveLayout is not { Width: > 0, Height: > 0 } current)
            {
                plan.Enable.Add(screen.Name);
                continue;
            }
            int.TryParse(spec.GetValueOrDefault("DisplayFrequency"), out var hz);
            if (!DisplayModeMatch.IsSame(int.Parse(spec["Width"]), int.Parse(spec["Height"]), hz,
                    current.Width, current.Height, current.Frequency)
                || (int.TryParse(spec.GetValueOrDefault("DisplayOrientation"), out var rotation) && current.Orientation != rotation))
                plan.WrongModes.Add(screen.Name);
            if (int.TryParse(spec.GetValueOrDefault("PositionX"), out var x)
                && int.TryParse(spec.GetValueOrDefault("PositionY"), out var y)
                && (current.PositionX != x || current.PositionY != y))
                plan.Misplaced.Add(screen.Name);
        }
        if (!string.IsNullOrWhiteSpace(context.OriginalPrimary) && plan.Primary is null
            && !plan.Missing.Contains(context.OriginalPrimary, Names))
            plan.Missing.Add(context.OriginalPrimary);

        // A sleeping TV may not have had a section in the backup at all. In that case
        // the saved focus is its stable ID. A reused display number alone is insufficient.
        if (context.FocusWasInactive && context.FocusMonitor is { Length: > 0 } focus && !saved.ContainsKey(focus))
        {
            bool MatchesTv(MonitorInfo m) => Names.Equals(m.StableId, focus) && !Names.Equals(m.Name, focus);
            var tv = Unique(screens, MatchesTv);
            if (tv is null && screens.Any(MatchesTv)) plan.Missing.Add(focus);
            else if (tv is { IsActive: true } && !known.Contains(tv.Name)) plan.Disable.Add(tv.Name);
        }
        return plan;
    }

    private static MonitorInfo? Unique(IReadOnlyList<MonitorInfo> screens, Func<MonitorInfo, bool> matches)
    {
        MonitorInfo? found = null;
        foreach (var screen in screens)
        {
            if (!matches(screen)) continue;
            if (found is not null || string.IsNullOrWhiteSpace(screen.Name)) return null;
            found = screen;
        }
        // Mirrored outputs may share a GDI name. Changing it would affect both.
        return found is not null && screens.Count(m => Names.Equals(found.Name, m.Name)) == 1 ? found : null;
    }
}
