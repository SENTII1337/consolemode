using System.Runtime.InteropServices;
using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class UpdateSelectionTests
{
    private static object Release(string tag, bool preview = false, string? name = null) =>
        new { tag_name = tag, prerelease = preview, draft = false, name };

    private static UpdateInfo? Pick(string version, bool optIn, params object?[] items) =>
        UpdateService.SelectRelease(JsonSerializer.SerializeToElement(items), version, optIn, AppPackage.Installed, Architecture.X64);

    [Theory]
    [InlineData("v1.7.4-beta.2", false)]
    [InlineData("v1.7.4-rc.1", false)]
    [InlineData("v1.7.4", true)]
    public void Either_preview_indicator_requires_opt_in_and_marks_the_result(string tag, bool preview)
    {
        var candidate = Release(tag, preview);
        Assert.Null(Pick("1.7.3", false, candidate));
        Assert.True(Pick("1.7.3", true, candidate)!.IsPrerelease);
        Assert.Equal("1.7.3", Pick("1.7.2", false, candidate, Release("v1.7.3"))!.Version);
    }

    [Theory]
    [InlineData("v999999999999999999.0.0")]
    [InlineData("v1.999999999999999999.0")]
    [InlineData("v1.7.999999999999999999")]
    public void Oversized_components_cannot_interrupt_a_check(string tag)
    {
        Assert.Null(UpdateService.SemVer.TryFind(tag));
        Assert.Null(Pick("1.7.2", false, Release(tag, name: "Console Mode 2.0.0")));
        Assert.Equal("1.7.3", Pick("1.7.2", false, Release(tag), Release("v1.7.3"))!.Version);
    }

    [Theory]
    [InlineData("1.7.4", false)]
    [InlineData("1.7.4", true)]
    [InlineData("1.7.5-beta.1", false)]
    [InlineData("1.7.5-beta.1", true)]
    public void Stable_release_supersedes_its_beta_in_either_feed_order(string current, bool optIn)
    {
        var stable = Release("v1.7.5");
        var beta = Release("v1.7.5-beta.1", true);
        foreach (var feed in new[] { new[] { beta, stable }, new[] { stable, beta } })
        {
            var update = Pick(current, optIn, feed);
            Assert.NotNull(update);
            Assert.Equal("1.7.5", update.Version);
            Assert.False(update.IsPrerelease);
            Assert.Null(Pick("1.7.5", optIn, feed));
        }
    }

    [Fact]
    public void Stable_release_with_all_downloads_preserves_the_installed_package_type()
    {
        const string tag = "v1.7.4";
        const string setup = "ConsoleMode-Setup-x64.exe", portable = "ConsoleMode-Portable-x64.exe";
        var digest = "sha256:" + new string('b', 64);
        var assets = new[] { "ConsoleMode-Portable-x64.zip", "SHA256SUMS.txt", portable, setup }
            .Select(name => new { name, browser_download_url = $"https://github.com/{ReleaseAsset.AppRepository}/releases/download/{tag}/{name}", digest, size = 123 });
        var feed = JsonSerializer.SerializeToElement(new[] { new { tag_name = tag, draft = false, prerelease = false, assets } });
        foreach (var (kind, expected) in new[] { (AppPackage.Installed, setup), (AppPackage.Portable, portable),
                     (AppPackage.PortableFolder, (string?)null) })
        {
            var update = UpdateService.SelectRelease(feed, "1.7.3", false, kind, Architecture.X64);
            Assert.NotNull(update);
            Assert.Equal("1.7.4", update.Version);
            Assert.Equal(ReleaseAsset.AppPage(tag), update.PageUrl);
            Assert.Equal(expected, update.AssetName);
            Assert.Equal(expected is null ? null : digest, update.AssetDigest);
            Assert.Null(UpdateService.SelectRelease(feed, "1.7.4", false, kind, Architecture.X64));
        }
    }

    [Fact]
    public void Invalid_entries_and_metadata_do_not_hide_a_valid_update()
    {
        var result = Pick("1.7.2", false, null, 3, new { }, new { draft = false, tag_name = "v8.0.0" },
            new { draft = false, prerelease = "false", tag_name = "v7.0.0" },
            new { draft = false, prerelease = false, tag_name = 6, name = "6.0.0" },
            new { draft = true, prerelease = false, tag_name = "v5.0.0" },
            new { draft = false, prerelease = false, tag_name = "v1.7.3", name = new { }, body = 3 });
        Assert.Equal("1.7.3", result!.Version);
        Assert.Equal("v1.7.3", result.Name);
        Assert.Empty(result.Notes);
        Assert.Null(result.AssetUrl);
    }

    [Fact]
    public void A_bad_response_is_not_reported_as_up_to_date()
    {
        Assert.Throws<InvalidDataException>(() => UpdateService.SelectRelease(
            JsonSerializer.SerializeToElement(new { }), "1.7.2", false, AppPackage.Portable, Architecture.X64));
    }

    [Fact]
    public void Old_fork_builds_can_move_to_stable_but_never_to_an_unrelated_preview()
    {
        var update = Pick("1.7.2-samsung.11", false, Release("v2.0.0-alpha.1", true),
            Release("v1.8.0-beta.3", true), Release("v1.7.2-samsung.12", true), Release("v1.7.2"));
        Assert.Equal("1.7.2", update!.Version);
        Assert.False(update.IsPrerelease);
        Assert.Null(Pick("1.7.3", true, Release("v1.8.0-samsung.1", true)));
        Assert.Null(Pick("1.7.3", false, Release("v1.7.3"), Release("v1.7.2")));
    }

    [Fact]
    public void Legacy_title_fallback_keeps_preview_policy_and_numeric_order()
    {
        var legacy = Release("release", name: "Console Mode 1.8.1-beta.10");
        Assert.Null(Pick("1.7.3", false, legacy));
        Assert.Equal("1.8.1-beta.10", Pick("1.8.1-beta.9", false, legacy)!.Version);
        Assert.Equal("1.8.0", Pick("1.7.3", false, Release("app", name: "Console Mode 1.8"))!.Version);
    }

    [Fact]
    public void Portable_folder_keeps_the_release_page_without_swapping_just_the_executable()
    {
        const string page = "https://github.com/SENTII1337/consolemode/releases";
        var names = new[] { "ConsoleMode-Portable-x64.exe", "ConsoleMode-Setup-x64.exe", "ConsoleMode-Portable-x64.zip" };
        var release = new
        {
            tag_name = "v1.7.4", draft = false, prerelease = false,
            assets = names.Select(name => new
            {
                name, browser_download_url = page + "/download/v1.7.4/" + name,
                digest = "sha256:" + new string('b', 64), size = 12345
            })
        };
        UpdateInfo? Select(AppPackage package) => UpdateService.SelectRelease(
            JsonSerializer.SerializeToElement(new[] { release }), "1.7.3", false, package, Architecture.X64);
        Assert.Equal(names[0], Select(AppPackage.Portable)!.AssetName);
        Assert.Equal(names[1], Select(AppPackage.Installed)!.AssetName);
        var folder = Select(AppPackage.PortableFolder)!;
        Assert.Equal(page + "/tag/v1.7.4", folder.PageUrl);
        Assert.Equal("1.7.4", folder.Version);
        Assert.Null(folder.AssetName);
        Assert.Null(folder.AssetUrl);
        Assert.Null(folder.AssetDigest);
        Assert.Equal(0, folder.AssetSize);
    }

    [Fact]
    public void Newest_compatible_release_uses_the_fork_and_matching_digest()
    {
        const string file = "ConsoleMode-Setup-x64.exe";
        const string page = "https://github.com/SENTII1337/consolemode/releases";
        const string download = page + "/download/v1.7.3/" + file;
        var digest = "sha256:" + new string('b', 64);
        var release = new
        {
            tag_name = "v1.7.3", draft = false, prerelease = false,
            assets = new[] { new { name = file, browser_download_url = download, digest, size = 12345 } }
        };
        var selected = Pick("1.7.2", false, release, Release("v1.7.2"), Release("v1.8.0-beta.1", true));
        Assert.Equal(page + "/tag/v1.7.3", selected!.PageUrl);
        Assert.Equal(download, selected.AssetUrl);
        Assert.Equal(digest, selected.AssetDigest);
        Assert.Equal(12345, selected.AssetSize);
    }
}
