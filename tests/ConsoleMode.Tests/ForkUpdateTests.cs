using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public class ForkUpdateTests
{
    [Fact]
    public void App_updates_stay_on_the_Sentii_fork()
    {
        Assert.Equal("https://api.github.com/repos/SENTII1337/consolemode/releases?per_page=15", ReleaseAsset.AppFeed);
        Assert.Equal("https://github.com/SENTII1337/consolemode/releases/tag/v2", ReleaseAsset.AppPage("v2"));
        const string file = "ConsoleMode-Setup-x64.exe";
        Assert.True(ReleaseAsset.IsDownload("https://github.com/SENTII1337/consolemode/releases/download/v2/" + file,
            ReleaseAsset.AppRepository, file, "v2"));
        Assert.False(ReleaseAsset.IsDownload("https://github.com/lippdev/consolemode/releases/download/v2/" + file,
            ReleaseAsset.AppRepository, file, "v2"));
    }
}
