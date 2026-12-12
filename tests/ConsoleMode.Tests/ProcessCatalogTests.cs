using System.Diagnostics;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ProcessCatalogTests
{
    private sealed class Item(int id) : IDisposable
    {
        public int Id { get; } = id;
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    [Fact]
    public void Reading_only_the_first_match_disposes_the_entire_snapshot_once()
    {
        Item[] items = [new(1), new(2), new(3)];
        var first = ProcessCatalog.Inspect(items, processes => processes.First().Id);
        Assert.Equal(1, first);
        Assert.All(items, item => Assert.Equal(1, item.DisposeCount));
    }

    [Fact]
    public void A_read_error_still_releases_unvisited_items()
    {
        Item[] items = [new(1), new(2)];
        Assert.Throws<InvalidOperationException>(() =>
            ProcessCatalog.Inspect<Item, bool>(items, _ => throw new InvalidOperationException()));
        Assert.All(items, item => Assert.Equal(1, item.DisposeCount));
    }

    [Fact]
    public void Empty_queries_do_not_return_unrelated_processes()
    {
        Assert.False(ProcessCatalog.IsRunning(""));
        Assert.Empty(ProcessCatalog.Ids(" "));
        var result = ProcessCatalog.Windows("  ");
        Assert.False(result.Running);
        Assert.Empty(result.Handles);
    }

    [Fact]
    public void The_current_process_is_found_without_a_window_or_external_launcher()
    {
        using var current = Process.GetCurrentProcess();
        Assert.True(ProcessCatalog.IsRunning(current.ProcessName));
        Assert.Contains(current.Id, ProcessCatalog.Ids(current.ProcessName));
    }
}
