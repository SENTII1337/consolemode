using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>Protect the last desktop until it is restored or the user explicitly
/// chooses a new one. Only automatic retries have a limit.</summary>
internal sealed class SessionRecovery(string journalPath, params string[] snapshots)
{
    public bool Pending { get; private set; }

    private FileStream? Open()
    {
        Pending = true; // An access error is not proof that the old session is gone.
        try { return File.OpenRead(journalPath); }
        catch (FileNotFoundException) { Pending = false; return null; }
        catch (DirectoryNotFoundException) { Pending = false; return null; }
    }

    public bool CanStart()
    {
        using var file = Open();
        return file is null;
    }
    public void BeginRestore() => Pending = true;

    public SessionJournal? Prepare(bool automatic)
    {
        SessionJournal? journal;
        using (var file = Open())
        {
            if (file is null || file.Length > RecoveryFile.JournalBytes) return null;
            journal = SessionJournal.Parse(RecoveryFile.ReadText(file, RecoveryFile.JournalBytes));
        }
        if (journal is null || journal.StartedAt == default || string.IsNullOrWhiteSpace(journal.FullscreenMode)
            || journal.RecoveryAttempts < 0 || journal.DesktopIcons?.Any(icon => string.IsNullOrEmpty(icon.Name)) == true
            || journal.Displays?.ReadLayout().Count == 0)
            return null;
        if (automatic)
        {
            if (!SessionJournal.ShouldRecover(journal)) return null;
            // Do not repeatedly apply an unverifiable layout if the counter cannot be persisted.
            journal.RecoveryAttempts++;
            SessionJournal.Write(journalPath, journal);
        }
        return journal;
    }

    public void Finish(bool restored)
    {
        Pending = true;
        if (!restored) return;
        File.Delete(journalPath);
        Pending = false;
    }

    public string? Archive()
    {
        if (CanStart()) return null;
        var folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(journalPath))!,
            "recovery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        foreach (var file in snapshots)
        {
            try { File.Copy(file, Path.Combine(folder, Path.GetFileName(file))); }
            catch (FileNotFoundException) { } // Some older sessions lack metadata or audio.
        }
        // Move the marker last. Any earlier error keeps the original set recoverable.
        File.Move(journalPath, Path.Combine(folder, Path.GetFileName(journalPath)));
        Pending = false;
        return folder;
    }
}

/// <summary>Independent cleanup steps must still run after one backend fails.
/// TV standby or input switching is safe only once the desktop has been verified.</summary>
internal sealed class RestoreSteps(Action<string> log, Func<bool>? mayApply = null)
{
    public bool HadError { get; private set; }
    public bool ScreensRestored { get; private set; }

    public bool Run(string label, Action action)
    {
        try
        {
            if (mayApply?.Invoke() == false) throw new OperationCanceledException("Sessão do Windows inativa");
            action();
            return true;
        }
        catch (Exception ex)
        {
            HadError = true;
            log($"Restauração de {label}: {ex.Message}");
            return false;
        }
    }

    public void RestoreDisplays(Func<RestoreResult> restore)
    {
        ScreensRestored = false;
        Run("telas", () =>
        {
            var result = restore();
            foreach (var issue in result.Issues) log($"Restauração das telas: {issue}");
            ScreensRestored = result.Success && result.Issues.Count == 0;
        });
    }

    public void RestoreTv(Action restore)
    {
        if (ScreensRestored) Run("TV", restore);
    }
}
