using System.Net;
using System.Runtime.InteropServices;
using ConsoleMode.Services.Tv;

namespace ConsoleMode.Native;

/// <summary>Reads the on-link IPv4 neighbor populated by the discovery HTTP request; no elevation or shell.</summary>
internal static class NetworkNeighbor
{
    [DllImport("iphlpapi.dll")]
    private static extern int GetIpNetTable(nint table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order);

    public static string? ReadMac(IPAddress address)
    {
        var size = 0;
        if (GetIpNetTable(0, ref size, false) != 122 || size is < 4 or > 1048576) return null;
        var memory = Marshal.AllocHGlobal(size);
        try
        {
            var capacity = size;
            if (GetIpNetTable(memory, ref size, false) != 0) return null;
            var count = Marshal.ReadInt32(memory);
            if (count < 0 || count > (capacity - 4) / 24) return null;
            var matches = new HashSet<string>();
            var expected = address.GetAddressBytes();
            for (var i = 0; i < count; i++)
            {
                var row = memory + 4 + i * 24; // MIB_IPNETROW: index, length, MAC[8], IPv4[4], type.
                if (Marshal.ReadInt32(row, 4) != 6 || Marshal.ReadInt32(row, 20) is not (3 or 4)) continue;
                var ip = new byte[4];
                Marshal.Copy(row + 16, ip, 0, 4);
                if (!ip.SequenceEqual(expected)) continue;
                var mac = new byte[6];
                Marshal.Copy(row + 8, mac, 0, 6);
                var value = SamsungDiscovery.NormalizeMac(Convert.ToHexString(mac));
                if (value.Length > 0) matches.Add(value);
            }
            return matches.Count == 1 ? matches.Single() : null;
        }
        finally { Marshal.FreeHGlobal(memory); }
    }
}
