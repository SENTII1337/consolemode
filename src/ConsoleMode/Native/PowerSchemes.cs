using System.Runtime.InteropServices;
using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

internal static class PowerSchemes
{
    private const uint AccessScheme = 16;
    private const uint NoMoreItems = 259;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerEnumerate(nint root, nint scheme, nint subgroup, uint access,
        uint index, out Guid buffer, ref uint bytes);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerReadFriendlyName(nint root, in Guid scheme, nint subgroup, nint setting,
        [Out] byte[] buffer, ref uint bytes);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerGetActiveScheme(nint root, out nint value);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("powrprof.dll", ExactSpelling = true)]
    private static extern uint PowerSetActiveScheme(nint root, in Guid id);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint LocalFree(nint memory);

    private static Guid? Active()
    {
        if (PowerGetActiveScheme(0, out var value) != 0 || value == 0) return null;
        try { return Marshal.PtrToStructure<Guid>(value); }
        finally { LocalFree(value); }
    }

    internal static PowerInventory? Read()
    {
        var plans = new List<PowerPlan>();
        var buffer = new byte[4096];
        for (uint index = 0; index < 128; index++)
        {
            uint size = 16;
            var result = PowerEnumerate(0, 0, 0, AccessScheme, index, out var id, ref size);
            if (result == NoMoreItems)
                return Active() is { } current && plans.Any(plan => plan.Id == current)
                    ? new(current, plans.ToArray()) : null;
            if (result != 0 || size != 16 || id == Guid.Empty || plans.Any(plan => plan.Id == id)) return null;

            size = (uint)buffer.Length;
            var name = PowerReadFriendlyName(0, id, 0, 0, buffer, ref size) == 0 && size <= buffer.Length
                ? Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0').Trim() : "";
            plans.Add(new(id, name.Length > 0 ? name : id.ToString("D")));
        }
        return null;
    }

    internal static bool SwitchIfCurrent(Guid expected, Guid requested) =>
        Active() == expected && PowerSetActiveScheme(0, requested) == 0;
}
