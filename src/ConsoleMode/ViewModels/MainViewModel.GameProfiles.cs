using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Views;
using Microsoft.UI.Xaml.Controls;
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
        LocalizationService.Get("FpsNoLimit"), LocalizationService.Get("GameProfileNothing"), LocalizationService.Get("CustomAppArgumentsCard"));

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

    private async Task EditLibraryProfileAsync(LibraryTile tile)
    {
        if (!CurrentTile(tile) || !tile.CanEdit || !CanLaunchLibraryGame || ActiveDialog is not null
            || IsSetupWizardOpen || App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
        var game = tile.Game;
        var id = GameKey.Steam(game.AppId);
        var directImage = true;
        if (game.CustomId is { } appId)
        {
            var app = _customApps.FirstOrDefault(entry => entry.Id == appId);
            if (app is null || LibraryGame.Custom(app, game.Name)?.Key != game.Key) return;
            id = GameKey.Program(CustomApp.CleanPath(app.Path));
            var watch = CustomApp.NormalizeProcessName(app.WatchProcess);
            directImage = watch.Length == 0 || watch.Equals(Path.GetFileNameWithoutExtension(app.Path),
                StringComparison.OrdinalIgnoreCase);
        }
        if (id == GameKey.None) return;
        var displayId = RequestedMenuDisplayId;
        var oldProfiles = _gameProfiles;
        try
        {
            var (modes, current, hdr, outputs) = await Task.Run(() =>
            {
                var options = GameDisplayMode.ReadOptions(displayId, Engine.Monitors.CurrentLayout,
                    NativeWindows.EnumerateDisplayModes, out var actual);
                var monitor = actual is not null ? GameScreenReadiness.Unique(Engine.Monitors.CurrentLayout(), displayId) : null;
                var available = monitor is { IsActive: true } && Engine.Video.ReadHdrSetting(monitor.Name, monitor.DevicePath).HasValue;
                return (options.Select(m => new SavedDisplayMode
                    { Width = m.Width, Height = m.Height, Frequency = m.Frequency }).ToArray(),
                    actual, available, Engine.Audio.GetDevices(forceRefresh: true));
            });
            if (!CurrentTile(tile) || !CanLaunchLibraryGame || displayId != RequestedMenuDisplayId
                || ActiveDialog is not null || _gameProfiles != oldProfiles) return;
            var inherited = !IsConsoleActive && FocusRow?.SelectedMode is { Width: > 0, Height: > 0 } selected
                ? (selected.Width, selected.Height) : (current?.Width ?? 0, current?.Height ?? 0);
            var editor = new GameProfileDialog(id, game.Name, GameProfiles.Find(oldProfiles, id), modes,
                inherited, hdr, IsRtssInstalled ? [0, .. FpsPresets] : [], outputs, directImage) { XamlRoot = root };
            if (await ShowDialogAsync(editor) != ContentDialogResult.Primary) return;
            var profile = editor.Profile();
            await _operations.RunAsync(() =>
            {
                if (_gameProfiles != oldProfiles || !CanLaunchLibraryGame || displayId != RequestedMenuDisplayId)
                    SetStatus(LocalizationService.Get("SessionProfileChanged"), InfoBarSeverity.Warning);
                else if (SaveGameProfiles(profile is null ? GameProfiles.Remove(oldProfiles, id)
                    : GameProfiles.Upsert(oldProfiles, profile)))
                    SetStatus(LocalizationService.Get(profile is null ? "ProfileResetDone" : "ProfileSaved", game.Name),
                        InfoBarSeverity.Success);
                return Task.CompletedTask;
            });
        }
        catch (Exception ex)
        {
            AppLog.Write($"Perfil por jogo: editor indisponível ({ex.GetType().Name})");
            SetStatus(LocalizationService.Get("SessionProfileSaveFailed"), InfoBarSeverity.Error);
        }
    }

    private IEnumerable<(string Text, string Value, bool Selected)> SessionProfileOptions()
    {
        yield return (LocalizationService.Get("GameProfileSave", _sessionGameName), "save", false);
        if (GameProfiles.Find(_gameProfiles, _sessionGameId) is not { } saved) yield break;
        string Default(string key) => $"{LocalizationService.Get(key)} · {LocalizationService.Get("ProfileInherit")}";
        if (saved.Mode is not null) yield return (Default("ResolutionRefreshCard"), "mode", false);
        if (saved.Hdr.HasValue) yield return (Default("HdrCard"), "hdr", false);
        if (saved.FpsLimit.HasValue) yield return (Default("FpsCard"), "fps", false);
        if (saved.AudioDeviceId is not null) yield return (Default("AudioOutputCard"), "audio", false);
        if (saved.LaunchArguments is not null) yield return (Default("CustomAppArgumentsCard"), "args", false);
        yield return (LocalizationService.Get("GameProfileRemove", _sessionGameName), "remove", false);
    }

    /// <summary>Runs under the session operation lock, including the final disk write.</summary>
    private async Task PickSessionProfileAsync(string action, GameKey id, string name)
    {
        var menu = _sessionMenu;
        if (id == GameKey.None || action is not ("save" or "remove" or "mode" or "hdr" or "audio" or "fps" or "args")) return;
        var tracked = Engine.State.RunningGame;
        if (action != "save")
        {
            var valid = await Task.Run(() => GameProfiles.CanEdit(id, tracked, Engine.ReadLiveGame));
            if (!IsCurrentMenu(menu)) return;
            if (!valid) SessionNotice = LocalizationService.Get("SessionProfileChanged");
            else if (action == "remove") DeleteProfile(id);
            else if (GameProfiles.Find(_gameProfiles, id) is { } saved)
            {
                var changed = GameLaunchOptions.Inherit(saved, action);
                if (changed is null) DeleteProfile(id);
                else SaveGameProfiles(GameProfiles.Upsert(_gameProfiles, changed));
            }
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
        profile.LaunchArguments = GameProfiles.Find(_gameProfiles, id)?.LaunchArguments;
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
