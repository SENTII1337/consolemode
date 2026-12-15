namespace ConsoleMode.Services;

internal enum AppPackage { Portable, Installed, PortableFolder }

internal static class AppPackaging
{
    internal const string InstalledMarker = "ConsoleMode.installed";

    // Both the installer and the ZIP contain ConsoleMode.dll. Check the
    // installer marker first. A self-extracting EXE unpacks its DLL elsewhere.
    internal static AppPackage Detect(string exeDir)
    {
        if (File.Exists(Path.Combine(exeDir, InstalledMarker))) return AppPackage.Installed;
        return File.Exists(Path.Combine(exeDir, "ConsoleMode.dll"))
            ? AppPackage.PortableFolder : AppPackage.Portable;
    }
}
