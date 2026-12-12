using ConsoleMode.Models;
using ConsoleMode.Native;
using Microsoft.Win32;

namespace ConsoleMode.Services;

public sealed class VideoFeaturesService
{
    private const string VrrKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    private HdrSession? _hdr;
    private HdrSession Hdr => _hdr ??= new HdrSession(Path.Combine(AppPaths.DataDir, "hdr_backup.json"),
        () => NativeDisplays.ListMonitors().Where(m => m.IsActive)
            .Select(m => new HdrDisplay(m.GdiName, m.DevicePath)).ToArray(), ReadHdr, SetAndVerifyHdr);

    public bool HdrRestorePending { get; private set; }
    public bool RestorePending => HdrRestorePending || VrrRestorePending;

    private static bool? ReadHdr(HdrDisplay target) => CcdHelper.GetHdrStatus(target.Name, target.DevicePath) switch
    {
        2 => true,
        1 => false,
        _ => null
    };

    private static void SetAndVerifyHdr(HdrDisplay target, bool enabled)
    {
        var code = CcdHelper.SetHdrState(target.Name, enabled, target.DevicePath);
        if (code != 0) throw new InvalidOperationException($"Falha ao alterar HDR em {target.Name} (código {code}).");
        // Some drivers report an intermediate mode during a change.
        for (var attempt = 0; attempt < 6; attempt++)
        {
            if (attempt > 0) Thread.Sleep(100);
            if (ReadHdr(target) == enabled) return;
        }
        throw new IOException("Alteração de HDR não confirmada.");
    }

    public bool SetHdr(string monitorName, bool on, ConsoleRuntimeState state, string expectedPath)
    {
        try
        {
            // Changes made from the desktop menu are permanent and must not leak into a later session.
            if (!state.IsActive)
            {
                if (string.IsNullOrWhiteSpace(expectedPath)) return false;
                SetAndVerifyHdr(new HdrDisplay(monitorName, expectedPath), on);
                return true;
            }
            Hdr.Set(monitorName, on, expectedPath);
            state.HdrApplied = Hdr.Original == false;
            state.HdrMonitor = state.HdrApplied ? monitorName : null;
            state.HdrTurnedOffByUser = Hdr.Original == true;
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"HDR: não foi possível alterar em {monitorName}: {ex.Message}");
            return false;
        }
    }

    public void RestoreHdr(ConsoleRuntimeState state)
    {
        try
        {
            Hdr.Restore();
            HdrRestorePending = false;
            state.HdrApplied = state.HdrTurnedOffByUser = false;
            state.HdrMonitor = null;
        }
        catch (Exception ex)
        {
            HdrRestorePending = true;
            AppLog.Write($"HDR: restauração pendente: {ex.Message}");
        }
    }

    public bool? ReadHdrSetting(string monitorName, string? expectedPath = null) => CcdHelper.GetHdrStatus(monitorName, expectedPath) switch
    {
        2 => true,
        1 => false,
        _ => null
    };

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
