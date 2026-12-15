using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ConsoleMode.Services;

/// <summary>RTSSSharedMemoryV2 OSD fields from RTSSSharedMemory.h. Check the mapped
/// length before using any offset, including in the background Afterburner monitor.</summary>
internal static class RtssSharedMemory
{
    private const uint Signature = 0x52545353;
    private const int Frame = 32, Busy = 36;
    private const int OwnerOffset = 256, ExtendedOffset = 512, ExtendedLength = 4096;
    private const int Extended2Offset = ExtendedOffset + ExtendedLength + 262144;
    private static readonly byte[] Owner = Encoding.ASCII.GetBytes(RtssOverlay.Owner);
    private static ReadOnlySpan<byte> Afterburner => "MSIAfterburner"u8;

    private readonly record struct Layout(int Offset, int Size, int Count, bool Extended, bool Extended2, bool Lockable)
    {
        public Span<byte> Slot(Span<byte> memory, int index) => memory.Slice(Offset + index * Size, Size);
    }

    private static bool TryLayout(ReadOnlySpan<byte> memory, out Layout layout)
    {
        layout = default;
        if (memory.Length < Busy || BinaryPrimitives.ReadUInt32LittleEndian(memory) != Signature) return false;
        var version = BinaryPrimitives.ReadUInt32LittleEndian(memory[4..]);
        if (version >> 16 != 2) return false;

        var size = BinaryPrimitives.ReadInt32LittleEndian(memory[20..]);
        var offset = BinaryPrimitives.ReadInt32LittleEndian(memory[24..]);
        var count = BinaryPrimitives.ReadInt32LittleEndian(memory[28..]);
        var extended = version >= 0x00020007;
        var lockable = version >= 0x0002000e;
        if (offset < (lockable ? Busy + sizeof(int) : Busy) || offset > memory.Length ||
            size < (extended ? ExtendedOffset + ExtendedLength : ExtendedOffset) ||
            count <= 0 || count > (memory.Length - offset) / size) return false;
        layout = new(offset, size, count, extended, version >= 0x00020014 && size > Extended2Offset, lockable);
        return true;
    }

    private static bool IsOwner(ReadOnlySpan<byte> entry, ReadOnlySpan<byte> owner) =>
        entry[OwnerOffset + owner.Length] == 0 && entry.Slice(OwnerOffset, owner.Length).SequenceEqual(owner);

    private static bool TryEnter(Span<byte> memory) =>
        (Interlocked.Or(ref MemoryMarshal.AsRef<int>(memory[Busy..]), 1) & 1) == 0;

    private static void Leave(Span<byte> memory) =>
        Interlocked.And(ref MemoryMarshal.AsRef<int>(memory[Busy..]), ~1);

    private static void Updated(Span<byte> memory) =>
        Interlocked.Increment(ref MemoryMarshal.AsRef<int>(memory[Frame..]));

    // Sleep(1) may take a full Windows timer tick. Bound elapsed time instead of
    // counting wakeups. A regular sample can be retried, cleanup gets a longer chance.
    private static bool Enter(Span<byte> memory, bool cleanup)
    {
        if (TryEnter(memory)) return true;
        var budget = TimeSpan.FromMilliseconds(cleanup ? 200 : 16);
        var started = Stopwatch.GetTimestamp();
        do
        {
            Thread.Sleep(1);
            if (TryEnter(memory)) return true;
        } while (Stopwatch.GetElapsedTime(started) < budget);
        return false;
    }

    /// <summary>Null releases our slots. Slot 0 always belongs to the primary client.</summary>
    public static bool Write(Span<byte> memory, string? text) => Write(memory, text, out _);

    internal static bool Write(Span<byte> memory, string? text, out bool busy)
    {
        busy = false;
        if (!TryLayout(memory, out var layout)) return false;
        if (layout.Lockable && !Enter(memory, text is null))
        {
            busy = true;
            return false;
        }
        try
        {
            // RTSS may have reinitialized its slots while another client held the lock.
            if (layout.Lockable && (!TryLayout(memory, out var current) || current != layout)) return false;
            var free = -1;
            for (var i = 1; i < layout.Count; i++)
            {
                var slot = layout.Slot(memory, i);
                if (!IsOwner(slot, Owner))
                {
                    if (free < 0 && slot[OwnerOffset] == 0) free = i;
                    continue;
                }
                if (text is null)
                {
                    slot.Clear();
                    Updated(memory);
                    continue;
                }
                free = i;
                break;
            }
            if (text is null) return true;
            if (free < 0) return false;

            var entry = layout.Slot(memory, free);
            Owner.CopyTo(entry[OwnerOffset..]);
            entry[OwnerOffset + Owner.Length] = 0;
            var target = layout.Extended ? entry.Slice(ExtendedOffset, ExtendedLength) : entry[..OwnerOffset];
            target.Clear();
            Encoding.Latin1.GetBytes(text.AsSpan(0, Math.Min(text.Length, target.Length - 1)), target);
            Updated(memory);
            return true;
        }
        finally
        {
            if (layout.Lockable) Leave(memory);
        }
    }

    /// <summary>Only poll rapidly while Afterburner owns the slot. Null means RTSS
    /// closed or the layout is incompatible. The caller should stop polling.</summary>
    public static int? HideAfterburner(Span<byte> memory)
    {
        if (!TryLayout(memory, out var layout)) return null;
        var slot = layout.Slot(memory, 0);
        if (!IsOwner(slot, Afterburner)) return 100;
        if (slot[0] == 0 && (!layout.Extended || slot[ExtendedOffset] == 0)
            && (!layout.Extended2 || slot[Extended2Offset] == 0)) return 4;
        if (layout.Lockable && !TryEnter(memory)) return 4;
        try
        {
            if (!IsOwner(slot, Afterburner)) return 100;
            slot[0] = 0;
            if (layout.Extended) slot[ExtendedOffset] = 0;
            if (layout.Extended2) slot[Extended2Offset] = 0;
            Updated(memory);
            return 4;
        }
        finally
        {
            if (layout.Lockable) Leave(memory);
        }
    }
}
