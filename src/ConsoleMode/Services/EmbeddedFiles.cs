using System.Security.Cryptography;

namespace ConsoleMode.Services;

internal static class EmbeddedFiles
{
    private static Stream? Resource(string name) => typeof(EmbeddedFiles).Assembly.GetManifestResourceStream(name);

    private static readonly string CliHash = ReadCliHash();
    private static string ReadCliHash()
    {
        using var resource = Resource("ConsoleMode.Tools.rtss-cli.sha256");
        if (resource is null) return "";
        using var reader = new StreamReader(resource);
        return reader.ReadToEnd().Trim();
    }

    internal static string ResolveRtssCli(string toolsDir, string exeDir)
    {
        var path = Path.Combine(toolsDir, "rtss-cli.exe");
        try
        {
            using var resource = Resource("ConsoleMode.Tools.rtss-cli.exe");
            if (EnsureTool(path, resource, CliHash)) return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            AppLog.Write($"RTSS: falha ao extrair o auxiliar ({ex.GetType().Name})");
        }

        // Development builds can supply the same verified binary beside the executable.
        // If neither copy works, keep the default path so a later repair is detected.
        var beside = Path.Combine(exeDir, "rtss-cli.exe");
        return IsVerifiedCli(beside) ? beside : path;
    }

    internal static bool EnsureTool(string path, Stream? resource, string expected)
    {
        using (var file = OpenVerified(path, expected))
            if (file is not null) return true;
        if (resource is null) return false;
        resource.Position = 0;
        if (!Matches(resource, expected)) return false;
        resource.Position = 0;
        Extract(path, resource);
        return true;
    }

    private static bool Matches(Stream stream, string expected) =>
        stream.Length is > 0 and <= 1024 * 1024
        && string.Equals(Convert.ToHexString(SHA256.HashData(stream)), expected, StringComparison.OrdinalIgnoreCase);

    public static bool IsVerifiedCli(string path)
    {
        using var file = OpenVerified(path, CliHash);
        return file is not null;
    }

    // Keep the handle open while the command runs. On Windows FileShare.Read
    // prevents another writer from swapping out the checked file before launch.
    internal static FileStream? OpenVerified(string path, string expected)
    {
        if (!File.Exists(path)) return null;
        FileStream? file = null;
        try
        {
            file = File.OpenRead(path);
            if (Matches(file, expected)) return file;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            AppLog.Write($"RTSS: falha ao verificar o auxiliar ({ex.GetType().Name})");
        }
        file?.Dispose();
        return null;
    }

    internal static string RunCli(string path, string[] arguments)
    {
        using var file = OpenVerified(path, CliHash);
        if (file is null) throw new InvalidDataException(LocalizationService.Get("RtssNoCli"));
        return ProcessRunner.RunCapture(path, arguments);
    }

    internal static string? ExtractIcon(string path)
    {
        try
        {
            using var resource = Resource("ConsoleMode.Assets.icon.ico");
            if (resource is null) return null;
            if (File.Exists(path))
            {
                using var file = File.OpenRead(path);
                if (file.Length == resource.Length && SHA256.HashData(file).AsSpan().SequenceEqual(SHA256.HashData(resource)))
                    return path;
                resource.Position = 0;
            }
            Extract(path, resource);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            AppLog.Write($"Ícone: falha ao extrair ({ex.GetType().Name})");
            return null;
        }
    }

    private static void Extract(string path, Stream resource)
    {
        if (Path.GetDirectoryName(path) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        // Keep the previous copy for inspection, including any locally supplied file.
        AtomicFile.Write(path, resource.CopyTo, backupPath: path + ".bak-" + Guid.NewGuid().ToString("N"));
    }
}
