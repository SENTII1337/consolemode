using ConsoleMode.Services.Tv;

namespace ConsoleMode.Tests;

public sealed class HdmiEdidTests
{
    private static byte[] Edid(int address)
    {
        var data = new byte[256];
        new byte[] { 0, 255, 255, 255, 255, 255, 255, 0 }.CopyTo(data, 0);
        data[126] = 1;
        new byte[] { 2, 3, 10, 0, 0x65, 3, 12, 0, (byte)(address >> 8), (byte)address }.CopyTo(data, 128);
        Checksum(data);
        return data;
    }

    private static void Checksum(byte[] data)
    {
        for (var start = 0; start + 128 <= data.Length; start += 128)
            data[start + 127] = unchecked((byte)-data.Skip(start).Take(127).Sum(b => b));
    }

    [Theory]
    [InlineData(0x1000, 1)]
    [InlineData(0x2000, 2)]
    [InlineData(0x3000, 3)]
    [InlineData(0x4000, 4)]
    public void Direct_connection_identifies_the_tv_port(int address, int port) =>
        Assert.Equal(port, HdmiEdid.DetectInput(Edid(address)));

    [Theory]
    [InlineData(0x0000)]
    [InlineData(0xffff)]
    [InlineData(0x5000)]
    [InlineData(0x3100)]
    [InlineData(0x3010)]
    public void Invalid_or_repeater_addresses_are_not_guessed(int address) =>
        Assert.Null(HdmiEdid.DetectInput(Edid(address)));

    [Fact]
    public void Truncated_bad_checksum_and_absent_vsdb_return_unknown()
    {
        var data = Edid(0x3000);
        Assert.Null(HdmiEdid.DetectInput(data[..200]));
        data[140] ^= 1;
        Assert.Null(HdmiEdid.DetectInput(data));
        data[133] = 4; // another vendor
        Checksum(data);
        Assert.Null(HdmiEdid.DetectInput(data));
        Assert.Null(HdmiEdid.DetectInput(null));
    }

    [Fact]
    public void Out_of_bounds_data_block_is_rejected()
    {
        var data = Edid(0x3000);
        data[132] = 0x7f;
        Checksum(data);
        Assert.Null(HdmiEdid.DetectInput(data));
    }

    [Fact]
    public void Conflicting_addresses_are_not_guessed()
    {
        var data = Edid(0x3000);
        data[130] = 16;
        new byte[] { 0x65, 3, 12, 0, 0x20, 0 }.CopyTo(data, 138);
        Checksum(data);
        Assert.Null(HdmiEdid.DetectInput(data));
    }

    [Fact]
    public void Finds_cta_after_another_extension()
    {
        var first = Edid(0x4000);
        var data = new byte[384];
        first.AsSpan(0, 128).CopyTo(data);
        data[126] = 2;
        data[128] = 0x70;
        first.AsSpan(128).CopyTo(data.AsSpan(256));
        Checksum(data);
        Assert.Equal(4, HdmiEdid.DetectInput(data));
    }
}
