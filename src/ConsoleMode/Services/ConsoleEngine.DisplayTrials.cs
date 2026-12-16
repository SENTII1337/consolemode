using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    private static string TrialFile => Path.Combine(AppPaths.DataDir, "display-trial.json");
    internal bool DisplayTrialPending => File.Exists(TrialFile);
    internal Func<ScreenRect?, CancellationToken, bool>? ConfirmDisplay { get; set; }
    internal Action<DisplayDecision>? DisplayResult { get; set; }

    internal DisplayDecision PreviewDisplay(string id, SavedDisplayMode? mode, bool? hdr, CancellationToken token)
    {
        if (DisplayTrialPending || !State.IsActive && DesktopRestorePending) return DisplayDecision.Pending;
        var before = ReadDisplay(id);
        if (before is null || ConfirmDisplay is not { } confirm) return DisplayDecision.Failed;
        var trial = DisplayTrial.Plan(before, mode, hdr);
        if (trial.BeforeMode is { } original && !Monitors.CanRestoreMode(trial.Id, trial.Path, original))
            return DisplayDecision.Failed;
        var decision = trial.Run(() => ReadDisplay(trial.Id),
            (timing, color, persist) => ApplyTrial(trial, timing, color, persist),
            bounds => confirm(bounds, token),
            ex => AppLog.Write($"evento=teste_tela falha={ex.GetType().Name}"),
            State.IsActive ? null : TrialFile, token);
        AppLog.Write($"evento=teste_tela resultado={decision} sessao={State.IsActive}");
        if (decision == DisplayDecision.Pending && State.IsActive) State.ShouldExit = true;
        return decision;
    }

    private DisplayReading? ReadDisplay(string id)
    {
        var monitor = GameScreenReadiness.Unique(Monitors.CurrentLayout(), id);
        if (monitor is not { IsActive: true, ActiveLayout: { } mode }) return null;
        return new(monitor.StableId, monitor.DevicePath,
            SavedDisplayMode.From(mode),
            Video.ReadHdrSetting(monitor.Name, monitor.DevicePath),
            GameScreenReadiness.VerifiedBounds(monitor, DisplayScreens.GetBounds));
    }

    private void ApplyTrial(DisplayTrial trial, SavedDisplayMode? mode, bool? hdr, bool persist)
    {
        MonitorInfo Target()
        {
            var current = GameScreenReadiness.Unique(Monitors.CurrentLayout(), trial.Id);
            return current is { IsActive: true } && current.StableId.Equals(trial.Id, StringComparison.OrdinalIgnoreCase)
                && current.DevicePath.Equals(trial.Path, StringComparison.OrdinalIgnoreCase)
                ? current : throw new InvalidOperationException("Identidade da tela alterada.");
        }

        if (mode is not null)
        {
            Monitors.ApplyFocusMode(Target().StableId, mode, expectedPath: trial.Path);
            if (persist) Monitors.PersistVerifiedMode(trial.Id, trial.Path, mode);
        }
        if (hdr.HasValue)
        {
            var monitor = Target();
            if (!Video.SetHdr(monitor.Name, hdr.Value, State, monitor.DevicePath))
                throw new InvalidOperationException("Falha na troca de HDR.");
        }
        if (State.IsActive)
        {
            var latest = Target();
            State.FocusMonitor = latest.Name;
            MonitorService.UpdateFocusRect(latest.Name, State);
        }
    }

    private bool RecoverDisplayTrial() => DisplayTrial.Recover(TrialFile, entry => ReadDisplay(entry.Id), ApplyTrial);
}
