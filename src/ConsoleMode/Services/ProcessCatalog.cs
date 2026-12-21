using System.ComponentModel;
using System.Diagnostics;

namespace ConsoleMode.Services;

/// <summary>System.Diagnostics returns an owned Process object for every match.
/// Keep the lifetime of the whole snapshot independent of how many items the reader visits.</summary>
internal static class ProcessCatalog
{
    internal static TResult Inspect<T, TResult>(T[] items, Func<T[], TResult> read) where T : IDisposable
    {
        try { return read(items); }
        finally { foreach (var item in items) item.Dispose(); }
    }

    internal static readonly int SessionId = ReadSessionId();
    private static int ReadSessionId() { using var current = Process.GetCurrentProcess(); return current.SessionId; }

    private static Process[] Find(string name) =>
        string.IsNullOrWhiteSpace(name) ? [] :
            SessionIdentity.Filter(Process.GetProcessesByName(name), SessionId, process => process.SessionId);

    public static bool IsRunning(string name) => Inspect(Find(name), static items => items.Length != 0);

    public static (bool Running, nint[] Handles) Windows(string name) => Inspect(Find(name), static items =>
    {
        if (items.Length == 0) return (false, Array.Empty<nint>());
        var handles = new List<nint>();
        foreach (var process in items)
        {
            try
            {
                var handle = process.MainWindowHandle;
                if (handle != 0) handles.Add(handle);
            }
            catch (InvalidOperationException) { } // exited after enumeration
            catch (Win32Exception) { } // unavailable window
        }
        return (true, handles.ToArray());
    });

    public static int[] Ids(string name) =>
        Inspect(Find(name), static items => Array.ConvertAll(items, process => process.Id));

    public static nint MainWindow(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.SessionId == SessionId ? process.MainWindowHandle : 0;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { return 0; }
    }
}
