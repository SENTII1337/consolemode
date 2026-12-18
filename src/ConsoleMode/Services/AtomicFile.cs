using System.Text;

namespace ConsoleMode.Services;

/// <summary>Finish writing next to the destination before replacing it. Recovery files
/// are flushed to disk before proceeding with a system change.</summary>
internal static class AtomicFile
{
    public static void WriteText(string path, string text, bool flushToDisk = true,
        string? backupPath = null, bool overwrite = true) =>
        Write(path, stream => stream.Write(Encoding.UTF8.GetBytes(text)), flushToDisk, backupPath, overwrite);

    internal static void Write(string path, Action<Stream> write, bool flushToDisk = true,
        string? backupPath = null, bool overwrite = true, bool requireExisting = false)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var created = false;
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                write(stream);
                if (flushToDisk) stream.Flush(flushToDisk: true);
            }

            if (requireExisting || overwrite && backupPath is not null && File.Exists(path))
                File.Replace(temp, path, backupPath);
            else
                File.Move(temp, path, overwrite);
            created = false;
        }
        finally
        {
            if (created)
            {
                try { File.Delete(temp); }
                catch (IOException) { /* preserve the original error */ }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
