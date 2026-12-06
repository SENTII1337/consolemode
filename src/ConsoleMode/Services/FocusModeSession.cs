using System.Text;
using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>Portable profile/ownership rules; the Windows shell adapter is injected at the edge.</summary>
public interface IFocusModeProfile
{
    string ReadProfile();
    void SetProfile(string profile);
}

public static class FocusModeProfiles
{
    public const string Unrestricted = "Microsoft.QuietHoursProfile.Unrestricted";
    public const string PriorityOnly = "Microsoft.QuietHoursProfile.PriorityOnly";
    public const string AlarmsOnly = "Microsoft.QuietHoursProfile.AlarmsOnly";

    public static bool IsKnown(string? profile) => profile is Unrestricted or PriorityOnly or AlarmsOnly;
}

/// <summary>
/// Saves the previous selected profile before suppressing notifications. Restore only replaces our
/// applied profile: an intervening user-selected mode is preserved. Its separate journal survives
/// a failed display restore or a crash after the normal display journal has been removed.
/// </summary>
public sealed class FocusModeSession(string journalPath, IFocusModeProfile profiles)
{
    private readonly object _gate = new();
    private readonly string _journalPath = Path.GetFullPath(journalPath);
    private bool _active;
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    public bool HasBackup { get { lock (_gate) return File.Exists(_journalPath); } }

    public void Prepare()
    {
        lock (_gate)
        {
            if (_active) return;
            if (File.Exists(_journalPath)) RestoreCore();
            var original = ReadKnownProfile();
            if (original == FocusModeProfiles.AlarmsOnly)
            {
                _active = true;
                return;
            }
            var backup = new ProfileBackup { OriginalProfile = original };
            WriteBackup(backup);
            try
            {
                profiles.SetProfile(backup.AppliedProfile);
                if (ReadKnownProfile() != backup.AppliedProfile) throw new InvalidOperationException("FocusModeUnavailable");
                _active = true;
            }
            catch
            {
                // A failed shell call can still have changed the setting. Best-effort rollback
                // keeps the journal whenever its completion cannot be confirmed.
                try { RestoreCore(); } catch { }
                throw;
            }
        }
    }

    public void Restore()
    {
        lock (_gate)
        {
            _active = false;
            RestoreCore();
        }
    }

    private void RestoreCore()
    {
        if (!File.Exists(_journalPath)) return;
        var backup = ReadBackup();
        var current = ReadKnownProfile();
        if (current == backup.AppliedProfile)
        {
            profiles.SetProfile(backup.OriginalProfile);
            if (ReadKnownProfile() != backup.OriginalProfile) throw new InvalidOperationException("FocusModeRestoreFailed");
        }
        // The user selected a different mode, or a failed write never changed the original.
        // Either case releases ownership without changing that selection.
        File.Delete(_journalPath);
    }

    private string ReadKnownProfile()
    {
        var current = profiles.ReadProfile();
        if (!FocusModeProfiles.IsKnown(current)) throw new InvalidOperationException("FocusModeUnavailable");
        return current;
    }

    private ProfileBackup ReadBackup()
    {
        var backup = JsonSerializer.Deserialize<ProfileBackup>(File.ReadAllText(_journalPath), Options);
        if (backup is null || backup.Version != 1 || backup.Owner != "ConsoleMode.FocusMode"
            || !FocusModeProfiles.IsKnown(backup.OriginalProfile)
            || backup.OriginalProfile == FocusModeProfiles.AlarmsOnly
            || backup.AppliedProfile != FocusModeProfiles.AlarmsOnly)
            throw new InvalidDataException("FocusModeRestoreFailed");
        return backup;
    }

    private void WriteBackup(ProfileBackup backup)
    {
        var temporary = _journalPath + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(backup, Options));
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, _journalPath, overwrite: false);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private sealed class ProfileBackup
    {
        public int Version { get; set; } = 1;
        public string Owner { get; set; } = "ConsoleMode.FocusMode";
        public string OriginalProfile { get; set; } = "";
        public string AppliedProfile { get; set; } = FocusModeProfiles.AlarmsOnly;
    }
}
