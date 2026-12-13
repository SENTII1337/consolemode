using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ConsoleMode.Services;

internal static class RtssDiscovery
{
    internal static string? Find(string? custom) => RtssSetup.Locate(Candidates(custom), Validate);

    private static IEnumerable<string?> Candidates(string? custom)
    {
        yield return custom;
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            yield return Path.Combine(Environment.GetFolderPath(folder), "RivaTuner Statistics Server", "RTSS.exe");
        yield return RunningPath();
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var file in Registered(hive, view)) yield return file;
    }

    private static string? RunningPath()
    {
        try
        {
            return ProcessCatalog.Inspect(Process.GetProcessesByName("RTSS"), processes =>
            {
                foreach (var process in processes)
                {
                    try { if (process.MainModule?.FileName is { } path) return path; }
                    catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
                return null;
            });
        }
        catch (Exception ex) { AppLog.Write($"RTSS: processo inacessível ({ex.GetType().Name})"); return null; }
    }

    private static List<string> Registered(RegistryHive hive, RegistryView view)
    {
        var found = new List<string>();
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var apps = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if (apps == null) return found;
            foreach (var key in apps.GetSubKeyNames())
            {
                try
                {
                    using var entry = apps.OpenSubKey(key);
                    if (entry?.GetValue("DisplayName") is not string title ||
                        !title.StartsWith("RivaTuner Statistics Server", StringComparison.OrdinalIgnoreCase)) continue;
                    if (entry.GetValue("InstallLocation") is string dir && !string.IsNullOrWhiteSpace(dir))
                        found.Add(Path.Combine(dir.Trim().Trim('"'), "RTSS.exe"));
                    if (entry.GetValue("DisplayIcon") is string icon) found.Add(icon.Split(',')[0]);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
            }
        }
        catch (Exception ex) { AppLog.Write($"RTSS: registro inacessível ({ex.GetType().Name})"); }
        return found;
    }

    // Verify the embedded signature offline. Never launch an arbitrary binary supplied by a registry value.
    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoNative
    {
        public uint Size;
        public IntPtr Path, Handle, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public IntPtr Policy, Client;
        public uint Ui, Revocation, Choice;
        public IntPtr File;
        public uint Action;
        public IntPtr State, Url;
        public uint Flags, Context;
        public IntPtr Settings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    internal static unsafe bool Validate(string path)
    {
        try
        {
            if (!Path.GetFileName(path).Equals("RTSS.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return false;
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var info = FileVersionInfo.GetVersionInfo(path);
            if (!string.Equals(info.OriginalFilename, "RTSS.exe", StringComparison.OrdinalIgnoreCase) ||
                !(info.ProductName == "RTSS" || info.ProductName == "RivaTuner Statistics Server")) return false;
            var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            fixed (char* name = path)
            {
                var file = new FileInfoNative { Size = (uint)sizeof(FileInfoNative), Path = (IntPtr)name };
                var data = new TrustData { Size = (uint)sizeof(TrustData), Ui = 2, Choice = 1,
                    File = (IntPtr)(&file), Flags = 0x1000 }; // WTD_CACHE_ONLY_URL_RETRIEVAL
                return WinVerifyTrust(new IntPtr(-1), ref action, ref data) == 0;
            }
        }
        catch (Exception ex) { AppLog.Write($"RTSS: validação falhou ({ex.GetType().Name})"); return false; }
    }

    internal static async Task<int> InstallAsync()
    {
        var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "winget.exe");
        if (!File.Exists(exe)) return -1;
        using var process = Process.Start(new ProcessStartInfo(exe, RtssSetup.Arguments) { UseShellExecute = false });
        if (process == null) return -1;
        await process.WaitForExitAsync().ConfigureAwait(false);
        AppLog.Write($"RTSS: WinGet terminou com código {process.ExitCode}");
        return process.ExitCode;
    }
}
