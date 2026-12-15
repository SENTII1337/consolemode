using ConsoleMode.Services;

namespace ConsoleMode.Tests;

public sealed class AppPackagingTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Installer_marker_has_priority_over_the_portable_folder(bool installed, bool hasDll)
    {
        var folder = Directory.CreateTempSubdirectory("ConsoleMode-package-");
        try
        {
            if (installed) File.WriteAllText(Path.Combine(folder.FullName, "ConsoleMode.installed"), "");
            if (hasDll) File.WriteAllText(Path.Combine(folder.FullName, "ConsoleMode.dll"), "");
            var actual = AppPackaging.Detect(folder.FullName);
            Assert.Equal(installed ? AppPackage.Installed : hasDll ? AppPackage.PortableFolder : AppPackage.Portable, actual);
        }
        finally { folder.Delete(recursive: true); }
    }
}
