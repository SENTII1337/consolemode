using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConsoleMode.Services;

internal readonly record struct HdrDisplay(string Name, string DevicePath);

/// <summary>Track the physical target, never a reusable DISPLAY number. Menu and game
/// profile changes share the same original setting until the user gets it back.</summary>
internal sealed class HdrSession(string path, Func<IReadOnlyList<HdrDisplay>> activeDisplays,
    Func<HdrDisplay, bool?> read, Action<HdrDisplay, bool> writeAndVerify)
{
    private const string Owner = "ConsoleMode.HDR.v1";
    private sealed record Backup([property: JsonRequired] string Owner, [property: JsonRequired] string DevicePath,
        [property: JsonRequired] bool Enabled);
    private readonly object _gate = new();
    private Backup? _original;

    public bool? Original { get { lock (_gate) return _original?.Enabled; } }

    public void Set(string name, bool enabled, string? expectedPath = null)
    {
        lock (_gate)
        {
            if (_original is null && File.Exists(path)) RestoreCore();
            var target = Resolve(name, null);
            if (expectedPath is not null && !Same(expectedPath, target.DevicePath)
                || _original is not null && !Same(_original.DevicePath, target.DevicePath))
                throw new InvalidOperationException("A tela de jogo mudou durante a sessão.");

            var current = Read(target);
            if (current != enabled)
            {
                if (_original is null)
                {
                    var backup = new Backup(Owner, target.DevicePath, current);
                    RecoveryFile.WriteText(path, JsonSerializer.Serialize(backup), overwrite: false);
                    _original = backup;
                }
                writeAndVerify(target, enabled);
            }

            // A second toggle or the end of a game can undo the first change.
            if (_original?.Enabled == enabled) Complete();
        }
    }

    public void Restore()
    {
        lock (_gate) RestoreCore();
    }

    private void RestoreCore()
    {
        if (_original is null && !File.Exists(path)) return;
        var backup = _original ?? JsonSerializer.Deserialize<Backup>(RecoveryFile.ReadText(path));
        if (backup is null || backup.Owner != Owner || string.IsNullOrWhiteSpace(backup.DevicePath))
            throw new InvalidDataException("Cópia de HDR inválida.");
        var target = Resolve(null, backup.DevicePath);
        if (Read(target) != backup.Enabled) writeAndVerify(target, backup.Enabled);
        Complete();
    }

    private bool Read(HdrDisplay target) =>
        read(target) ?? throw new InvalidOperationException("Não foi possível consultar HDR na tela de jogo.");

    private void Complete()
    {
        File.Delete(path);
        _original = null;
    }

    private HdrDisplay Resolve(string? name, string? pathToMatch)
    {
        var displays = activeDisplays();
        var target = displays.FirstOrDefault(d => pathToMatch is null
            ? Same(d.Name, name) : Same(d.DevicePath, pathToMatch));
        // A cloned source can address more than one physical target. Never guess which is first.
        if (string.IsNullOrWhiteSpace(target.Name) || string.IsNullOrWhiteSpace(target.DevicePath)
            || displays.Count(d => Same(d.DevicePath, target.DevicePath)) != 1
            || displays.Count(d => Same(d.Name, target.Name)) != 1)
            throw new InvalidOperationException("Tela de HDR ausente ou ambígua.");
        return target;
    }

    private static bool Same(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
