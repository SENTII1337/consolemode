using System.Runtime.InteropServices;
using System.Text;
using ConsoleMode.Services;
using static ConsoleMode.Services.PerformanceCounterBuffer;

namespace ConsoleMode.Tests;

[Collection(nameof(AllocationMeasurements))]
public sealed class PerformanceCounterBufferTests
{
    private const nuint Address = 0x1000;
    private static readonly int ItemSize = Marshal.SizeOf<Item>();

    private static byte[] Sample(string name = "engine", uint status = 0, double value = 35.5)
    {
        var bytes = Encoding.Unicode.GetBytes(name + "\0");
        var data = new byte[ItemSize + bytes.Length];
        var item = new Item
        {
            Name = Address + (nuint)ItemSize,
            Data = new FormattedValue { Status = status, Value = value }
        };
        MemoryMarshal.Write(data, in item);
        bytes.CopyTo(data, ItemSize);
        return data;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Reads_valid_and_new_values_directly_from_the_returned_buffer(uint status)
    {
        var data = Sample("GPU ą 🎮", status);
        var calls = 0;
        Visit(data, Address, 1, (name, value) =>
        {
            Assert.True(name.SequenceEqual("GPU ą 🎮"));
            Assert.Equal(35.5, value);
            calls++;
        });
        Assert.Equal(1, calls);
    }

    [Fact]
    public void A_bad_item_does_not_hide_the_next_valid_counter()
    {
        var data = new byte[ItemSize * 2 + 4];
        var items = MemoryMarshal.Cast<byte, Item>(data);
        items[0] = new Item { Name = nuint.MaxValue };
        items[1] = new Item { Name = Address + (nuint)(2 * ItemSize), Data = new FormattedValue { Value = 10 } };
        data[ItemSize * 2] = (byte)'A';
        var calls = 0;
        Visit(data, Address, 2, (name, value) =>
        {
            Assert.Equal("A", name.ToString());
            Assert.Equal(10, value);
            calls++;
        });
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Ignores_missing_misaligned_external_and_overlapping_pointers()
    {
        var data = Sample();
        nuint[] addresses = [0, Address - 1, Address, Address + 4, Address + (nuint)ItemSize + 1,
            Address + (nuint)data.Length, nuint.MaxValue];
        foreach (var pointer in addresses)
        {
            MemoryMarshal.Cast<byte, Item>(data)[0].Name = pointer;
            Visit(data, Address, 1, (_, _) => Assert.Fail());
        }
    }

    [Fact]
    public void No_unbounded_reads_for_short_items_or_unterminated_names()
    {
        var data = Sample();
        for (var length = 0; length < data.Length; length++)
            Visit(data.AsSpan(0, length), Address, 1, (_, _) => Assert.Fail());
        Visit(data, Address, uint.MaxValue, (_, _) => Assert.Fail());
        Visit(data, 0, 1, (_, _) => Assert.Fail());
        Visit(data, Address, 0, (_, _) => Assert.Fail());
        Visit(Sample(""), Address, 1, (_, _) => Assert.Fail());
        Visit(Sample(new string('a', 8192)), Address, 1, (_, _) => Assert.Fail());
    }

    [Theory]
    [InlineData(2u, 25.0)]
    [InlineData(uint.MaxValue, 0)]
    [InlineData(0u, double.NaN)]
    [InlineData(1u, double.PositiveInfinity)]
    public void Invalid_counter_values_are_ignored(uint status, double value) =>
        Visit(Sample(status: status, value: value), Address, 1, (_, _) => Assert.Fail());

    [Fact]
    public void A_thousand_warmed_buffer_visits_do_not_allocate_name_strings()
    {
        var data = Sample();
        var sum = 0d;
        Visitor callback = (s, v) => sum += v;
        Visit(data, Address, 1, callback);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) Visit(data, Address, 1, callback);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1001 * 35.5, sum);
    }
}
