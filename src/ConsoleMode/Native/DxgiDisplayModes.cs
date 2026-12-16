using System.Runtime.InteropServices;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.Native;

/// <summary>Read-only DXGI enumeration on demand. No D3D device, swap chain,
/// output ownership or background GPU polling is needed to list modes.</summary>
internal static unsafe class DxgiDisplayModes
{
    private static readonly Guid Factory1 = new("770AAE78-F26F-4DBA-A829-253C83D1B387");
    private const uint Rgba8 = 28; // DXGI_FORMAT_R8G8B8A8_UNORM

    [StructLayout(LayoutKind.Sequential)]
    private struct OutputDesc
    {
        public fixed char DeviceName[32];
        public int Left, Top, Right, Bottom, Attached, Rotation;
        public nint Monitor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ModeDesc
    {
        public uint Width, Height, Numerator, Denominator, Format, ScanLineOrdering, Scaling;
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(in Guid iid, out nint factory);

    internal static SavedDisplayMode[] Supported(string name)
    {
        var gdi = NativeWindows.EnumerateDisplayModes(name).Select(m => new CachedDisplayMode(m.Width, m.Height, m.Frequency));
        try { return DisplayTimings.Merge(gdi, Read(name)); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or COMException)
        {
            AppLog.Write($"Telas: frequências DXGI indisponíveis ({ex.GetType().Name})");
            return DisplayTimings.Merge(gdi, []);
        }
    }

    private static DriverTiming[] Read(string name)
    {
        if (CreateDXGIFactory1(in Factory1, out var factory) < 0 || factory == 0) return [];
        try
        {
            // dxgi.h, IDXGIFactory1::EnumAdapters1 (12), IDXGIAdapter::EnumOutputs (7).
            var adapterAt = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)factory)[12];
            for (uint a = 0; a < 64; a++)
            {
                nint adapter = 0;
                if (adapterAt(factory, a, &adapter) < 0 || adapter == 0) break;
                try
                {
                    var outputAt = (delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)(*(nint**)adapter)[7];
                    for (uint o = 0; o < 64; o++)
                    {
                        nint output = 0;
                        if (outputAt(adapter, o, &output) < 0 || output == 0) break;
                        try
                        {
                            var describe = (delegate* unmanaged[Stdcall]<nint, OutputDesc*, int>)(*(nint**)output)[7];
                            OutputDesc desc = default;
                            if (describe(output, &desc) < 0 || desc.Attached == 0
                                || !name.Equals(new string(desc.DeviceName, 0, 32).TrimEnd('\0'), StringComparison.OrdinalIgnoreCase))
                                continue;
                            return ReadModes(output);
                        }
                        finally { Marshal.Release(output); }
                    }
                }
                finally { Marshal.Release(adapter); }
            }
        }
        finally { Marshal.Release(factory); }
        return [];
    }

    private static DriverTiming[] ReadModes(nint output)
    {
        // IDXGIOutput::GetDisplayModeList (8), desktop progressive modes.
        var enumerate = (delegate* unmanaged[Stdcall]<nint, uint, uint, uint*, ModeDesc*, int>)(*(nint**)output)[8];
        uint count = 0;
        if (enumerate(output, Rgba8, 0, &count, null) < 0 || count is 0 or > 16384) return [];
        var modes = new ModeDesc[count];
        fixed (ModeDesc* list = modes)
            if (enumerate(output, Rgba8, 0, &count, list) < 0 || count > modes.Length) return [];
        return modes.Take((int)count).Where(m => m.ScanLineOrdering <= 1 && m.Format == Rgba8)
            .Select(m => new DriverTiming((int)m.Width, (int)m.Height, new(m.Numerator, m.Denominator))).ToArray();
    }
}
