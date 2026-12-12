using ConsoleMode.Native;

namespace ConsoleMode.Tests;

public sealed class HidInventoryTests
{
    private static HidInfo Info(string path) => new(path, 1, 2, 1, 5, 64);

    [Fact]
    public void Sony_home_and_battery_queries_share_one_scan_and_do_not_reopen_existing_descriptors()
    {
        var scans = 0;
        var queries = 0;
        long now = 0;
        var inventory = new HidInventory(
            () => { scans++; return ["a", "B", "b", "c"]; },
            path => { queries++; return Info(path); }, () => now);
        for (; now < 60000; now += 3000)
        {
            var sony = inventory.Read();
            var other = inventory.Read();
            Assert.Same(sony, other);
            if (now % 30000 == 0) Assert.Same(sony, inventory.Read());
            Assert.Equal(3, sony.Count);
        }
        Assert.Equal(20, scans);
        Assert.Equal(3, queries);
        inventory.Read();
        Assert.Equal(6, queries);
    }

    [Fact]
    public void A_connection_event_bypasses_the_window_and_reloads_reused_paths()
    {
        var product = (ushort)1;
        var inventory = new HidInventory(() => ["pad"], path => Info(path) with { ProductId = product }, () => 0);
        var original = inventory.Read();
        product = 7;
        inventory.Invalidate();
        Assert.Equal(7, Assert.Single(inventory.Read()).ProductId);
        Assert.Equal(1, Assert.Single(original).ProductId);
    }

    [Fact]
    public void A_removed_device_is_evicted_even_without_a_notification()
    {
        var present = true;
        var queries = 0;
        long now = 0;
        var inventory = new HidInventory(() => present ? ["pad"] : [],
            path => { queries++; return Info(path); }, () => now);
        Assert.Single(inventory.Read());
        present = false;
        now += 3000;
        Assert.Empty(inventory.Read());
        present = true;
        now += 3000;
        Assert.Single(inventory.Read());
        Assert.Equal(2, queries);
    }

    [Fact]
    public void Failed_device_queries_are_retried_on_the_next_scan()
    {
        var now = 0L;
        var count = 0;
        var inventory = new HidInventory(() => ["pad"], path => ++count == 1 ? null : Info(path), () => now);
        Assert.Empty(inventory.Read());
        now = 1999;
        Assert.Empty(inventory.Read());
        now = 2000;
        Assert.Single(inventory.Read());
        Assert.Equal(2, count);
    }

    [Fact]
    public void Invalidation_during_enumeration_is_preserved_for_the_next_reader()
    {
        HidInventory? inventory = null;
        var queries = 0;
        inventory = new HidInventory(() => ["pad"], path =>
        {
            if (++queries == 1) inventory!.Invalidate();
            return Info(path);
        }, () => 0);
        var first = inventory.Read();
        Assert.NotSame(first, inventory.Read());
        Assert.Equal(2, queries);
    }

    [Fact]
    public async Task Concurrent_readers_do_not_duplicate_discovery()
    {
        var queries = 0;
        var inventory = new HidInventory(() => ["pad"], path => { Interlocked.Increment(ref queries); return Info(path); }, () => 0);
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(inventory.Read)));
        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Equal(1, queries);
    }

    [Fact]
    public void An_interrupted_scan_does_not_replace_a_complete_inventory_with_partial_results()
    {
        var fail = false;
        var inventory = new HidInventory(() => ["one", "two"], path =>
        {
            if (fail && path == "two") throw new IOException();
            return Info(path);
        }, () => 0);
        var original = inventory.Read();
        inventory.Invalidate();
        fail = true;
        Assert.Throws<IOException>(() => inventory.Read());
        fail = false;
        var next = inventory.Read();
        Assert.NotSame(original, next);
        Assert.Equal(2, next.Count);
        Assert.Equal(2, original.Count);
    }

    [Theory]
    [InlineData(1, 4, true)]
    [InlineData(1, 5, true)]
    [InlineData(1, 2, false)]
    [InlineData(1, 6, false)]
    [InlineData(2, 5, false)]
    public void Only_gamepads_and_joysticks_are_read_as_controllers(ushort page, ushort usage, bool expected) =>
        Assert.Equal(expected, (Info("pad") with { UsagePage = page, Usage = usage }).IsGameController);
}
