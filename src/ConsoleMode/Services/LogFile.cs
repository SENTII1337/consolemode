using System.Text;

namespace ConsoleMode.Services;

/// <summary>AppLog serializes writers. A reader may briefly prevent replacement on Windows.</summary>
internal static class LogFile
{
    internal const int MaxBytes = 500 * 1024;
    internal const int KeepBytes = 128 * 1024;
    internal const int KeepLines = 1000;
    internal const int MaxLineLength = 8192;

    public static void Append(string path, string line)
    {
        // Sanitize before truncation, so a cut through a quoted token or key
        // cannot turn the rest of the value into ordinary diagnostic text.
        line = DiagnosticsReport.Redact(line);
        if (line.Length > MaxLineLength)
        {
            var end = MaxLineLength - 1;
            if (char.IsHighSurrogate(line[end - 1])) end--;
            line = line[..end] + "…";
        }

        long size;
        using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read | FileShare.Delete))
        {
            stream.Write(Encoding.UTF8.GetBytes(line + Environment.NewLine));
            size = stream.Position;
        }
        if (size <= MaxBytes) return;

        // Finish reading before replacing the file. A deferred ReadLines sequence would
        // open the file only after WriteAllLines had already truncated it.
        var tail = ReadTail(path, KeepLines, KeepBytes);
        // A crash can also leave a very long unterminated entry before the new one.
        if (tail.Length == 0) tail = line + Environment.NewLine;
        // The message is already durable enough for a log. Some file systems reject
        // replacement even with a shared reader. Keep the original and retry on the next append.
        try { AtomicFile.WriteText(path, tail, flushToDisk: false); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Read at most the trailing byte window and one boundary byte.
    /// Drop any partial first line before decoding UTF-8.</summary>
    internal static string ReadTail(string path, int maxLines, int maxBytes)
    {
        if (maxLines <= 0 || maxBytes <= 0) return "";
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var length = stream.Length;
        var count = (int)Math.Min(length, maxBytes);
        if (count == 0) return "";
        stream.Position = length - count;
        var partial = stream.Position > 0;
        if (partial)
        {
            stream.Position--;
            partial = stream.ReadByte() != '\n';
        }
        var bytes = new byte[count];
        stream.ReadExactly(bytes);
        var start = 0;
        if (partial)
        {
            start = Array.IndexOf(bytes, (byte)'\n') + 1;
            if (start == 0) return "";
        }
        var lines = 0;
        for (var i = count - 2; i >= start; i--)
        {
            if (bytes[i] != '\n' && (bytes[i] != '\r' || bytes[i + 1] == '\n')) continue;
            if (++lines < maxLines) continue;
            start = i + 1;
            break;
        }
        return Encoding.UTF8.GetString(bytes, start, count - start).TrimStart('\uFEFF');
    }

    public static List<string> RecentLines(string path, int maxLines)
    {
        if (!File.Exists(path)) return [];
        using var reader = new StringReader(ReadTail(path, maxLines, 64 * 1024));
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        return lines;
    }
}
