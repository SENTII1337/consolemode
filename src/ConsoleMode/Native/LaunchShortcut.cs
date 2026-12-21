using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>Import an existing game shortcut's launch command without running or resolving the shortcut.</summary>
[SupportedOSPlatform("windows")]
internal static class LaunchShortcut
{
    internal static LaunchRecipe Read(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || new FileInfo(path).Length > 1024 * 1024)
            throw new InvalidDataException();
        var type = Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"), throwOnError: true)!;
        var instance = Activator.CreateInstance(type)!;
        try
        {
            ((IPersistFile)instance).Load(path, 0);
            var link = (IShellLink)instance;
            var target = new StringBuilder(32768);
            var arguments = new StringBuilder(8193);
            var directory = new StringBuilder(32768);
            link.GetPath(target, target.Capacity, 0, 4); // SLGP_RAWPATH, no Resolve or shell execution
            link.GetArguments(arguments, arguments.Capacity);
            link.GetWorkingDirectory(directory, directory.Capacity);
            return LaunchRecipe.Create(target.ToString(), arguments.ToString(), directory.ToString());
        }
        finally { Marshal.FinalReleaseComObject(instance); }
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, nint findData, uint flags);
        void GetIDList(out nint pidl);
        void SetIDList(nint pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
    }
}
