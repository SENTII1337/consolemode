using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

/// <summary>A saved per-game profile, as the settings list shows it.</summary>
public sealed record GameProfileItem(string Name, string Summary, string DeleteText)
{
    internal GameKey Key { get; init; } = GameKey.None;
    internal string Value => Key.PickerValue;
}

// Per-game profiles (issue #69): saved from the session menu while a game runs (its
// current resolution, HDR, FPS limit and audio), listed and deleted in the settings.
public partial class MainViewModel
{
    private List<GameProfile> _gameProfiles = [];

    public ObservableCollection<GameProfileItem> GameProfileItems { get; } = [];

    [ObservableProperty] private string _gameProfilesCountText = "";
    [ObservableProperty] private bool _hasGameProfiles;

    /// <summary>The session menu row: the running game and whether it has a profile.</summary>
    [ObservableProperty] private string _sessionProfileText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowMenuProfile))] private bool _isSessionGameRunning;
    private GameKey _sessionGameId = GameKey.None;
    private string _sessionGameName = "";

    private void LoadGameProfiles(IEnumerable<GameProfile>? profiles)
    {
        _gameProfiles = [.. profiles ?? []];
        RefreshGameProfileTexts();
    }

    private void RefreshGameProfileTexts()
    {
        GameProfileItems.Clear();
        var duplicateNames = _gameProfiles.GroupBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .Where(group => group.Skip(1).Any()).Select(group => group.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        foreach (var profile in _gameProfiles)
        {
            var key = GameKey.From(profile);
            if (key == GameKey.None) continue;
            var summary = GameProfileSummary(profile);
            var label = duplicateNames.Contains(profile.Name)
                ? LocalizationService.Get("GameProfileWithSettings", profile.Name, summary) : profile.Name;
            GameProfileItems.Add(new GameProfileItem(label, summary,
                LocalizationService.Get("GameProfileDelete")) { Key = key });
        }
        HasGameProfiles = GameProfileItems.Count > 0;
        GameProfilesCountText = HasGameProfiles
            ? LocalizationService.Get("GameProfilesCount", GameProfileItems.Count)
            : LocalizationService.Get("GameProfilesEmpty");
        RefreshSessionProfileText();
    }

    private static string GameProfileSummary(GameProfile profile) => GameProfiles.Summary(profile,
        LocalizationService.Get("GameProfileHdrOn"), LocalizationService.Get("GameProfileHdrOff"),
        LocalizationService.Get("FpsNoLimit"), LocalizationService.Get("GameProfileNothing"));

    private void ClearSessionGame()
    {
        if (IsSessionPickerOpen && _sessionPickerKey == "profile")
        {
            IsSessionPickerOpen = false;
            SessionNotice = LocalizationService.Get("SessionProfileChanged");
        }
        _sessionGameId = GameKey.None;
        _sessionGameName = "";
        RefreshSessionProfileText();
    }

    // Only the existing engine tick notifies the UI when a game or the audio output changes.
    private void RefreshChangedSession()
    {
        if (!IsCurrentMenu(_sessionMenu) || IsSessionMenuPreview) return;
        if (_sessionGameId != Engine.State.RunningGame) ClearSessionGame();
        ResetMenuVolume();
        _ = LoadSessionValuesAsync();
    }

    /// <summary>Publish the ID and name together. Neither the old menu nor a late
    /// Steam metadata read may label a different game.</summary>
    private async Task LoadSessionGameAsync(int read)
    {
        var id = IsSessionMenuPreview ? GameKey.None : Engine.State.RunningGame;
        if (id == _sessionGameId) return;
        ClearSessionGame();
        if (id == GameKey.None) return;
        var name = id.IsProgram
            ? LocalizationService.Get("ProgramGameId", Engine.State.CustomAppWatchName)
            : await Task.Run(() => SteamSession.GameName(id.SteamAppId));
        if (_sessionRead != read || !IsCurrentMenu(_sessionMenu) || id != Engine.State.RunningGame) return;
        _sessionGameId = id;
        _sessionGameName = name ?? LocalizationService.Get("SteamGameId", id.SteamAppId);
        RefreshSessionProfileText();
    }

    private void RefreshSessionProfileText()
    {
        IsSessionGameRunning = _sessionGameId != GameKey.None;
        SessionProfileText = !IsSessionGameRunning
            ? LocalizationService.Get("GameProfileNoGame")
            : LocalizationService.Get(GameProfiles.Find(_gameProfiles, _sessionGameId) is null ? "GameProfileNone" : "GameProfileActive", _sessionGameName);
    }

    private IEnumerable<(string Text, string Value, bool Selected)> SessionProfileOptions()
    {
        yield return (LocalizationService.Get("GameProfileSave", _sessionGameName), "save", false);
        if (GameProfiles.Find(_gameProfiles, _sessionGameId) is not null)
            yield return (LocalizationService.Get("GameProfileRemove", _sessionGameName), "remove", false);
    }

    /// <summary>Runs under the session operation lock, including the final disk write.</summary>
    private async Task PickSessionProfileAsync(string action, GameKey id, string name)
    {
        var menu = _sessionMenu;
        if (id == GameKey.None || action is not ("save" or "remove")) return;
        var tracked = Engine.State.RunningGame;
        if (action == "remove")
        {
            var valid = await Task.Run(() => GameProfiles.CanEdit(id, tracked, Engine.ReadLiveGame));
            if (!IsCurrentMenu(menu)) return;
            if (!valid) SessionNotice = LocalizationService.Get("SessionProfileChanged");
            else DeleteProfile(id);
            return;
        }

        var profile = await Task.Run(() => GameProfiles.Capture(id, tracked, Engine.ReadLiveGame, () =>
        {
            var now = Engine.ReadGameBaseline();
            if (now.Mode is null) throw new InvalidOperationException("Tela de jogo indisponível.");
            return new GameProfile
            {
                SteamAppId = id.SteamAppId,
                ExecutableId = id.ExecutableId,
                Name = name,
                Mode = now.Mode,
                Hdr = now.Hdr,
                FpsLimit = Engine.Rtss.IsReady ? now.FpsLimit : null,
                AudioDeviceId = now.AudioDeviceId,
                AudioDeviceName = Engine.Audio.GetDevices().FirstOrDefault(d => d.FriendlyId == now.AudioDeviceId)?.Name
            };
        }));
        if (!IsCurrentMenu(menu)) return;
        if (profile is null)
        {
            SessionNotice = LocalizationService.Get("SessionProfileChanged");
            return;
        }
        if (SaveGameProfiles(GameProfiles.Upsert(_gameProfiles, profile), id))
            AppLog.Write("Perfil por jogo: perfil salvo");
    }

    private bool SaveGameProfiles(List<GameProfile> profiles, GameKey? savedId = null)
    {
        if (_applying || IsLoading)
        {
            if (IsCurrentMenu(_sessionMenu)) SessionNotice = LocalizationService.Get("SessionProfileSaveFailed");
            return false;
        }
        var config = BuildConfig();
        config.GameProfiles = profiles;
        if (!TrySave(config))
        {
            if (IsCurrentMenu(_sessionMenu)) SessionNotice = LocalizationService.Get("SessionProfileSaveFailed");
            return false;
        }

        _gameProfiles = profiles;
        if (Engine.State.IsActive) Engine.OnGameProfileSaved(profiles, savedId);
        RefreshGameProfileTexts();
        return true;
    }

    private void DeleteProfile(GameKey id)
    {
        if (SaveGameProfiles(GameProfiles.Remove(_gameProfiles, id)))
            AppLog.Write("Perfil por jogo: perfil apagado");
    }

    [RelayCommand]
    private Task RemoveGameProfileAsync(GameProfileItem? item) => _operations.RunAsync(() =>
    {
        if (item is not null && GameProfileItems.Any(row => ReferenceEquals(row, item))) DeleteProfile(item.Key);
        return Task.CompletedTask;
    });
}
