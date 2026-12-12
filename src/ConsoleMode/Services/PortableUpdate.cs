using System.Diagnostics;
using System.Globalization;

namespace ConsoleMode.Services;

/// <summary>The portable process must exit before its executable can be replaced.
/// The batch file contains only fixed ASCII commands. Pass Unicode paths in the
/// child environment, keeping them out of the batch file and command line.</summary>
internal static class PortableUpdate
{
    internal const string ScriptName = "swap.cmd";
    internal const string Script = """
        @echo off
        setlocal DisableDelayedExpansion
        set /a remaining=60 >nul
        :wait
        "%CM_SYSTEM%\tasklist.exe" /fi "PID eq %CM_PID%" /fo csv /nh | "%CM_SYSTEM%\find.exe" "%CM_PID%" >nul
        if errorlevel 1 goto swap
        set /a remaining-=1 >nul
        if %remaining% leq 0 exit /b 1
        "%CM_SYSTEM%\ping.exe" -n 2 127.0.0.1 >nul
        goto wait
        :swap
        move /y "%CM_FILE%" "%CM_EXE%" >nul
        if errorlevel 1 exit /b 1
        start "" "%CM_EXE%"
        """;

    public static ProcessStartInfo StartInfo(string folder, string file, string exe)
    {
        var info = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = "/d /v:off /c " + ScriptName,
            WorkingDirectory = folder,
            CreateNoWindow = true,
            UseShellExecute = false
        };
        info.Environment["CM_SYSTEM"] = Environment.SystemDirectory;
        info.Environment["CM_PID"] = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        info.Environment["CM_FILE"] = file;
        info.Environment["CM_EXE"] = exe;
        return info;
    }
}
