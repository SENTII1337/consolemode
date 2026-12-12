using System.Runtime.InteropServices;

namespace ConsoleMode.Services;

/// <summary>PDH returns an array of formatted double values followed by UTF-16 names.
/// Resolve each pointer as a checked offset into the returned bytes, without dereferencing it.</summary>
internal static class PerformanceCounterBuffer
{
    internal const int MaximumSize = 16 * 1024 * 1024;
    internal delegate void Visitor(ReadOnlySpan<char> name, double value);

    [StructLayout(LayoutKind.Sequential)]
    internal struct FormattedValue
    {
        public uint Status;
        public double Value;
        // PDH_CSTATUS_VALID_DATA and PDH_CSTATUS_NEW_DATA.
        public readonly bool Valid => Status is 0 or 1 && double.IsFinite(Value);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Item
    {
        public nuint Name;
        public FormattedValue Data;
    }

    public static void Visit(ReadOnlySpan<byte> buffer, nuint address, uint count, Visitor visit)
    {
        if (address == 0 || count == 0 || buffer.Length > MaximumSize) return;
        var items = MemoryMarshal.Cast<byte, Item>(buffer);
        if (count > items.Length) return;
        items = items[..(int)count];
        var firstName = (nuint)MemoryMarshal.AsBytes(items).Length;
        foreach (ref readonly var item in items)
        {
            if (!item.Data.Valid || item.Name < address) continue;
            var offset = item.Name - address;
            if (offset < firstName || offset >= (nuint)buffer.Length || (offset & 1) != 0) continue;
            var name = MemoryMarshal.Cast<byte, char>(buffer[(int)offset..]);
            // Engine and adapter names are short. Don't scan a corrupt tail for every item.
            var end = name[..Math.Min(name.Length, 2048)].IndexOf('\0');
            if (end > 0) visit(name[..end], item.Data.Value);
        }
    }
}
