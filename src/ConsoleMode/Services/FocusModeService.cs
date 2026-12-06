using System.Runtime.InteropServices;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

/// <summary>Best-effort session quiet mode. A shell compatibility failure never cancels a TV session.</summary>
public sealed class FocusModeService
{
    private readonly object _gate = new();
    private FocusModeSession? _session;
    private FocusModeSession Session => _session ??= new FocusModeSession(
        Path.Combine(AppPaths.DataDir, "focus_mode_backup.json"), new QuietHoursProfiles());

    public FocusModeService() { }

    /// <summary>Allows a separate journal and backend for a controlled native compatibility probe.</summary>
    public FocusModeService(string journalPath, IFocusModeProfile profiles) => _session = new FocusModeSession(journalPath, profiles);

    public string? LastErrorKey { get; private set; }
    public bool HasPendingRestore { get { lock (_gate) return Session.HasBackup; } }

    public bool Prepare()
    {
        lock (_gate)
        {
            LastErrorKey = null;
            try
            {
                Session.Prepare();
                AppLog.Write("Notificações: perfil silencioso do Windows confirmado para a sessão");
                return true;
            }
            catch (Exception ex)
            {
                LastErrorKey = "FocusModeUnavailable";
                AppLog.Write($"Notificações: modo silencioso indisponível ({ex.GetType().Name}, 0x{Marshal.GetHRForException(ex):X8})");
                return false;
            }
        }
    }

    public bool Restore()
    {
        lock (_gate)
        {
            LastErrorKey = null;
            try
            {
                var hadBackup = Session.HasBackup;
                Session.Restore();
                if (hadBackup) AppLog.Write("Notificações: perfil anterior restaurado ou escolha manual preservada");
                return true;
            }
            catch (Exception ex)
            {
                LastErrorKey = "FocusModeRestoreFailed";
                AppLog.Write($"Notificações: restauração não confirmada; cópia mantida ({ex.GetType().Name}, 0x{Marshal.GetHRForException(ex):X8})");
                return false;
            }
        }
    }

    public bool Recover() => Restore();
}
