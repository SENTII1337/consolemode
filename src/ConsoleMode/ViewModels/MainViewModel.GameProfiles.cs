using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

/// <summary>A saved per-game profile, as the settings list shows it.</summary>
public sealed record GameProfileItem(int AppId, string Name, string Summary, string DeleteText);

// Per-game profiles (issue #69): saved from the session menu while a Steam game runs (its
// current resolution, HDR, FPS limit and audio), listed and deleted in the settings.
public partial class MainViewModel
{
    private List<GameProfile> _gameProfiles = [];

    public ObservableCollection<GameProfileItem> GameProfileItems { get; } = [];

    [ObservableProperty] private string _gameProfilesCountText = "";
    [ObservableProperty] private bool _hasGameProfiles;

    /// <summary>The session menu row: the running game and whether it has a profile.</summary>
    [ObservableProperty] private string _sessionProfileText = "";
    [ObservableProperty] private bool _isSessionGameRunning;
    private int _sessionGameId;
    private string _sessionGameName = "";

    private void LoadGameProfiles(IEnumerable<GameProfile>? profiles)
    {
        _gameProfiles = [.. profiles ?? []];
        RefreshGameProfileTexts();
    }

    private void RefreshGameProfileTexts()
    {
        GameProfileItems.Clear();
        foreach (var profile in _gameProfiles)
            GameProfileItems.Add(new GameProfileItem(profile.SteamAppId, profile.Name, GameProfileSummary(profile), LocalizationService.Get("GameProfileDelete")));
        HasGameProfiles = _gameProfiles.Count > 0;
        GameProfilesCountText = HasGameProfiles
            ? LocalizationService.Get("GameProfilesCount", _gameProfiles.Count)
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
        _sessionGameId = 0;
        _sessionGameName = "";
        RefreshSessionProfileText();
    }

    // Only the existing engine tick notifies the UI when a game or the audio output changes.
    private void RefreshChangedSession()
    {
        if (!IsCurrentMenu(_sessionMenu) || IsSessionMenuPreview) return;
        if (_sessionGameId != Engine.State.RunningGameId) ClearSessionGame();
        ResetMenuVolume();
        _ = LoadSessionValuesAsync();
    }

    /// <summary>Publish the ID and name together. Neither the old menu nor a late
    /// Steam metadata read may label a different game.</summary>
    private async Task LoadSessionGameAsync(int read)
    {
        var id = IsSessionMenuPreview ? 0 : Engine.State.RunningGameId;
        if (id == _sessionGameId) return;
        ClearSessionGame();
        if (id <= 0) return;
        var name = await Task.Run(() => SteamSession.GameName(id));
        if (_sessionRead != read || !IsCurrentMenu(_sessionMenu) || id != Engine.State.RunningGameId) return;
        _sessionGameId = id;
        _sessionGameName = name ?? LocalizationService.Get("SteamGameId", id);
        RefreshSessionProfileText();
    }

    private void RefreshSessionProfileText()
    {
        IsSessionGameRunning = _sessionGameId > 0;
        SessionProfileText = _sessionGameId <= 0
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
    private async Task PickSessionProfileAsync(string action, int id, string name)
    {
        var menu = _sessionMenu;
        if (id <= 0 || action is not ("save" or "remove")) return;
        var tracked = Engine.State.RunningGameId;
        if (action == "remove")
        {
            var valid = await Task.Run(() => GameProfiles.CanEdit(id, tracked, SteamSession.RunningAppId));
            if (!IsCurrentMenu(menu)) return;
            if (!valid) SessionNotice = LocalizationService.Get("SessionProfileChanged");
            else DeleteProfile(id);
            return;
        }

        var profile = await Task.Run(() => GameProfiles.Capture(id, tracked, SteamSession.RunningAppId, () =>
        {
            var now = Engine.ReadGameBaseline();
            if (now.Mode is null) throw new InvalidOperationException("Tela de jogo indisponível.");
            return new GameProfile
            {
                SteamAppId = id,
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
            AppLog.Write($"Perfil por jogo: perfil de {id} salvo");
    }

    private bool SaveGameProfiles(List<GameProfile> profiles, int savedId = 0)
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

    private void DeleteProfile(int id)
    {
        if (SaveGameProfiles(GameProfiles.Remove(_gameProfiles, id)))
            AppLog.Write($"Perfil por jogo: perfil de {id} apagado");
    }

    [RelayCommand]
    private Task RemoveGameProfileAsync(GameProfileItem? item) => _operations.RunAsync(() =>
    {
        if (item is not null && GameProfileItems.Any(row => ReferenceEquals(row, item))) DeleteProfile(item.AppId);
        return Task.CompletedTask;
    });
}
