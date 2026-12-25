using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class LaunchArtTests
{
    [Theory]
    [InlineData("bigPicture")]
    [InlineData("playnite")]
    [InlineData("xboxMode")]
    [InlineData("customApp")]
    public void Every_launcher_has_its_own_tile(string mode)
    {
        var art = LaunchArt.For(mode);
        Assert.NotEqual(LaunchArt.Neutral, art);
        Assert.False(string.IsNullOrEmpty(art.Glyph));
        Assert.Equal(0xFFu, art.From >> 24); // opaque, so the art behind doesn't show through the tile
        Assert.Equal(0xFFu, art.To >> 24);
    }

    [Fact]
    public void Launchers_look_different_from_each_other()
    {
        var tiles = new[] { "bigPicture", "playnite", "xboxMode", "customApp" }.Select(LaunchArt.For).ToList();
        Assert.Equal(tiles.Count, tiles.Select(t => t.From).Distinct().Count());
    }

    [Theory]
    [InlineData("bigPicture")]
    [InlineData("playnite")]
    [InlineData("xboxMode")]
    [InlineData("customApp:1")]
    [InlineData(null)]
    public void Every_landscape_is_a_file_of_the_app(string? mode) =>
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Home", LaunchArt.For(mode).Scene + ".jpg")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("somethingNew")]
    public void Unknown_modes_get_the_neutral_tile(string? mode) => Assert.Equal(LaunchArt.Neutral, LaunchArt.For(mode));
}
