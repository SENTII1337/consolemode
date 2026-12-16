using ConsoleMode.Services;
using static ConsoleMode.Services.ControllerShortcuts;

namespace ConsoleMode.Tests;

public sealed class ControllerDiagnosticsTests
{
    [Theory]
    [InlineData(0, null)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(255, null)]
    public void Battery_type_does_not_invent_a_transport(byte type, bool? wireless) =>
        Assert.Equal(wireless, ControllerBattery.IsWireless(type));

    [Fact]
    public void Missing_battery_data_does_not_mean_wired()
    {
        Assert.Null(ControllerBattery.IsWireless(null));
        Assert.Null(ControllerBattery.FromXInput(ControllerBattery.XInputTypeWired, 3));
    }

    [Fact]
    public void Diagnostics_explain_collisions_and_invalid_saved_bindings_in_load_order()
    {
        ushort[] output = [Guide, Guide, Guide, Guide];
        var issues = Load([Guide, Guide | Y, Back | Start, A], output);
        Assert.Equal([Guide, (ushort)0, (ushort)(Back | Start), (ushort)0], output);
        Assert.Equal([new Issue(ShortcutSlot.Menu, ShortcutSlot.Home), new Issue(ShortcutSlot.TaskView, null)], issues);
    }

    [Fact]
    public void A_rejected_chord_does_not_displace_a_later_valid_shortcut()
    {
        var output = new ushort[Slots.Length];
        var issues = Load([Guide, Guide | Back | Y, Back | Y, 0], output);
        Assert.Equal(new Issue(ShortcutSlot.Menu, ShortcutSlot.Home), Assert.Single(issues));
        Assert.Equal(Back | Y, output[(int)ShortcutSlot.Exit]);
        Assert.Empty(Load([0, 0, 0, 0], output));
        Assert.All(output, mask => Assert.Equal(0, mask));
    }
}
