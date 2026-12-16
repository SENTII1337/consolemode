using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>One watch per TV session. The baseline predates TV wake and the clock does
/// not restart when switching between the native menu and external launchers.</summary>
internal sealed class AudioWatch
{
    private readonly string? _target;
    private readonly string? _hint;
    private readonly string? _screen;
    private readonly long _started;
    private readonly HashSet<string>? _initial;
    private long _next;
    private int _failures;

    private AudioWatch(AudioInventory before, string? target, string? hint, string? screen, long now)
    {
        _target = target;
        _hint = hint;
        _screen = screen;
        _started = _next = now;
        if (target is null)
            _initial = before.Devices.Where(d => d.IsActive).Select(d => d.FriendlyId).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static AudioWatch? Create(AudioInventory? before, bool auto, string? target, string? hint, string? screen, long now)
    {
        // A failed read is different from a valid inventory with no outputs.
        if (before is null || !auto && string.IsNullOrWhiteSpace(target)) return null;
        return new AudioWatch(before, auto ? null : target, hint, screen, now);
    }

    public bool Complete { get; private set; }
    internal string? SelectedEndpoint { get; private set; }

    /// <summary>Probe immediately, then every 3 s while HDMI initializes and at most
    /// every 8 s afterwards. Back off further on repeated switch failures.</summary>
    public AudioDevice? Poll(long now, Func<AudioInventory?> read, Func<string, bool> switchOutput)
    {
        if (Complete || now < _next) return null;
        var fallback = now - _started >= AudioNaming.ActiveOutputFallbackAfter.TotalMilliseconds;
        _next = now + (fallback ? 8000 : 3000);
        if (read() is not { } current) return null;
        var device = _target is null ? PickAutomatic(current, fallback) : current.Find(_target)?.Device;
        if (device is not { IsActive: true }) return null;
        // Use the native endpoint from this exact poll. Another thread can refresh the
        // settings cache while a disconnected output's friendly name is being reused.
        var endpoint = current.Find(device.FriendlyId)!.Value.Id;
        if (!(_target is null && device.IsDefault) && !switchOutput(endpoint))
        {
            if (++_failures >= 3) _next = now + 30000;
            return null;
        }
        SelectedEndpoint = endpoint;
        Complete = true;
        return device;
    }

    private AudioDevice? PickAutomatic(AudioInventory current, bool fallback)
    {
        AudioDevice? best = null, existing = null;
        var bestScore = -1;
        foreach (var device in current.Devices)
        {
            if (!device.IsActive) continue;
            // Connecting a pad often adds its speaker before HDMI wakes. A fixed
            // target and the manual picker may still select the controller explicitly.
            if (IsControllerOutput(device.Name)) continue;
            if (_initial!.Contains(device.FriendlyId))
            {
                if (fallback && existing is null && AudioNaming.BelongsToScreen(device.Name, _screen))
                    existing = device;
                continue;
            }
            var score = Score(device, _hint, _screen);
            if (score <= bestScore) continue;
            best = device;
            bestScore = score;
        }
        return best ?? existing;
    }

    private static bool IsControllerOutput(string name) =>
        name.Contains("DualSense", StringComparison.OrdinalIgnoreCase)
        || name.Contains("DualShock", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Wireless Controller", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Xbox", StringComparison.OrdinalIgnoreCase)
            && name.Contains("Controller", StringComparison.OrdinalIgnoreCase);

    private static int Score(AudioDevice device, string? hint, string? screen)
    {
        var text = device.Name;
        var score = 0;
        if (!string.IsNullOrWhiteSpace(hint))
        {
            foreach (var part in hint.Split([' ', '/', '\\'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Length >= 3 && text.Contains(part, StringComparison.OrdinalIgnoreCase)) score += 8;
            }
        }
        if (!string.IsNullOrWhiteSpace(screen))
        {
            foreach (var part in screen.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Length >= 3 && text.Contains(part, StringComparison.OrdinalIgnoreCase)) score += 5;
            }
        }
        if (text.Contains("HDMI", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("Display", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("High Definition Audio", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("SSCR", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("TV", StringComparison.OrdinalIgnoreCase))
        {
            score += 1;
        }
        return score;
    }
}
