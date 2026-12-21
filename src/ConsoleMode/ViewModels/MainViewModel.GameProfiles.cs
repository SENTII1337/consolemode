using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

// A settings edit changes future launches. It never replaces a running game's undo data.
public partial class MainViewModel
{
    private List<GameProfile> _gameProfiles = [];
    private readonly List<PickerItem> _profileRows = [];

    [ObservableProperty] private string _gameProfilesCountText = "";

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
        _profileRows.Clear();
        var choices = GameProfiles.SettingsChoices(_gameProfiles,
            id => LocalizationService.Get("SteamGameId", id), LocalizationService.Get("GameProfileRow"));
        foreach (var choice in choices)
        {
            var label = LocalizationService.Get("GameProfileWithSettings", choice.DisplayName, GameProfileSummary(choice.Saved));
            _profileRows.Add(new PickerItem(label, choice.Key.PickerValue, false) { ProfileChoice = choice });
        }
        GameProfilesCountText = _profileRows.Count > 0
            ? LocalizationService.Get("GameProfilesCount", _profileRows.Count)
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

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenGameProfilesAsync() => RunGameSettingsAsync(ShowGameProfilesAsync);

    private async Task ShowGameProfilesAsync()
    {
        if (!CanOpenPicker("profiles")) return;
        if (_profileRows.Count == 0)
        {
            if (App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
            await ShowDialogAsync(new ContentDialog
            {
                XamlRoot = root,
                RequestedTheme = ElementTheme.Dark,
                Title = LocalizationService.Get("GameProfilesEmpty"),
                Content = LocalizationService.Get("GameProfilesDescription"),
                CloseButtonText = LocalizationService.Get("Back")
            });
            return;
        }
        _pickerKey = "profiles";
        PickerTitle = LocalizationService.Get("GameProfilesPickerTitle");
        PickerOptions.Clear();
        foreach (var row in _profileRows) PickerOptions.Add(row);
        IsPickerOpen = true;
    }

    private async Task EditGameProfileAsync(PickerItem item)
    {
        if (item.ProfileChoice is not { } choice || App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
        var (id, saved, displayName) = choice;
        var displayId = RequestedMenuDisplayId;
        var profiles = _gameProfiles;
        bool Current() => GameSettingsAvailable && displayId == RequestedMenuDisplayId && profiles == _gameProfiles
            && _profileRows.Any(row => ReferenceEquals(row, item)) && ReferenceEquals(saved, GameProfiles.Find(profiles, id));
        if (!Current()) return;
        try
        {
            var (modes, current, hdr, outputs) = await Task.Run(() =>
            {
                SavedDisplayMode[] options = [];
                LayoutEntry? actual = null;
                var available = false;
                try
                {
                    options = GameDisplayMode.ReadOptions(displayId, Engine.Monitors.CurrentLayout,
                        DxgiDisplayModes.Supported, out actual);
                    var monitor = actual is not null ? GameScreenReadiness.Unique(Engine.Monitors.CurrentLayout(), displayId) : null;
                    available = monitor is { IsActive: true } && Engine.Video.ReadHdrSetting(monitor.Name, monitor.DevicePath).HasValue;
                }
                catch (Exception ex)
                {
                    // A disappearing display must not block editing the other settings or deleting a profile.
                    AppLog.Write($"Perfil por jogo: tela indisponível ({ex.GetType().Name})");
                }
                return (options, actual, available, Engine.Audio.GetDevices(forceRefresh: true));
            });
            if (!Current()) return;
            var inherited = !IsConsoleActive && FocusRow?.SelectedMode is { Width: > 0, Height: > 0 } selected
                ? (selected.Width, selected.Height) : (current?.Width ?? 0, current?.Height ?? 0);
            var caps = FpsLimits.Profile(Engine.Rtss.IsReady, ReadFpsLimit(), saved.FpsLimit);
            var editor = new GameProfileDialog(choice, modes, inherited, hdr, caps, outputs) { XamlRoot = root };
            var answer = await ShowDialogAsync(editor);
            if (answer == ContentDialogResult.None || !Current()) return;
            var profile = answer == ContentDialogResult.Primary ? editor.Profile() : null;
            if (profile is null)
            {
                var confirm = new ContentDialog
                {
                    XamlRoot = root,
                    RequestedTheme = ElementTheme.Dark,
                    Title = LocalizationService.Get("GameProfileDelete"),
                    Content = LocalizationService.Get("GameProfileDeleteConfirm", displayName),
                    PrimaryButtonText = LocalizationService.Get("GameProfileDelete"),
                    CloseButtonText = LocalizationService.Get("Cancel"),
                    DefaultButton = ContentDialogButton.Close
                };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary || !Current()) return;
            }
            var handled = false;
            await _operations.RunAsync(() =>
            {
                if (!Current()) return Task.CompletedTask;
                handled = true;
                var updated = profile is null ? GameProfiles.Remove(profiles, id) : GameProfiles.Upsert(profiles, profile);
                if (SaveGameProfiles(updated))
                    SetStatus(LocalizationService.Get(profile is null ? "ProfileResetDone" : "ProfileSaved", displayName),
                        InfoBarSeverity.Success);
                return Task.CompletedTask;
            });
            if (!handled && GameSettingsAvailable)
                SetStatus(LocalizationService.Get("SessionProfileChanged"), InfoBarSeverity.Warning);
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
        yield return (LocalizationService.Get("GameProfileRemove", _sessionGameName), "remove", false);
    }

    /// <summary>Runs under the session operation lock, including the final disk write.</summary>
    private async Task PickSessionProfileAsync(string action, GameKey id, string name)
    {
        var menu = _sessionMenu;
        if (id == GameKey.None || action is not ("save" or "remove" or "mode" or "hdr" or "audio" or "fps")) return;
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
}
