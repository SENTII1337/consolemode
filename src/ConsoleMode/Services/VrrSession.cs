using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConsoleMode.Services;

/// <summary>DirectX stores several preferences in one value. Remember only the original
/// VRR flag, and edit the latest value so other changes made during play survive.</summary>
internal sealed class VrrSession(string path, Func<string?> read, Action<string?, string?> replace)
{
    private const string Key = "VRROptimizeEnable";
    private const string Owner = "ConsoleMode.VRR.v1";
    private readonly object _gate = new();

    private enum Original { MissingValue = 1, Unspecified, Disabled }
    private sealed record Backup([property: JsonRequired] string Owner, [property: JsonRequired] Original State);
    private readonly record struct Flag(int Start, int Length, int ValueIndex, bool Enabled);

    public bool HasBackup => File.Exists(path);

    public void Enable()
    {
        lock (_gate)
        {
            if (File.Exists(path)) RestoreCore();
            var current = read();
            var flag = FindFlag(current);
            if (flag is { Enabled: true }) return;
            var original = current is null ? Original.MissingValue
                : flag is null ? Original.Unspecified : Original.Disabled;
            var next = flag is { } existing ? SetDigit(current!, existing, '1') : $"{Key}=1;{current}";
            RecoveryFile.WriteText(path, JsonSerializer.Serialize(new Backup(Owner, original)), overwrite: false);
            replace(current, next);
            if (FindFlag(read()) is not { Enabled: true }) throw new IOException("VRR não confirmado.");
        }
    }

    public void Restore()
    {
        lock (_gate) RestoreCore();
    }

    private void RestoreCore()
    {
        if (!File.Exists(path)) return;
        var backup = JsonSerializer.Deserialize<Backup>(RecoveryFile.ReadText(path));
        if (backup is null || backup.Owner != Owner || !Enum.IsDefined(backup.State))
            throw new InvalidDataException("Cópia de VRR inválida.");

        var current = read();
        // Another program or the user already changed the flag. Leave their choice alone.
        if (FindFlag(current) is { Enabled: true } flag)
        {
            string? next = backup.State == Original.Disabled
                ? SetDigit(current!, flag, '0')
                : current!.Remove(flag.Start, flag.Length);
            if (backup.State == Original.MissingValue && next.Length == 0) next = null;
            replace(current, next);
            if (read() != next) throw new IOException("Restauração de VRR não confirmada.");
        }
        File.Delete(path);
    }

    private static string SetDigit(string value, Flag flag, char digit) =>
        string.Concat(value.AsSpan(0, flag.ValueIndex), digit.ToString(), value.AsSpan(flag.ValueIndex + 1));

    private static Flag? FindFlag(string? value)
    {
        if (value is null) return null;
        Flag? result = null;
        var start = 0;
        while (start < value.Length)
        {
            var end = value.IndexOf(';', start);
            if (end < 0) end = value.Length;
            var field = value.AsSpan(start, end - start);
            var equals = field.IndexOf('=');
            var name = (equals < 0 ? field : field[..equals]).Trim();
            if (name.Equals(Key, StringComparison.OrdinalIgnoreCase))
            {
                var setting = field[(equals + 1)..].Trim();
                if (result is not null || equals < 0 || setting.Length != 1 || setting[0] is not ('0' or '1'))
                    throw new InvalidDataException("Opção de VRR ambígua ou desconhecida.");
                result = new Flag(start, end - start + (end < value.Length ? 1 : 0),
                    start + field.TrimEnd().Length - 1, setting[0] == '1');
            }
            start = end + 1;
        }
        return result;
    }
}
