using System.Text.Json;

namespace ConsoleMode.Services;

internal sealed record PowerPlan(Guid Id, string Name);

internal sealed record PowerInventory(Guid Active, PowerPlan[] Plans)
{
    internal bool Contains(Guid id) => id != Guid.Empty && Plans.Any(plan => plan.Id == id);
}

/// <summary>Switch only between existing Windows plans. Keep the undo record separate so a
/// missing or deleted plan cannot hold the display and audio journal open.</summary>
internal sealed class PowerPlanSession(string file, Func<PowerInventory?> read,
    Func<Guid, Guid, bool> switchIfCurrent, Action<Exception> report)
{
    private sealed record Checkpoint(Guid Original, Guid Applied);
    private const int MaxBytes = 4096;

    internal static string? Normalize(string? value) =>
        Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty ? id.ToString("D") : null;

    internal bool Pending => File.Exists(file);
    internal bool Skipped { get; private set; }

    internal void Begin(string? requested)
    {
        Skipped = false;
        if (Normalize(requested) is not { } valid) return;
        Skipped = true;
        try
        {
            var id = Guid.Parse(valid);
            if (Pending || read() is not { } before || !before.Contains(before.Active) || !before.Contains(id)) return;
            if (id != before.Active)
            {
                var checkpoint = new Checkpoint(before.Active, id);
                RecoveryFile.WriteText(file, JsonSerializer.Serialize(checkpoint), MaxBytes, overwrite: false);
                if (!switchIfCurrent(checkpoint.Original, id))
                {
                    File.Delete(file);
                    return;
                }
                // A failed readback is ambiguous. Keep the checkpoint in case the change took effect.
                if (read()?.Active != id) return;
            }
            Skipped = false;
        }
        catch (Exception ex) { report(ex); }
    }

    internal void Restore()
    {
        if (!Pending) return;
        var checkpoint = JsonSerializer.Deserialize<Checkpoint>(RecoveryFile.ReadText(file, MaxBytes));
        if (checkpoint is null || checkpoint.Original == Guid.Empty || checkpoint.Applied == Guid.Empty
            || checkpoint.Original == checkpoint.Applied)
            throw new InvalidDataException("Cópia do plano de energia inválida.");
        var now = read();
        if (now is null || !now.Contains(now.Active))
            throw new InvalidOperationException("Não foi possível consultar o plano de energia atual.");

        // Do not undo a later change by the user or a laptop power management utility.
        if (now.Active == checkpoint.Applied && (!now.Contains(checkpoint.Original)
            || !switchIfCurrent(checkpoint.Applied, checkpoint.Original)
            || read()?.Active != checkpoint.Original))
            throw new InvalidOperationException("O plano de energia anterior não foi confirmado.");
        File.Delete(file);
    }
}
