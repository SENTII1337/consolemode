using System.Runtime.InteropServices;
using System.Text;
using ConsoleMode.Services;
using Microsoft.Win32.SafeHandles;

namespace ConsoleMode.Native;

/// <summary>A read-only handle to one process instance. A zero-time wait checks
/// that instance even if the numeric process ID is later recycled.</summary>
internal sealed class ProcessLifetime : IWatchedProcess
{
    private const uint QueryLimited = 0x1000;
    private const uint Synchronize = 0x00100000;
    private const uint WaitTimeout = 258;
    private readonly SafeProcessHandle _handle;
    public int Id { get; }
    public long Created { get; }
    public string Image { get; }
    public bool IsRunning => !_handle.IsClosed && WaitForSingleObject(_handle, 0) == WaitTimeout;

    private ProcessLifetime(SafeProcessHandle handle, int id, long created, string image)
    {
        _handle = handle;
        Id = id;
        Created = created;
        Image = image;
    }

    public static ProcessLifetime? Open(int id)
    {
        if (id <= 0) return null;
        var handle = OpenProcess(QueryLimited | Synchronize, false, (uint)id);
        try
        {
            var (image, created) = Read(handle);
            if (image is null || created == 0 || !ProcessIdToSessionId((uint)id, out var session)
                || session != ProcessCatalog.SessionId || WaitForSingleObject(handle, 0) != WaitTimeout) return null;
            var instance = new ProcessLifetime(handle, id, created, image);
            handle = null; // ownership transferred
            return instance;
        }
        finally { handle?.Dispose(); }
    }

    public void Dispose() => _handle.Dispose();

    public static (string? Path, long Created) OwnerOf(uint pid)
    {
        using var handle = OpenProcess(QueryLimited, false, pid);
        return Read(handle);
    }

    private static (string? Path, long Created) Read(SafeProcessHandle handle)
    {
        if (handle.IsInvalid) return default;
        var path = new StringBuilder(1024);
        var size = path.Capacity;
        var exe = QueryFullProcessImageName(handle, 0, path, ref size) ? path.ToString() : null;
        return (exe, GetProcessTimes(handle, out var created, out _, out _, out _) ? created : 0);
    }

    [DllImport("kernel32.dll")]
    private static extern bool ProcessIdToSessionId(uint process, out uint session);

    [DllImport("kernel32.dll")] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
    [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder name, ref int size);
}
