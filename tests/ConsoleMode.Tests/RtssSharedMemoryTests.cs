using System.Buffers.Binary;
using System.Text;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

[Collection(nameof(AllocationMeasurements))]
public sealed class RtssSharedMemoryTests
{
    private const int Start = 64, Size = 4608, Owner = 256, Extended = 512;

    private static byte[] Map(int version = 0x2000e, int size = Size, int count = 3)
    {
        var memory = new byte[Start + count * size];
        Set(memory, 0, 0x52545353);
        Set(memory, 4, version);
        Set(memory, 20, size);
        Set(memory, 24, Start);
        Set(memory, 28, count);
        return memory;
    }

    private static void Set(byte[] memory, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(memory.AsSpan(offset), value);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0x30000)]
    [InlineData(4, 0x10000)]
    [InlineData(20, 0)]
    [InlineData(20, 511)]
    [InlineData(20, 4607)]
    [InlineData(20, int.MaxValue)]
    [InlineData(24, 36)]
    [InlineData(24, Start + 1)]
    [InlineData(24, -1)]
    [InlineData(24, int.MaxValue)]
    [InlineData(28, -1)]
    [InlineData(28, 0)]
    [InlineData(28, int.MaxValue)]
    public void Invalid_layouts_reject_all_writes_and_polling(int field, int value)
    {
        var memory = Map();
        Set(memory, field, value);
        var before = memory.ToArray();
        Assert.False(RtssSharedMemory.Write(memory, "test"));
        Assert.False(RtssSharedMemory.Write(memory, null, out var busy));
        Assert.False(busy);
        Assert.Null(RtssSharedMemory.HideAfterburner(memory));
        Assert.Equal(before, memory);
    }

    [Fact]
    public void Short_views_and_partially_mapped_slots_are_rejected()
    {
        var map = Map();
        foreach (var length in new[] { 0, 1, 4, 32, 35, 36, 39, 40, Start, map.Length - 1 })
        {
            Assert.Null(RtssSharedMemory.HideAfterburner(map.AsSpan(0, length)));
            Assert.False(RtssSharedMemory.Write(map.AsSpan(0, length), "test"));
        }
    }

    [Fact]
    public void Claiming_a_slot_terminates_the_owner_and_leaves_other_clients_untouched()
    {
        var memory = Map();
        Set(memory, 36, 2);
        "ConsoleModeExtra"u8.CopyTo(memory.AsSpan(Start + Size + Owner));
        var others = memory.AsSpan(Start, 2 * Size).ToArray();
        var last = memory.AsSpan(Start + 2 * Size);
        last[Owner + RtssOverlay.Owner.Length] = 123;
        Assert.True(RtssSharedMemory.Write(memory, "85°C"));
        Assert.Equal(0, last[Owner + RtssOverlay.Owner.Length]);
        Assert.Equal("85°C", Encoding.Latin1.GetString(last.Slice(Extended, 4)));
        Assert.True(RtssSharedMemory.Write(memory, "1"));
        Assert.Equal(0, last[Extended + 1]);
        Assert.True(RtssSharedMemory.Write(memory, null));
        Assert.True(last.IndexOfAnyExcept((byte)0) < 0);
        Assert.Equal(others, memory.AsSpan(Start, 2 * Size).ToArray());
        Assert.Equal(3, memory[32]);
        Assert.Equal(2, memory[36]);
    }

    [Fact]
    public void A_busy_writer_never_changes_the_slot_or_releases_another_clients_lock()
    {
        var memory = Map();
        Assert.True(RtssSharedMemory.Write(memory, "running"));
        Set(memory, 36, 3);
        var original = memory.ToArray();
        Assert.False(RtssSharedMemory.Write(memory, "blocked"));
        Assert.Equal(original, memory);
        Assert.False(RtssSharedMemory.Write(memory, null, out var busy));
        Assert.True(busy);
        Assert.Equal(original, memory);
        Set(memory, 36, 2);
        Assert.True(RtssSharedMemory.Write(memory, "resumed"));
        Assert.True(RtssSharedMemory.Write(memory, null));
        Assert.Equal(2, memory[36]);
        Assert.Equal(3, memory[32]);
    }

    [Fact]
    public void The_existing_slot_wins_over_a_hole_and_a_full_map_does_not_take_slot_zero()
    {
        var memory = Map();
        "ConsoleMode"u8.CopyTo(memory.AsSpan(Start + 2 * Size + Owner));
        Assert.True(RtssSharedMemory.Write(memory, "ok"));
        Assert.Equal(0, memory[Start + Size + Owner]);
        Assert.Equal((byte)'o', memory[Start + 2 * Size + Extended]);
        Assert.False(RtssSharedMemory.Write(Map(count: 1), "no room"));
    }

    [Fact]
    public void Older_layouts_use_the_short_text_field_and_leave_room_for_the_terminator()
    {
        var memory = Map(0x20000, 512, 2);
        Assert.True(RtssSharedMemory.Write(memory, new string('A', 5000)));
        Assert.Equal((byte)'A', memory[Start + 512 + 254]);
        Assert.Equal(0, memory[Start + 512 + 255]);
        "MSIAfterburner"u8.CopyTo(memory.AsSpan(Start + Owner));
        memory[Start] = 4;
        Assert.Equal(4, RtssSharedMemory.HideAfterburner(memory));
        Assert.Equal(0, memory[Start]);
        Assert.Equal((byte)'A', memory[Start + 512]);
    }

    [Fact]
    public void Polling_respects_the_lock_and_the_exact_owner_including_the_extended_text()
    {
        var memory = Map(0x20014, Size + 262144 + 1, 1);
        memory[Start] = memory[Start + Extended] = memory[^1] = 9;
        "MSIAfterburner2"u8.CopyTo(memory.AsSpan(Start + Owner));
        Assert.Equal(100, RtssSharedMemory.HideAfterburner(memory));
        Assert.Equal(9, memory[Start]);
        memory[Start + Owner + "MSIAfterburner".Length] = 0;
        Set(memory, 36, 1);
        Assert.Equal(4, RtssSharedMemory.HideAfterburner(memory));
        Assert.Equal(9, memory[Start]);
        Assert.Equal(1, memory[36]);
        Set(memory, 36, 0);
        Assert.Equal(4, RtssSharedMemory.HideAfterburner(memory));
        Assert.Equal(0, memory[Start]);
        Assert.Equal(0, memory[Start + Extended]);
        Assert.Equal(0, memory[^1]);
        Assert.Equal(4, RtssSharedMemory.HideAfterburner(memory));
        Assert.Equal(1, memory[32]);
    }

    [Fact]
    public void Warmed_polling_does_not_allocate_per_check()
    {
        var memory = Map();
        "MSIAfterburner"u8.CopyTo(memory.AsSpan(Start + Owner));
        for (var i = 0; i < 1000; i++) RtssSharedMemory.HideAfterburner(memory);
        var start = GC.GetAllocatedBytesForCurrentThread();
        var total = 0;
        for (var i = 0; i < 10000; i++) total += RtssSharedMemory.HideAfterburner(memory) ?? 0;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.Equal(40000, total);
        Assert.Equal(0, allocated);
    }
}
