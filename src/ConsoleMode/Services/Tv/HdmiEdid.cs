using ConsoleMode.Models;

namespace ConsoleMode.Services.Tv;

/// <summary>HDMI VSDB (OUI 00-0C-03) source physical address in CTA EDID extensions.</summary>
public static class HdmiEdid
{
    internal static int? SamsungInput(IReadOnlyList<MonitorInfo> screens, string stableId)
    {
        var matches = screens.Where(m => m.Matches(stableId)).Take(2).ToArray();
        if (matches.Length != 1 || !matches[0].ShortId.StartsWith("SAM", StringComparison.OrdinalIgnoreCase)) return null;
        return matches[0].HdmiInput is >= 1 and <= 4 ? matches[0].HdmiInput : null;
    }

    public static int? DetectInput(byte[]? edid)
    {
        if (edid is null || edid.Length < 128
            || !edid.AsSpan(0, 8).SequenceEqual(new byte[] { 0, 255, 255, 255, 255, 255, 255, 0 })
            || !ValidChecksum(edid.AsSpan(0, 128))) return null;
        var count = edid[126];
        if (edid.Length < (count + 1) * 128) return null;
        int? found = null;
        for (var block = 1; block <= count; block++)
        {
            var data = edid.AsSpan(block * 128, 128);
            if (!ValidChecksum(data)) return null;
            if (data[0] != 2 || data[1] < 3) continue;
            var end = data[2];
            if (end == 0) continue;
            if (end < 4 || end > 127) return null;
            for (var offset = 4; offset < end;)
            {
                var header = data[offset++];
                var length = header & 31;
                if (offset + length > end) return null;
                if ((header >> 5) == 3 && length >= 5
                    && data[offset] == 3 && data[offset + 1] == 12 && data[offset + 2] == 0)
                {
                    // Only direct TV connections a.0.0.0, ports 1-4. Receivers/switches,
                    // invalid addresses and conflicting VSDBs must never become guesses.
                    var port = data[offset + 3] >> 4;
                    if (port is < 1 or > 4 || (data[offset + 3] & 15) != 0 || data[offset + 4] != 0)
                        return null;
                    if (found is not null && found != port) return null;
                    found = port;
                }
                offset += length;
            }
        }
        return found;
    }

    private static bool ValidChecksum(ReadOnlySpan<byte> data)
    {
        var sum = 0;
        foreach (var b in data) sum += b;
        return (sum & 255) == 0;
    }
}
