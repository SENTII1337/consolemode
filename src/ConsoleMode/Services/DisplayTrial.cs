using System.Text.Json;
using ConsoleMode.Models;

namespace ConsoleMode.Services;

internal enum DisplayDecision { Unchanged, Accepted, Reverted, Failed, Pending }

internal sealed record DisplayReading(string Id, string Path, SavedDisplayMode Mode, bool? Hdr, ScreenRect? Bounds);

/// <summary>One reversible display edit. The owning session already has its
/// durable desktop backup. A standalone menu must create its own first.</summary>
internal sealed record DisplayTrial(string Id, string Path, SavedDisplayMode? BeforeMode, bool? BeforeHdr,
    SavedDisplayMode? ProposedMode, bool? ProposedHdr)
{
    private const int MaxBytes = 32 * 1024;
    public bool Persisting { get; init; }

    internal static DisplayTrial Plan(DisplayReading before, SavedDisplayMode? mode, bool? hdr)
    {
        if (string.IsNullOrWhiteSpace(before.Id) || string.IsNullOrWhiteSpace(before.Path)
            || before.Mode is not { Width: > 0, Height: > 0, Frequency: > 0 } || !GameDisplayMode.Valid(before.Mode)
            || mode is not null && !GameDisplayMode.Valid(mode) || hdr.HasValue && !before.Hdr.HasValue)
            throw new InvalidOperationException("Estado da tela indisponível.");
        if (mode is not null && Fits(before.Mode, mode, accepted: false)) mode = null;
        if (hdr == before.Hdr) hdr = null;
        return new(before.Id, before.Path, mode is null ? null : before.Mode, hdr.HasValue ? before.Hdr : null, mode, hdr);
    }

    private static bool Fits(SavedDisplayMode now, SavedDisplayMode wanted, bool accepted) =>
        (wanted.Width == 0 || wanted.Width == now.Width) && (wanted.Height == 0 || wanted.Height == now.Height)
        && DisplayRate.Matches(wanted, now.Frequency, now.ExactRate, accepted);

    internal bool SameDisplay(DisplayReading? now) => now is not null
        && Id.Equals(now.Id, StringComparison.OrdinalIgnoreCase) && Path.Equals(now.Path, StringComparison.OrdinalIgnoreCase);

    internal bool Verified(DisplayReading? now) => SameDisplay(now)
        && (ProposedMode is null || Fits(now!.Mode, ProposedMode, accepted: true))
        && (!ProposedHdr.HasValue || now!.Hdr == ProposedHdr);

    internal DisplayDecision Run(Func<DisplayReading?> read, Action<SavedDisplayMode?, bool?, bool> apply,
        Func<ScreenRect, bool> confirm, Action<Exception> report, string? checkpoint, CancellationToken token)
    {
        if (ProposedMode is null && !ProposedHdr.HasValue) return DisplayDecision.Unchanged;
        var saved = false;
        var attempted = false;
        var persisting = false;
        var declined = false;
        var verified = false;
        try
        {
            token.ThrowIfCancellationRequested();
            if (checkpoint is not null)
            {
                RecoveryFile.WriteText(checkpoint, JsonSerializer.Serialize(this), MaxBytes, overwrite: false);
                saved = true;
            }
            var current = read();
            if (!SameDisplay(current) || BeforeMode is not null && !Fits(current!.Mode, BeforeMode, false)
                || BeforeHdr.HasValue && current!.Hdr != BeforeHdr)
                throw new InvalidOperationException("Tela alterada antes do teste.");
            token.ThrowIfCancellationRequested();
            attempted = true;
            apply(ProposedMode, ProposedHdr, false);
            var shown = read();
            if (!Verified(shown) || shown?.Bounds is not { Width: > 0, Height: > 0 } bounds)
                throw new InvalidOperationException("Modo da tela não confirmado pelo Windows.");
            verified = true;
            token.ThrowIfCancellationRequested();
            if (confirm(bounds))
            {
                token.ThrowIfCancellationRequested();
                if (!Verified(read())) throw new InvalidOperationException("Tela alterada durante a confirmação.");
                if (checkpoint is not null && ProposedMode is not null)
                {
                    // A crash between saving the driver setting and deleting the
                    // checkpoint must be able to undo both the live and saved mode.
                    RecoveryFile.WriteText(checkpoint, JsonSerializer.Serialize(this with { Persisting = true }), MaxBytes);
                    persisting = true;
                    apply(ProposedMode, null, true);
                    if (!Verified(read())) throw new InvalidOperationException("Não foi possível salvar o modo.");
                }
                if (checkpoint is not null) File.Delete(checkpoint);
                return DisplayDecision.Accepted;
            }
            declined = true;
        }
        catch (Exception ex) { report(ex); }
        try
        {
            if (attempted && !RollBack(read, apply, force: !verified, persist: persisting))
                return DisplayDecision.Pending;
            if (saved) File.Delete(checkpoint!);
        }
        catch (Exception ex) { report(ex); return DisplayDecision.Pending; }
        return declined || token.IsCancellationRequested ? DisplayDecision.Reverted : DisplayDecision.Failed;
    }

    // Recheck identity after every HDMI change. Once a user has seen the
    // proposal, keep any unrelated resolution they picked while it was open.
    private bool RollBack(Func<DisplayReading?> read, Action<SavedDisplayMode?, bool?, bool> apply,
        bool force, bool persist)
    {
        var current = read();
        if (current is null || !SameDisplay(current)) return false;
        if (BeforeHdr.HasValue && !current.Hdr.HasValue) return false;
        var mode = BeforeMode is not null && (persist || !Fits(current.Mode, BeforeMode, false))
            && (force || ProposedMode is not null && Fits(current.Mode, ProposedMode, true)) ? BeforeMode : null;
        var hdr = BeforeHdr.HasValue && current.Hdr != BeforeHdr ? BeforeHdr : null;
        if (mode is null && hdr is null) return true;
        apply(mode, hdr, persist);
        var restored = read();
        return SameDisplay(restored) && (mode is null || Fits(restored!.Mode, mode, true))
            && (!hdr.HasValue || restored!.Hdr == hdr);
    }

    internal static bool Recover(string path, Func<DisplayTrial, DisplayReading?> read,
        Action<DisplayTrial, SavedDisplayMode?, bool?, bool> apply)
    {
        if (!File.Exists(path)) return false;
        if (JsonSerializer.Deserialize<DisplayTrial>(RecoveryFile.ReadText(path, MaxBytes)) is not { } entry
            || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Path)
            || (entry.ProposedMode is null) != (entry.BeforeMode is null)
            || entry.ProposedHdr.HasValue != entry.BeforeHdr.HasValue
            || entry.ProposedHdr.HasValue && entry.ProposedHdr == entry.BeforeHdr
            || entry.ProposedMode is null && (entry.Persisting || !entry.ProposedHdr.HasValue)
            || entry.BeforeMode is { } before && (before.Width <= 0 || before.Height <= 0 || before.Frequency <= 0
                || !GameDisplayMode.Valid(before) || !GameDisplayMode.Valid(entry.ProposedMode!)
                || Fits(before, entry.ProposedMode!, accepted: false)))
            throw new InvalidDataException("Cópia de teste de vídeo inválida.");
        if (!entry.RollBack(() => read(entry), (mode, hdr, persist) => apply(entry, mode, hdr, persist),
                force: false, persist: entry.Persisting)) return false;
        File.Delete(path);
        return true;
    }
}
