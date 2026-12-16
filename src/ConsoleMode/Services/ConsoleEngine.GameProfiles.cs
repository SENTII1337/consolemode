using ConsoleMode.Models;

namespace ConsoleMode.Services;

// Per-game profiles (issue #69): Steam or the verified program chosen in a custom tile.
// When a game with a profile starts, its resolution, HDR, FPS limit and audio output are applied;
// when it closes (or another game starts), the screen goes back to how it was when it started.
public sealed partial class ConsoleEngine
{
    private void ResetGameProfileState()
    {
        State.RunningGame = GameKey.None;
        State.GameBaseline = null;
        State.GameProfileApplied = false;
    }

    internal GameKey? ReadLiveGame() => GameKey.Resolve(State.RunningGame, SteamSession.RunningAppId(),
        _customWatch?.Profile(State.FullscreenMode == CustomApp.Mode && !State.CustomAppFollowChildren, _libraryProgram));

    private GameKey? TickGameProfile(CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(State.FocusMonitor) || State.RestoreInProgress) return null;
        var previous = State.RunningGame;
        var current = ReadLiveGame();
        var waiting = GameKey.HoldForRestart(previous, current, State.CustomAppGoneSince);
        if (History.Enabled) ObserveHistory(waiting ? null : current);
        if (waiting) return null;
        var change = GameProfiles.Change(previous, current);
        if (change == GameChange.None) return current;

