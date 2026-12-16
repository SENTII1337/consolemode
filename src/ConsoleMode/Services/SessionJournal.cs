using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>
/// What a console session changed, written to disk when it starts and deleted once the desk is restored (PRD D-22,
/// CORE-012). If the app dies in between, the file is still there on the next start, and the session is undone from
/// it. New sessions include the display layout alongside audio, desktop icons and the pointer.
/// Older sessions use the separate display backups. RTSS always keeps its own recovery file.
/// </summary>
public sealed class SessionJournal
{
    public DateTime StartedAt { get; set; }
    public string FullscreenMode { get; set; } = "";
    [System.Text.Json.Serialization.JsonInclude]
    internal SessionDisplays? Displays { get; set; }
    /// <summary>False during setup. Old journals have no marker and retain the original behavior.</summary>
    public bool? BigPictureLaunched { get; set; }

    // Save the intent before the first native call. On error the checkpoint
    // must continue to describe both possible outputs for each role.
    internal void ApplyAudioChoice(AudioDefaults requested, Func<AudioDefaults?> read,
        Action checkpoint, Action<AudioDefaults> apply)
    {
        if (BackupAudioDefaults is not { } backup)
            throw new InvalidOperationException("Saídas anteriores indisponíveis.");
        var targets = requested.RestrictTo(backup);
        if (targets is { Console: null, Multimedia: null, Communications: null }) return;
        var prior = SessionAudio ?? backup;
        if (PendingAudio != targets)
        {
            if (PendingAudio is { } previous)
                prior = prior.WithConfirmed(previous,
                    read() ?? throw new InvalidOperationException("Não foi possível verificar a troca anterior."));
            var original = (SessionAudio, PendingAudio);
            (SessionAudio, PendingAudio) = (prior, targets);
            try { checkpoint(); }
            catch
            {
                (SessionAudio, PendingAudio) = original;
                throw;
            }
        }
        apply(targets);
        SessionAudio = prior.WithConfirmed(targets, targets);
        PendingAudio = null;
    }

    public bool ShouldCloseSteamOnRecovery(bool automatic) =>
        automatic && RecoveryAttempts == 1 && FullscreenMode == "bigPicture" && BigPictureLaunched != false;
    /// <summary>The default audio output before the session.</summary>
    public string? BackupAudioId { get; set; }
    /// <summary>Native IDs saved before waking the TV. Older journals only have BackupAudioId.</summary>
    public AudioDefaults? BackupAudioDefaults { get; set; }
    /// <summary>Last confirmed selection and the roles still owned during rollback.
    /// Keep the original snapshot intact even if recovery is interrupted again.</summary>
    public AudioDefaults? SessionAudio { get; set; }
    /// <summary>Core Audio writes one role at a time. Both the previous and
    /// proposed outputs belong to the session if it dies between those writes.</summary>
    public AudioDefaults? PendingAudio { get; set; }
    public AudioDefaults? AudioRestoreTargets { get; set; }
    /// <summary>The desktop icons before the session; null when they aren't restored.</summary>
    public List<DesktopIcon>? DesktopIcons { get; set; }
    /// <summary>The session hid the desktop icons: an interrupted one still shows them again.</summary>
    public bool DesktopIconsHidden { get; set; }
    /// <summary>Where the pointer was before the session; null when it isn't parked.</summary>
    public int? PointerX { get; set; }
    public int? PointerY { get; set; }

    /// <summary>How many starts already tried to undo this session (a restore that leaves the screens wrong keeps the file).</summary>
    public int RecoveryAttempts { get; set; }

    /// <summary>Starts that try to undo an interrupted session before giving up on it.</summary>
    public const int MaxRecoveryAttempts = 2;

    public static bool ShouldRecover(SessionJournal journal) => journal.RecoveryAttempts < MaxRecoveryAttempts;

    [System.Text.Json.Serialization.JsonIgnore]
    public (int X, int Y)? PointerBefore => PointerX is { } x && PointerY is { } y ? (x, y) : null;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string Serialize(SessionJournal journal) => JsonSerializer.Serialize(journal, Options);

    /// <summary>The journal, or null when the text isn't one (a half-written file must not stop the app from opening).</summary>
    public static SessionJournal? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<SessionJournal>(json, Options); }
        catch (JsonException) { return null; }
    }

    public static SessionJournal? Read(string path) => File.Exists(path)
        ? Parse(RecoveryFile.ReadText(path, RecoveryFile.JournalBytes)) : null;

    /// <summary>
    /// Written next to it and flushed to the disk, then renamed over it, so the journal is never truncated in place:
    /// an app crash halfway through leaves the previous journal whole. On a power cut Windows doesn't promise the
    /// rename itself. A broken journal is kept for explicit archiving instead of being applied at startup.
    /// </summary>
    public static void Write(string path, SessionJournal journal) =>
        RecoveryFile.WriteText(path, Serialize(journal), RecoveryFile.JournalBytes);

    public static void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
