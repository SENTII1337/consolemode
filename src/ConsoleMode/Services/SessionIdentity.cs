using System.Globalization;

namespace ConsoleMode.Services;

internal static class SessionIdentity
{
    internal static string Suffix(string sid, int session)
    {
        if (session < 0 || !sid.StartsWith("S-1-", StringComparison.Ordinal)
            || sid.Length > 184 || sid.Any(c => c != '-' && c != 'S' && !char.IsAsciiDigit(c)))
            throw new ArgumentException("Invalid Windows session identity.");
        return sid + "." + session.ToString(CultureInfo.InvariantCulture);
    }

    internal static bool MayControl(int processSession, int consoleSession, bool unlocked) =>
        processSession >= 0 && consoleSession >= 0 && processSession == consoleSession && unlocked;

    // Dispose excluded and inaccessible processes immediately, retaining ownership of matches for Inspect.
    internal static T[] Filter<T>(T[] items, int session, Func<T, int> readSession) where T : IDisposable
    {
        var kept = new List<T>();
        foreach (var item in items)
        {
            bool keep;
            try { keep = readSession(item) == session; }
            catch { keep = false; }
            if (keep) kept.Add(item);
            else item.Dispose();
        }
        return kept.ToArray();
    }
}
