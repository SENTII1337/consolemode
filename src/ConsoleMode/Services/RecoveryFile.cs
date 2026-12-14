using System.Text;

namespace ConsoleMode.Services;

/// <summary>Read the checked file handle, not a second file at the same path.
/// A damaged journal must not exhaust memory before recovery can show the UI.</summary>
internal static class RecoveryFile
{
    internal const int StateBytes = 64 * 1024;
    internal const int LayoutBytes = 1024 * 1024;
    internal const int JournalBytes = 8 * 1024 * 1024;

    internal sealed class TooLargeException() : IOException("Arquivo de recuperação acima do limite.");

    public static string ReadText(string path, int maxBytes = StateBytes)
    {
        using var stream = File.OpenRead(path);
        return ReadText(stream, maxBytes);
    }

    public static string ReadText(FileStream stream, int maxBytes)
    {
        if (stream.Length > maxBytes) throw new TooLargeException();
        using var reader = new StreamReader(stream, leaveOpen: true);
        return reader.ReadToEnd();
    }

    public static void WriteText(string path, string content, int maxBytes = StateBytes, bool overwrite = true)
    {
        // Never create a backup that the next launch would refuse to open.
        if (Encoding.UTF8.GetByteCount(content) > maxBytes) throw new TooLargeException();
        AtomicFile.WriteText(path, content, overwrite: overwrite);
    }
}
