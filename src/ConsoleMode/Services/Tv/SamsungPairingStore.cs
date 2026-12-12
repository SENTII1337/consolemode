namespace ConsoleMode.Services.Tv;

/// <summary>One attempt for a verified TV identity. Legacy address-based files can
/// help migrate a pairing, but a reused IP may belong to another TV. Never edit them.</summary>
internal sealed class SamsungPairingStore(string folder, IReadOnlyList<string> names,
    Func<string, string> protect, Func<string, string> unprotect)
{
    private readonly string _primary = Path.Combine(folder, names[0]);
    private string? _original;
    private bool _read;

    public static bool ValidToken(string? token) =>
        !string.IsNullOrWhiteSpace(token) && token.Length <= 4096 && !token.Any(char.IsControl);

    public string? Load(out bool migrate)
    {
        migrate = false;
        _original = ReadFile(_primary);
        _read = true;
        if (_original is not null)
        {
            // An empty marker means this TV rejected its last authorization.
            // Never silently import it again from an old address.
            if (_original.Length == 0) return null;
            var token = unprotect(_original);
            if (!ValidToken(token)) return null;
            migrate = _original == token;
            return token;
        }

        for (var i = 1; i < names.Count; i++)
        {
            var stored = ReadFile(Path.Combine(folder, names[i]));
            if (string.IsNullOrEmpty(stored)) continue;
            var token = unprotect(stored);
            if (!ValidToken(token)) continue;
            migrate = true;
            return token;
        }
        return null;
    }

    public bool Save(string token)
    {
        if (!ValidToken(token)) throw new InvalidDataException(LocalizationService.Get("TvSamsungPairRequired"));
        var encrypted = protect(token);
        if (string.IsNullOrEmpty(encrypted) || encrypted == token)
            throw new InvalidDataException(LocalizationService.Get("TvSamsungPairRequired"));
        return Write(encrypted);
    }

    public bool Reject() => Write("");

    private bool Write(string value)
    {
        if (!_read || ReadFile(_primary) != _original) return false;
        Directory.CreateDirectory(folder);
        AtomicFile.WriteText(_primary, value, overwrite: _original is not null);
        _original = value;
        return true;
    }

    private static string? ReadFile(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 65536) throw new InvalidDataException(LocalizationService.Get("TvSamsungPairRequired"));
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
}
