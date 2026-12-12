using ConsoleMode.Models;
using ConsoleMode.Native;
using Microsoft.Win32;

namespace ConsoleMode.Services;

public sealed class VideoFeaturesService
{
    private const string VrrKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    public bool EnableHdr(string monitorName, ConsoleRuntimeState state)
    {
        var status = CcdHelper.GetHdrStatus(monitorName);
        if (status < 1)
        {
            AppLog.Write($"HDR não disponível em {monitorName}");
            return false;
        }
        if (status == 2) return true;
        var code = CcdHelper.SetHdrState(monitorName, true);
        if (code != 0)
        {
            AppLog.Write($"Falha ao ativar HDR em {monitorName} (código {code})");
            return false;
        }
        state.HdrApplied = true;
        state.HdrMonitor = monitorName;
        return true;
    }

    public void RestoreHdr(ConsoleRuntimeState state)
    {
        // The session menu turned off an HDR that was on before: put it back.
        if (state.HdrTurnedOffByUser && !string.IsNullOrWhiteSpace(state.FocusMonitor))
        {
            CcdHelper.SetHdrState(state.FocusMonitor, true);
            state.HdrTurnedOffByUser = false;
        }
        if (!state.HdrApplied) return;
        if (!string.IsNullOrWhiteSpace(state.HdrMonitor))
            CcdHelper.SetHdrState(state.HdrMonitor, false);
        state.HdrApplied = false;
        state.HdrMonitor = null;
    }

    /// <summary>Session menu toggle. Tracks what to undo at Stop(): only what the user changed.</summary>
    public bool SetHdrFromMenu(string monitorName, bool on, ConsoleRuntimeState state)
    {
        if (CcdHelper.SetHdrState(monitorName, on) != 0) return false;
        if (on)
        {
            if (state.HdrTurnedOffByUser) state.HdrTurnedOffByUser = false;   // back to how it was
            else { state.HdrApplied = true; state.HdrMonitor = monitorName; }
        }
        else
        {
            if (state.HdrApplied) { state.HdrApplied = false; state.HdrMonitor = null; }
            else state.HdrTurnedOffByUser = true;
        }
        return true;
    }

    public bool IsHdrOn(string monitorName) => CcdHelper.GetHdrStatus(monitorName) == 2;

    private const string GlobalSettings = "DirectXUserGlobalSettings";
    private VrrSession? _vrr;
    private VrrSession Vrr => _vrr ??= new VrrSession(
        Path.Combine(AppPaths.DataDir, "vrr_backup.json"), ReadVrr, ReplaceVrr);

    public bool VrrRestorePending { get; private set; }

    public bool EnableVrr(ConsoleRuntimeState state)
    {
        try
        {
            Vrr.Enable();
            state.VrrApplied = Vrr.HasBackup;
            VrrRestorePending = false;
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Falha ao ativar VRR: {ex.Message}");
            return false;
        }
    }

    public void RestoreVrr()
    {
        try
        {
            Vrr.Restore();
            VrrRestorePending = false;
        }
        catch (Exception ex)
        {
            VrrRestorePending = true;
            AppLog.Write($"VRR: restauração pendente: {ex.Message}");
        }
    }

    private static string? ReadVrr()
    {
        using var key = Registry.CurrentUser.OpenSubKey(VrrKey);
        return ReadPreferences(key);
    }

    private static string? ReadPreferences(RegistryKey? key)
    {
        if (key?.GetValue(GlobalSettings, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not { } value)
            return null;
        if (value is not string text || key.GetValueKind(GlobalSettings) != RegistryValueKind.String)
            throw new InvalidDataException("Tipo de preferências do DirectX desconhecido.");
        return text;
    }

    private static void ReplaceVrr(string? expected, string? next)
    {
        using var key = Registry.CurrentUser.CreateSubKey(VrrKey);
        if (ReadPreferences(key) != expected)
            throw new IOException("As preferências do DirectX mudaram durante a gravação.");
        if (next is null) key.DeleteValue(GlobalSettings, throwOnMissingValue: false);
        else key.SetValue(GlobalSettings, next, RegistryValueKind.String);
    }
}
