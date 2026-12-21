using System.Diagnostics;

namespace ConsoleMode.Services;

internal sealed record LaunchRecipe(string Executable, string Arguments, string WorkingDirectory)
{
    internal static LaunchRecipe Create(string executable, string? arguments, string? workingDirectory)
    {
        var path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(executable.Trim().Trim('"')));
        var baseFolder = Path.GetDirectoryName(path)!;
        var selectedFolder = string.IsNullOrWhiteSpace(workingDirectory) ? baseFolder
            : Environment.ExpandEnvironmentVariables(workingDirectory.Trim().Trim('"'));
        var folder = Path.GetFullPath(Path.IsPathRooted(selectedFolder) ? selectedFolder : Path.Combine(baseFolder, selectedFolder));
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)
            || !Directory.Exists(folder) || arguments?.Contains('\0') == true || arguments?.Length > 8192)
            throw new InvalidDataException("Invalid game launch recipe.");
        return new(path, arguments ?? "", folder);
    }

    internal ProcessStartInfo StartInfo() => new()
    {
        FileName = Executable, Arguments = Arguments, WorkingDirectory = WorkingDirectory, UseShellExecute = true
    };
}
