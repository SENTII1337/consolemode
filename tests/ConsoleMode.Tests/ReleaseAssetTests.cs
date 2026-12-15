using System.Runtime.InteropServices;
using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class ReleaseAssetTests
{
    private const string Tag = "v1.7.2-samsung.10";
    private const string Package = "ConsoleMode-Portable-x64.exe";
    private const string Prefix = "https://github.com/SENTII1337/consolemode/releases/download/";
    private const string Url = Prefix + Tag + "/" + Package;
    private static readonly string Digest = "sha256:" + new string('a', 64);

    private static JsonElement Release(string name = Package, string url = Url, string? digest = null,
        object? size = null, string tag = Tag) => JsonSerializer.SerializeToElement(new
    {
        tag_name = tag, assets = new[] { new { name, browser_download_url = url, digest = digest ?? Digest, size = size ?? 4000 } }
    });

    [Theory]
    [InlineData(true, Architecture.X64, "ConsoleMode-Setup-x64.exe")]
    [InlineData(false, Architecture.X64, Package)]
    [InlineData(false, Architecture.X86, "ConsoleMode-Portable-x86.exe")]
    [InlineData(true, Architecture.Arm64, "ConsoleMode-Setup-arm64.exe")]
    public void Only_the_exact_installation_type_and_architecture_match(bool installed, Architecture arch, string expected)
    {
        var url = Prefix + Tag + "/" + expected;
        var release = Release(expected, url);
        var kind = installed ? AppPackage.Installed : AppPackage.Portable;
        var other = installed ? AppPackage.Portable : AppPackage.Installed;
        var selected = ReleaseAsset.PickApp(release, kind, arch)!;
        Assert.Equal(expected, selected.Name);
        Assert.Equal(url, selected.Url);
        Assert.Equal(4000, selected.Size);
        Assert.Equal(Digest, selected.Digest);
        Assert.Null(ReleaseAsset.PickApp(release, other, arch));
        Assert.Null(ReleaseAsset.PickApp(release, AppPackage.PortableFolder, arch));
        Assert.Null(ReleaseAsset.PickApp(release, kind, Architecture.Arm));
    }

    [Theory]
    [InlineData("ConsoleMode-Portable-x64-old.exe")]
    [InlineData("ConsoleModeLegacy-Portable-x64.exe")]
    [InlineData("ConsoleMode-Portable/other.exe")]
    [InlineData("ConsoleMode-Portable-x64.exe ")]
    [InlineData("ConsoleMode-Portable-x64.zip")]
    public void A_prefix_match_is_insufficient(string name) =>
        Assert.Null(ReleaseAsset.PickApp(Release(name, Prefix + Tag + "/" + name), AppPackage.Portable, Architecture.X64));

    [Theory]
    [InlineData(Prefix + "v1/" + Package)]
    [InlineData(Prefix + Tag + "/different.exe")]
    [InlineData(Prefix + Tag + "/other/" + Package)]
    [InlineData(Prefix + Tag + "/%20" + Package)]
    [InlineData(Url + "?extra")]
    [InlineData(Url + "#fragment")]
    [InlineData("https://example.org/a.exe")]
    [InlineData("https://github.com/other/consolemode/releases/download/" + Tag + "/" + Package)]
    public void Release_identity_and_exact_download_must_agree(string url) =>
        Assert.Null(ReleaseAsset.PickApp(Release(url: url), AppPackage.Portable, Architecture.X64));

    [Fact]
    public void Bad_or_missing_metadata_is_a_manual_update_only()
    {
        Assert.Null(ReleaseAsset.PickApp(Release(digest: "sha256:abc"), AppPackage.Portable, Architecture.X64));
        Assert.Null(ReleaseAsset.PickApp(Release(size: "100"), AppPackage.Portable, Architecture.X64));
        Assert.Null(ReleaseAsset.PickApp(Release(size: -1), AppPackage.Portable, Architecture.X64));
        Assert.Null(ReleaseAsset.PickApp(Release(size: ReleaseAsset.MaxBytes + 1), AppPackage.Portable, Architecture.X64));
        Assert.Null(ReleaseAsset.PickApp(JsonSerializer.SerializeToElement(new { assets = "x" }), AppPackage.Portable, Architecture.X64));
        Assert.Null(ReleaseAsset.PickApp(JsonSerializer.SerializeToElement(new { assets = new[] { 1 } }), AppPackage.Portable, Architecture.X64));
    }

    [Fact]
    public void The_release_page_always_stays_in_the_app_repository()
    {
        Assert.Equal("https://github.com/SENTII1337/consolemode/releases/tag/" + Tag, ReleaseAsset.AppPage(Tag));
        Assert.Equal("https://github.com/SENTII1337/consolemode/releases", ReleaseAsset.AppPage("../other"));
    }

    [Fact]
    public void Companion_setups_never_accept_unrelated_names_or_versions()
    {
        const string joyName = "JoyChromium-1.0-win-x64.exe";
        var joy = Release(joyName, JoyChromium.DownloadPrefix + Tag + "/different.exe");
        var control = Release(ControlFsRelease.SetupAssetName, ControlFsRelease.DownloadPrefix + "v1/" + ControlFsRelease.SetupAssetName);
        Assert.Null(JoyChromium.PickSetup(JsonSerializer.SerializeToElement(new[] { joy }), false));
        Assert.Null(ControlFsRelease.Pick(JsonSerializer.SerializeToElement(new[] { control })));
        Assert.False(JoyChromium.IsTrustedUrl(JoyChromium.DownloadPrefix + "../" + joyName));
        Assert.False(ControlFsRelease.IsTrustedUrl(ControlFsRelease.DownloadPrefix + "v1/child/setup.exe"));
    }
}
