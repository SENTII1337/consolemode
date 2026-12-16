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

    internal AudioInventory? Snapshot(bool forceRefresh = false, bool includeAllRoles = false) =>
        ReadInventory(forceRefresh, includeAllRoles, activeOnly: false);

    internal AudioInventory? ActiveSnapshot() =>
        ReadInventory(forceRefresh: true, includeAllRoles: false, activeOnly: true);

    private AudioInventory? ReadInventory(bool forceRefresh, bool includeAllRoles, bool activeOnly)
    {
        lock (_gate)
        {
            if (!forceRefresh && !includeAllRoles && _inventory is not null) return _inventory;
            try
            {
                var result = CoreAudio.ReadInventory(includeAllRoles, activeOnly);
                // A filtered view must never hide the offline devices on the settings page.
                _inventory = activeOnly ? null : result;
                return result;
            }
            catch (Exception ex)
            {
                AppLog.Write($"Áudio: não foi possível listar as saídas: {ex.Message}");
                return _inventory = null;
            }
        }
    }

    public IReadOnlyList<AudioDevice> GetDevices(bool forceRefresh = false) => Snapshot(forceRefresh)?.Devices ?? [];
    public string? GetDefaultId() => Snapshot()?.DefaultId;

    // Recording ownership only needs three IDs, not every endpoint's property store.
    internal static AudioDefaults? ReadRoles()
    {
        try { return CoreAudio.ReadDefaults(); }
        catch (Exception ex)
        {
            AppLog.Write($"Áudio: saídas padrão desconhecidas ({ex.GetType().Name})");
            return null;
        }
    }

    internal string SetMenuOutput(string endpointId)
    {
        var friendlyId = ActiveSnapshot()?.ActiveFriendlyId(endpointId)
            ?? throw new InvalidOperationException("A saída escolhida não está mais disponível.");
        SetActiveOutput(endpointId);
        return friendlyId;
    }

    internal void SetActiveOutput(string endpointId)
    {
        try { CoreAudio.SetDefaults(AudioDefaults.All(endpointId)); }
        finally { ClearCache(); }
    }

    public string SetOutput(string friendlyId)
    {
        var (device, endpointId) = ResolveEndpoint(friendlyId);
        try
        {
            if (!device.IsActive) CoreAudio.Enable(endpointId);
            CoreAudio.SetDefaults(AudioDefaults.All(endpointId));
            AppLog.Write($"Áudio: saída padrão = {friendlyId}");
            return endpointId;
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

    /// <summary>Read the live Windows default and use its native endpoint for the
    /// entire adjustment, even if another output has the same friendly name.</summary>
    internal (string? Name, string? Endpoint, int Percent, bool Muted) ReadMenuVolume()
    {
        try { return CoreAudio.ReadDefaultVolume(); }
        catch (Exception ex)
        {
            AppLog.Write($"Áudio: leitura do volume indisponível ({ex.GetType().Name})");
            return (null, null, -1, false);
        }
    }

    private (AudioDevice Device, string Id) ResolveEndpoint(string friendlyId)
    {
        lock (_gate)
            return _inventory?.Find(friendlyId) ?? Snapshot(forceRefresh: true)?.Find(friendlyId)
                ?? throw new InvalidOperationException($"Saída de áudio não encontrada: {friendlyId}");
    }
}