        if (change is GameChange.Ended or GameChange.Switched) EndGame(previous);
        State.RunningGame = current ?? GameKey.None;
        if (change is GameChange.Started or GameChange.Switched) BeginGame(State.RunningGame, token);
        return current;
    }

    private void ObserveHistory(GameKey? game)
    {
        string? Name(GameKey id) => id.IsProgram ? Path.GetFileName(State.CustomAppWatchName)
            : Playback?.Game.AppId == id.SteamAppId ? Playback.Game.Name : SteamSession.GameName(id.SteamAppId);
        if (game is { SteamAppId: > 0 } && !SteamSession.ConfirmsGame(game.SteamAppId)) game = null;
        try
        {
            History.Observe(game, Environment.TickCount64, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Name, Rtss.TakeSample());
        }
        catch (Exception ex) { AppLog.Write($"evento=historico leitura={ex.GetType().Name}"); }
    }

    private void BeginGame(GameKey game, CancellationToken token)
    {
        var before = State.GameBaseline = ReadGameBaseline();
        State.GameProfileApplied = false;
        if (GameProfiles.Find(State.GameProfiles, game) is not { } profile || GameProfiles.IsEmpty(profile))
        {
            AppLog.Write("Perfil por jogo: jogo iniciado sem perfil");
            return;
        }
        var fields = GameProfiles.Track(before, profile);
        AppLog.Write("Perfil por jogo: aplicando o perfil salvo");
        State.GameProfileApplied = fields != ProfileFields.None;
        var video = fields & (ProfileFields.Mode | ProfileFields.Hdr);
        if (video != ProfileFields.None)
        {
            var decision = DisplayDecision.Failed;
            Try("confirmação de imagem", () => decision = PreviewDisplay(State.FocusMonitorId ?? State.FocusMonitor ?? "",
                fields.HasFlag(ProfileFields.Mode) ? profile.Mode : null,
                fields.HasFlag(ProfileFields.Hdr) ? profile.Hdr : null, token));
            if (decision != DisplayDecision.Accepted) before.Overrides &= ~video;
            else if (video.HasFlag(ProfileFields.Mode))
                Try("modo aplicado", () => before.AppliedMode = ReadDisplay(State.FocusMonitorId ?? "")?.Mode);
            if (decision is DisplayDecision.Reverted or DisplayDecision.Failed or DisplayDecision.Pending)
                DisplayResult?.Invoke(decision);
            if (token.IsCancellationRequested || State.ShouldExit) return;
        }
        if (fields.HasFlag(ProfileFields.Fps) && profile.FpsLimit is { } fps && fps != State.FpsLimit)
            ApplyFps(fps);
        if (fields.HasFlag(ProfileFields.Audio) && profile.AudioDeviceId is { } audio && audio != before.AudioDeviceId)
            Try("áudio", () =>
            {
                if (Audio.GetDevices().FirstOrDefault(d => d.FriendlyId == audio) is not { IsActive: true })
                    throw new InvalidOperationException("saída indisponível");
                SelectOutput(audio);
            });
    }

    private void EndGame(GameKey game)
    {
        if (State.GameProfileApplied && State.GameBaseline is { } before)
        {
            AppLog.Write(game.IsProgram
                ? "Perfil por jogo: aplicativo encerrado, voltando às configurações anteriores"
                : $"Perfil por jogo: jogo {game.SteamAppId} encerrado, voltando às configurações anteriores");
            DisplayReading? current = null;
            if ((before.Overrides & (ProfileFields.Mode | ProfileFields.Hdr)) != 0)
                Try("tela atual", () => current = ReadDisplay(State.FocusMonitorId ?? State.FocusMonitor ?? ""));
            var fields = GameProfiles.StillOwned(before, current, State.FpsLimit, State.AudioDeviceId);
            ApplyDisplay(fields, before.Mode, before.Hdr);
            if (fields.HasFlag(ProfileFields.Fps))
            {
                // A game may have been the first to touch RTSS. Its original global
                // limit can differ from both zero and the session's configured cap.
                if (!before.HadSessionLimit && State.RtssBackup is not null)
                    Try("FPS", () => Rtss.Restore(State));
                else if (before.HadSessionLimit && State.RtssBackup is not null
                    && (!State.RtssLimitApplied || before.FpsLimit != State.FpsLimit))
                    ApplyFps(before.FpsLimit);
            }
            if (fields.HasFlag(ProfileFields.Audio))
                Try("áudio", () =>
                {
                    var targets = before.AudioDefaults?.RestoreTargets(_journal?.SessionAudio,
                        Audio.Snapshot(includeAllRoles: true));
                    Audio.Restore(before.AudioDeviceId, targets);
                    State.AudioDeviceId = targets == before.AudioDefaults ? before.AudioDeviceId : Audio.GetDefaultId();
                    // Nulls are roles changed externally. Keep the previous owner
                    // there so the desktop restore will also leave them alone.
                    if (targets is not null && _journal?.SessionAudio is { } prior)
                        RememberSessionAudio(new(targets.Console ?? prior.Console, targets.Multimedia ?? prior.Multimedia,
                            targets.Communications ?? prior.Communications));
                });
        }
        State.GameBaseline = null;
        State.GameProfileApplied = false;
    }

    /// <summary>A profile saved mid-game also restores its fields when this game ends.
    /// Editing another game or deleting the profile does not erase the pending undo.</summary>
    internal void OnGameProfileSaved(List<GameProfile> profiles, GameKey? savedId = null)
    {
        State.GameProfiles = [.. profiles];
        if (savedId is not null && savedId != GameKey.None && savedId == State.RunningGame && State.GameBaseline is { } before
            && GameProfiles.Find(profiles, savedId) is { } profile)
        {
            GameProfiles.Track(before, profile);
            State.GameProfileApplied = before.Overrides != ProfileFields.None;
        }
    }

    private MonitorInfo? CurrentGameDisplay()
    {
        var id = State.FocusMonitorId ?? State.FocusMonitor ?? "";
        return GameScreenReadiness.Unique(Monitors.CurrentLayout(), id) is
            { IsActive: true, ActiveLayout: { Width: > 0, Height: > 0 } } screen ? screen : null;
    }

    /// <summary>The settings in effect now on the game screen. Missing HDR support
    /// or an unavailable display must not be recorded as an explicit HDR-off choice.</summary>
    public GameBaseline ReadGameBaseline()
    {
        var audio = Audio.Snapshot(includeAllRoles: true);
        var before = new GameBaseline
        {
            FpsLimit = State.FpsLimit,
            HadSessionLimit = State.RtssLimitApplied,
            AudioDeviceId = audio?.DefaultId,
            AudioDefaults = audio?.Defaults
        };
        Try("leitura da tela", () =>
        {
            var screen = CurrentGameDisplay();
            if (screen?.ActiveLayout is not { } mode) return;
            before.Mode = SavedDisplayMode.From(mode);
            before.Hdr = Video.ReadHdrSetting(screen.Name, screen.DevicePath);
        });
        return before;
    }

    private void ApplyDisplay(ProfileFields fields, SavedDisplayMode? mode, bool? hdr)
    {
        if (fields.HasFlag(ProfileFields.Mode) && mode is not null)
            Try("resolução", () =>
            {
                var screen = CurrentGameDisplay();
                if (screen is null) throw new InvalidOperationException("tela de jogo indisponível");
                if (!DesktopSnapshot.AlreadyApplied(screen, mode, requirePrimary: false))
                    screen = Monitors.ApplyFocusMode(screen.StableId, mode, expectedPath: screen.DevicePath);
                State.FocusMonitor = screen.Name;
                MonitorService.UpdateFocusRect(screen.Name, State);
            });

        if (fields.HasFlag(ProfileFields.Hdr) && hdr is { } on)
            Try("HDR", () =>
            {
                var screen = CurrentGameDisplay();
                if (screen is null || Video.ReadHdrSetting(screen.Name, screen.DevicePath) is not { } current)
                    throw new InvalidOperationException("HDR indisponível");
                if (current != on && !Video.SetHdr(screen.Name, on, State, screen.DevicePath))
                    throw new InvalidOperationException(screen.Name);
            });
    }

    private void ApplyFps(int fps) => Try("FPS", () =>
    {
        if (!Rtss.IsReady) return;
        var result = Rtss.SetLimit(fps, State, preserveExternal: true);
        if (!result.Success) throw new InvalidOperationException(result.Message);
    });

    private static void Try(string what, Action action)
    {
        try { action(); }
        catch (Exception ex) { AppLog.Write($"Perfil por jogo: {what}: {ex.Message}"); }
    }
}
