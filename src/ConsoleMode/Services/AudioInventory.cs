using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Raw endpoint IDs for each Windows render role. Names can change or be shared.</summary>
public sealed record AudioDefaults(string? Console, string? Multimedia, string? Communications)
{
    internal static AudioDefaults All(string id) => new(id, id, id);

    /// <summary>Change only the roles we captured. Try independent roles even if one
    /// endpoint is missing, then verify the result before the journal can be cleared.</summary>
    internal void Apply(Func<AudioDefaults> read, Action<int, string> set)
    {
        if (Console is null && Multimedia is null && Communications is null) return;
        var before = read();
        List<Exception>? errors = null;
        var changed = false;
        void ApplyRole(int role, string? target, string? current)
        {
            if (Matches(target, current)) return;
            changed = true;
            try { set(role, target!); }
            catch (Exception ex) { (errors ??= []).Add(ex); }
        }

        ApplyRole(0, Console, before.Console);
        ApplyRole(1, Multimedia, before.Multimedia);
        ApplyRole(2, Communications, before.Communications);
        if (errors is not null) throw new AggregateException("Falha ao definir saídas de áudio", errors);
        if (!changed) return;
        var after = read();
        if (!Matches(Console, after.Console) || !Matches(Multimedia, after.Multimedia)
            || !Matches(Communications, after.Communications))
            throw new InvalidOperationException("O Windows não confirmou todas as saídas de áudio");
    }

    private static bool Matches(string? target, string? current) =>
        target is null || string.Equals(target, current, StringComparison.OrdinalIgnoreCase);
}

internal sealed record AudioEndpoint(string Id, string Name, string AdapterName, bool IsActive);

/// <summary>One consistent view of the devices, the role defaults and the friendly ID map.
/// Older configs and sessions store friendly IDs, which can represent several endpoints.</summary>
internal sealed class AudioInventory
{
    private readonly Dictionary<string, (AudioDevice Device, string Id)> _byName = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<AudioDevice> Devices { get; }
    public AudioDefaults Defaults { get; }
    public string? DefaultId { get; }

    public AudioInventory(AudioDefaults defaults, IEnumerable<AudioEndpoint> endpoints)
    {
        Defaults = defaults;
        foreach (var endpoint in endpoints)
        {
            var id = AudioNaming.FriendlyId(endpoint.AdapterName, endpoint.Name);
            var isDefault = string.Equals(endpoint.Id, defaults.Console, StringComparison.OrdinalIgnoreCase);
            if (_byName.TryGetValue(id, out var existing)
                && (existing.Device.IsDefault || !isDefault && (existing.Device.IsActive || !endpoint.IsActive))) continue;
            var device = new AudioDevice
            {
                Name = AudioNaming.DisplayName(endpoint.Name, endpoint.AdapterName),
                FriendlyId = id,
                IsDefault = isDefault,
                IsActive = endpoint.IsActive
            };
            _byName[id] = (device, endpoint.Id);
            if (isDefault) DefaultId = id;
        }
        Devices = _byName.Values.Select(e => e.Device).OrderByDescending(d => d.IsActive).ThenBy(d => d.Name).ToArray();
    }

    public (AudioDevice Device, string Id)? Find(string friendlyId) =>
        _byName.TryGetValue(friendlyId, out var entry) ? entry : null;

    /// <summary>A new device may have taken an unplugged endpoint's friendly name
    /// since the picker opened. Only the exact active endpoint can accept a choice.</summary>
    internal string? ActiveFriendlyId(string endpointId)
    {
        foreach (var (device, id) in _byName.Values)
            if (device.IsActive && string.Equals(id, endpointId, StringComparison.OrdinalIgnoreCase))
                return device.FriendlyId;
        return null;
    }
}
