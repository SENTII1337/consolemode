using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

public sealed class AudioService
{
    private readonly object _gate = new();
    private AudioInventory? _inventory;

    public void ClearCache()
    {
        lock (_gate) _inventory = null;
    }

    internal AudioInventory? Snapshot(bool forceRefresh = false, bool includeAllRoles = false)
    {
        lock (_gate)
        {
            if (!forceRefresh && !includeAllRoles && _inventory is not null) return _inventory;
            try { return _inventory = CoreAudio.ReadInventory(includeAllRoles); }
            catch (Exception ex)
            {
                AppLog.Write($"Áudio: não foi possível listar as saídas: {ex.Message}");
                return _inventory = null;
            }
        }
    }

    public IReadOnlyList<AudioDevice> GetDevices(bool forceRefresh = false) => Snapshot(forceRefresh)?.Devices ?? [];
    public string? GetDefaultId() => Snapshot()?.DefaultId;

    public void SetOutput(string friendlyId)
    {
        var (device, endpointId) = ResolveEndpoint(friendlyId);
        try
        {
            if (!device.IsActive) CoreAudio.Enable(endpointId);
            CoreAudio.SetDefaults(AudioDefaults.All(endpointId));
            AppLog.Write($"Áudio: saída padrão = {friendlyId}");
        }
        finally { ClearCache(); } // A failed switch can still have changed one role.
    }

    public void Restore(string? backupId, AudioDefaults? defaults)
    {
        if (defaults is null && string.IsNullOrWhiteSpace(backupId)) return;
        ClearCache();
        try
        {
            // Resolve a legacy friendly ID only after the desktop outputs are back.
            CoreAudio.SetDefaults(defaults ?? AudioDefaults.All(ResolveEndpoint(backupId!).Id));
        }
        finally { ClearCache(); }
    }

    /// <summary>Output volume from 0 to 100, or null when it can't be read.</summary>
    public int? GetVolumePercent(string friendlyId) => CoreAudio.GetVolumePercent(ResolveEndpoint(friendlyId).Id);

    /// <summary>Sets the volume and unmutes, like turning the knob.</summary>
    public void SetVolumePercent(string friendlyId, int percent)
    {
        var endpointId = ResolveEndpoint(friendlyId).Id;
        CoreAudio.SetVolumePercent(endpointId, percent);
        CoreAudio.SetMute(endpointId, false);
    }

    public void SetMute(string friendlyId, bool mute)
    {
        CoreAudio.SetMute(ResolveEndpoint(friendlyId).Id, mute);
    }

    private (AudioDevice Device, string Id) ResolveEndpoint(string friendlyId)
    {
        lock (_gate)
            return _inventory?.Find(friendlyId) ?? Snapshot(forceRefresh: true)?.Find(friendlyId)
                ?? throw new InvalidOperationException($"Saída de áudio não encontrada: {friendlyId}");
    }

    public AudioDevice? PickNewDevice(IReadOnlyList<AudioDevice> candidates, string? hint, MonitorInfo? focus)
    {
        if (candidates.Count == 0) return null;
        if (candidates.Count == 1) return candidates[0];

        AudioDevice? best = null;
        var bestScore = -1;
        foreach (var device in candidates)
        {
            var score = Score(device, hint, focus);
            if (score <= bestScore) continue;
            bestScore = score;
            best = device;
        }
        return bestScore <= 0 ? candidates[0] : best;
    }

    private static int Score(AudioDevice device, string? hint, MonitorInfo? focus)
    {
        var text = device.Name
            .Replace(LocalizationService.Get("AudioDisabledSuffix"), "", StringComparison.OrdinalIgnoreCase)
            .Replace(" [Desabilitado]", "", StringComparison.OrdinalIgnoreCase)
            .Trim();
        var score = 0;
        if (!string.IsNullOrWhiteSpace(hint))
        {
            foreach (var part in hint.Split([' ', '/', '\\'], StringSplitOptions.RemoveEmptyEntries))
            {
                if (part.Length >= 3 && text.Contains(part, StringComparison.OrdinalIgnoreCase)) score += 8;
            }
        }
        if (!string.IsNullOrWhiteSpace(focus?.MonitorName))
        {
            foreach (var part in focus.MonitorName.Split(' ', StringSplitOptions.RemoveEmptyEntries))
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
