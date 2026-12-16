using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Pickers;

namespace ConsoleMode.ViewModels;

/// <summary>Reuse the six XAML containers. An immutable tile still identifies the exact
/// target of each command, so a delayed action cannot act on a different game.</summary>
public sealed partial class LibrarySlot : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Occupied))]
    private LibraryTile? _tile;
    public bool Occupied => Tile is not null;
}

public sealed partial class LibraryTile : ObservableObject
{
    internal LibraryGame Game { get; }
    public string Name => Game.Name;
    public string Source => LocalizationService.Get(Game.AppId > 0 ? "LibrarySteam"
        : Game.PlayniteId is not null ? "LibraryPlaynite" : "LaunchCustomApp");
    public string Star { get; }
    public string FavoriteLabel { get; }
    public bool CanEdit => Game.PlayniteId is null;
    public string EditLabel => LocalizationService.Get("ProfileEdit", Name);
    public IAsyncRelayCommand Edit { get; }
    public string RemoveLabel => LocalizationService.Get("LibraryRemove", Name);
    public bool CanRemove { get; }
    public IAsyncRelayCommand Play { get; }
    public IRelayCommand Favorite { get; }
    public IRelayCommand Remove { get; }
    [ObservableProperty] private BitmapImage? _art;

    internal LibraryTile(LibraryGame game, bool favorite, bool imported,
        Func<LibraryTile, Task> play, Action<LibraryTile> toggle, Action<LibraryTile> remove,
        Func<LibraryTile, Task> edit)
    {
        Game = game;
        Star = favorite ? "\uE735" : "\uE734";
        FavoriteLabel = LocalizationService.Get(favorite ? "LibraryUnfavorite" : "LibraryFavorite", Name);
        CanRemove = imported;
        Play = new AsyncRelayCommand(() => play(this));
        Edit = new AsyncRelayCommand(() => edit(this));
        Favorite = new RelayCommand(() => toggle(this));
        Remove = new RelayCommand(() => remove(this));
    }
}

public partial class MainViewModel
{
    private const int LibraryPageSize = 6;
    private List<LibraryGame> _installedGames = [];
    private LibraryGame[] _visibleGames = [];
    private IReadOnlyDictionary<string, long>? _recentGames;
    private int _libraryPage;
    private string? _steamRoot;
    private string? _libraryCustomName;
    private CancellationTokenSource? _scanning, _artwork;
    private readonly SemaphoreSlim _coverSlots = new(2);
    private readonly LibraryArtCache<BitmapImage> _covers = new(2 * LibraryPageSize);
    private LibrarySlot[]? _librarySlots;
    public LibrarySlot[] LibrarySlots => _librarySlots ??= Enumerable.Range(0, LibraryPageSize)
        .Select(index => new LibrarySlot { Tile = LibraryTiles.ElementAtOrDefault(index) }).ToArray();
    [ObservableProperty] private LibraryTile[] _libraryTiles = [];
    [ObservableProperty] private string _libraryQuery = "";
    [ObservableProperty] private string _libraryPageText = "";
    [ObservableProperty] private string _libraryLaunchText = "";
    [ObservableProperty] private bool _libraryLoading;
    [ObservableProperty] private bool _libraryEmpty;
    [ObservableProperty] private bool _libraryHasPrevious;
    [ObservableProperty] private bool _libraryHasNext;
    private bool _onlyFavorites;
    public string LibraryEmptyMessage => LocalizationService.Get(_onlyFavorites && string.IsNullOrWhiteSpace(LibraryQuery)
        ? "LibraryNoFavorites" : "LibraryEmptyText");
    public string StartPageText => PageTitle(_loadedConfig.Library.StartPage);
    private static string PageTitle(string page) => LocalizationService.Get(page switch
    {
        "library" => "LibraryTab", "favorites" => "LibraryOnlyFavorites", _ => "TabHome"
    });

    internal void SelectStartPage(bool nativeSession = false)
    {
        var attention = !nativeSession && (IsConsoleActive || IsStarting || IsRestoring || IsLoading
            || RestorePending || IsStatusOpen || _currentConfig.RequiresReview || !_loadedConfig.SetupWizardDone);
        var page = GameLibrary.StartPage(_loadedConfig.Library.StartPage, attention);
        if (page == "home") { ConsoleTabIndex = HomeTabIndex; return; }
        _onlyFavorites = page == "favorites";
        _libraryPage = 0;
        LibraryQuery = "";
        if (IsLibraryTab) FilterLibrary();
        else ConsoleTabIndex = LibraryTabIndex;
    }

    private void SaveStartPage(string page)
    {
        var prefs = GameLibrary.Normalize(_loadedConfig.Library);
        prefs.StartPage = GameLibrary.StartPage(page);
        if (SaveLibrary(prefs)) OnPropertyChanged(nameof(StartPageText));
    }
    public string LibraryFilter => LocalizationService.Get(_onlyFavorites ? "LibraryShowAll" : "LibraryOnlyFavorites");
    public string LibrarySort => LocalizationService.Get(_loadedConfig.Library.Sort switch
    {
        "recent" => "LibraryRecent", "favorites" => "LibraryFavoritesFirst", _ => "LibraryByName"
    });
    public bool CanLaunchLibraryGame => CanDiscoverSamsungTv && !IsLoading && !IsStarting && !IsRestoring && !IsUpdating &&
        (!IsConsoleActive || ConsoleMenuSession.CanLaunch(Engine.State) && !Engine.LibraryBusy);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task RefreshLibraryAsync()
    {
        if (!IsLibraryTab || IsLoading || !IsMainWindowActive) return;
        _scanning?.Cancel();
        using var scan = _scanning = new CancellationTokenSource();
        LibraryLoading = true;
        try
        {
            var history = _loadedConfig.Library.HistoryEnabled;
            var result = await Task.Run(() =>
            {
                var root = Path.GetDirectoryName(SteamSession.FindSteamExe(localOnly: true));
                Dictionary<string, long>? recent = null;
                if (history)
                {
                    try { recent = PlayRecord.Recent(Engine.History.Read()); }
                    catch (Exception ex) { AppLog.Write($"evento=historico leitura={ex.GetType().Name}"); }
                }
                return (root, recent, games: SteamLibrary.Read(root, scan.Token));
            }, scan.Token);
            if (scan.IsCancellationRequested || !IsLibraryTab) return;
            _covers.Clear();
            _steamRoot = result.root;
            _recentGames = result.recent;
            _installedGames = result.games;
            FilterLibrary(reset: false);
        }
        catch (OperationCanceledException) when (scan.IsCancellationRequested) { }
        catch (Exception ex)
        {
            AppLog.Write($"Biblioteca: falha na leitura ({ex.GetType().Name})");
            if (!scan.IsCancellationRequested)
            {
                _covers.Clear();
                _installedGames = [];
                FilterLibrary();
                SetStatus(LocalizationService.Get("LibraryReadFailed"), InfoBarSeverity.Warning);
            }
        }
        finally
        {
            if (_scanning == scan)
            {
                _scanning = null;
                LibraryLoading = false;
            }
        }
    }

    private void ReleaseLibrary()
    {
        _scanning?.Cancel();
        _artwork?.Cancel();
        _covers.Clear();
        _installedGames = [];
        _visibleGames = [];
        _recentGames = null;
        LibraryTiles = [];
    }

    partial void OnLibraryTilesChanged(LibraryTile[]? oldValue, LibraryTile[] newValue)
    {
        if (oldValue is not null)
            foreach (var tile in oldValue) tile.Art = null;
        if (_librarySlots is not null)
            for (var i = 0; i < _librarySlots.Length; i++)
                _librarySlots[i].Tile = newValue.ElementAtOrDefault(i);
    }

    partial void OnLibraryQueryChanged(string value) => FilterLibrary();

    private void FilterLibrary(bool reset = true)
    {
        if (!IsLibraryTab || !IsMainWindowActive) return;
        if (reset) _libraryPage = 0;
        var preferences = _loadedConfig.Library;
        var custom = _customApps.Select(app => LibraryGame.Custom(app, DetailsFor(app.Path).Name));
        var shortcuts = preferences.Shortcuts.Select(GameLibrary.Shortcut);
        _visibleGames = GameLibrary.View(_installedGames.Concat(shortcuts.OfType<LibraryGame>())
            .Concat(custom.OfType<LibraryGame>()), preferences, LibraryQuery, _onlyFavorites, _recentGames);
        OnPropertyChanged(nameof(LibrarySort));
        OnPropertyChanged(nameof(LibraryFilter));
        OnPropertyChanged(nameof(LibraryEmptyMessage));
        ShowLibraryPage();
    }

    private void ShowLibraryPage()
    {
        _artwork?.Cancel();
        var pages = Math.Max(1, (_visibleGames.Length + LibraryPageSize - 1) / LibraryPageSize);
        _libraryPage = Math.Clamp(_libraryPage, 0, pages - 1);
        LibraryHasNext = _libraryPage + 1 < pages;
        LibraryHasPrevious = _libraryPage > 0;
        LibraryEmpty = _visibleGames.Length == 0;
        LibraryPageText = LocalizationService.Get("LibraryPage", _libraryPage + 1, pages, _visibleGames.Length);
        var prefs = _loadedConfig.Library;
        var imported = prefs.Shortcuts.Select(GameLibrary.Shortcut).OfType<LibraryGame>().Select(g => g.Key).ToHashSet();
        LibraryTiles = _visibleGames.Skip(_libraryPage * LibraryPageSize).Take(LibraryPageSize)
            .Select(g => new LibraryTile(g, prefs.Favorites.Contains(g.Key), imported.Contains(g.Key),
                PlayLibraryGameAsync, ToggleFavorite, RemoveShortcut, EditLibraryProfileAsync)).ToArray();
        if (LibraryTiles.Length > 0 && IsMainWindowActive) _ = LoadCoversAsync(LibraryTiles);
    }

    private async Task LoadCoversAsync(LibraryTile[] page)
    {
        _artwork?.Cancel();
        using var load = _artwork = new CancellationTokenSource();
        var root = _steamRoot;
        try
        {
            await Task.WhenAll(page.Where(t => t.Game.AppId > 0 && t.Art is null).Select(async tile =>
            {
                if (_covers.TryGet(tile.Game.AppId, out var cached))
                {
                    tile.Art = cached;
                    return;
                }
                await _coverSlots.WaitAsync(load.Token);
                try
                {
                    var path = await Task.Run(() => SteamLibrary.Cover(root, tile.Game.AppId), load.Token);
                    if (load.IsCancellationRequested || !ReferenceEquals(page, LibraryTiles)) return;
                    if (path is null)
                    {
                        _covers.Remember(tile.Game.AppId, null);
                        return;
                    }
                    using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                        4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    if (file.Length is <= 0 or > SteamLibrary.MaxCoverBytes) return;
                    using var stream = file.AsRandomAccessStream();
                    var image = new BitmapImage { DecodePixelWidth = 320, DecodePixelHeight = 480 };
                    await image.SetSourceAsync(stream);
                    if (!load.IsCancellationRequested && ReferenceEquals(page, LibraryTiles))
                    {
                        _covers.Remember(tile.Game.AppId, image);
                        tile.Art = image;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The title and launcher stay usable if Steam replaces or removes a cover.
                    AppLog.Write($"Biblioteca: capa indisponível ({ex.GetType().Name})");
                }
                finally { _coverSlots.Release(); }
            }));
        }
        catch (OperationCanceledException) { }
        finally { if (_artwork == load) _artwork = null; }
    }

    [RelayCommand]
    private void LibraryStep(string step)
    {
        if (!IsLibraryTab) return;
        _libraryPage += step == "next" ? 1 : -1;
        ShowLibraryPage();
    }

    [RelayCommand]
    private void FilterFavorites()
    {
        _onlyFavorites = !_onlyFavorites;
        FilterLibrary();
    }

    [RelayCommand]
    private void CycleLibrarySort()
    {
        var prefs = GameLibrary.Normalize(_loadedConfig.Library);
        prefs.Sort = prefs.Sort switch { "name" => "recent", "recent" => "favorites", _ => "name" };
        if (SaveLibrary(prefs)) FilterLibrary();
    }

    private bool SaveLibrary(LibraryPreferences preferences)
    {
        var config = BuildConfig();
        config.Library = preferences;
        return TrySave(config);
    }

    private bool CurrentTile(LibraryTile tile) => IsLibraryTab && !IsLoading && !IsStarting && !IsRestoring
        && !LibraryLoading && LibraryTiles.Contains(tile);

    private void ToggleFavorite(LibraryTile tile)
    {
        if (!CurrentTile(tile)) return;
        var prefs = GameLibrary.Normalize(_loadedConfig.Library);
        if (!prefs.Favorites.Remove(tile.Game.Key))
        {
            if (prefs.Favorites.Count >= GameLibrary.MaxFavorites)
            {
                SetStatus(LocalizationService.Get("LibraryLimit"), InfoBarSeverity.Warning);
                return;
            }
            prefs.Favorites.Add(tile.Game.Key);
        }
        if (SaveLibrary(prefs)) FilterLibrary(reset: false);
    }

    private void RemoveShortcut(LibraryTile tile)
    {
        if (!CurrentTile(tile) || !tile.CanRemove) return;
        var prefs = GameLibrary.Normalize(_loadedConfig.Library);
        prefs.Shortcuts.RemoveAll(s => GameLibrary.Shortcut(s)?.Key == tile.Game.Key);
        if (tile.Game.Manifest is null) prefs.Favorites.Remove(tile.Game.Key);
        if (SaveLibrary(prefs)) FilterLibrary(reset: false);
    }

    [RelayCommand]
    private async Task AddLibraryGameAsync()
    {
        if (!CanRefresh || App.MainWindowInstance is not { } window) return;
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".exe");
            picker.FileTypeFilter.Add(".url");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
            if (await picker.PickSingleFileAsync() is not { } file || !CanRefresh || !IsLibraryTab) return;
            if (file.FileType.Equals(".exe", StringComparison.OrdinalIgnoreCase))
            {
                if (CustomApp.Validate(file.Path) != CustomApp.Problem.None) throw new InvalidDataException();
                if (!_customApps.Any(a => a.Path.Equals(file.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    var app = new CustomAppEntry { Id = CustomApp.NextId(_customApps.Select(a => a.Id)), Path = file.Path };
                    _customApps.Add(app);
                    if (!TrySave(BuildConfig())) { _customApps.Remove(app); return; }
                    RebuildLaunchOptions();
                }
            }
            else
            {
                if (!file.FileType.Equals(".url", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                var path = file.Path;
                var text = await Task.Run(() => SteamMetadata.ReadFile(path, 16384));
                if (!CanRefresh || !IsLibraryTab) return;
                var game = GameLibrary.Import(text, Path.GetFileNameWithoutExtension(file.Path));
                if (game?.LaunchUri is not { } uri) throw new InvalidDataException();
                var prefs = GameLibrary.Normalize(_loadedConfig.Library);
                if (!prefs.Shortcuts.Any(s => s.Target == uri))
                {
                    if (prefs.Shortcuts.Count >= GameLibrary.MaxShortcuts)
                    {
                        SetStatus(LocalizationService.Get("LibraryLimit"), InfoBarSeverity.Warning);
                        return;
                    }
                    prefs.Shortcuts.Add(new GameShortcut(game.Name, uri));
                    if (!SaveLibrary(prefs)) return;
                }
            }
            _onlyFavorites = false;
            LibraryQuery = "";
            FilterLibrary();
        }
        catch (Exception ex)
        {
            AppLog.Write($"Biblioteca: arquivo recusado ({ex.GetType().Name})");
            SetStatus(LocalizationService.Get("LibraryImportFailed"), InfoBarSeverity.Warning);
        }
    }

    private Task PlayLibraryGameAsync(LibraryTile tile) => _operations.StartAsync(async token =>
    {
        if (!CurrentTile(tile) || IsSetupWizardOpen || ActiveDialog is not null) return;
        if (!CanLaunchLibraryGame)
        {
            SetStatus(LocalizationService.Get("NativeMenuNotReady"), InfoBarSeverity.Warning);
            return;
        }
        var game = tile.Game;
        var custom = game.CustomId is { } id ? _customApps.FirstOrDefault(entry => entry.Id == id) : null;
        if (!await Task.Run(() => game.CustomId is null ? SteamLibrary.Installed(game)
            : custom is not null && LibraryGame.Custom(custom, game.Name)?.Key == game.Key
                && CustomApp.Validate(custom.Path) == CustomApp.Problem.None, token))
        {
            SetStatus(LocalizationService.Get("LibraryMissing"), InfoBarSeverity.Warning);
            await RefreshLibraryAsync();
            return;
        }
        if (!CurrentTile(tile)) return;
        if (!IsConsoleActive) await StartCoreAsync(true, token, forLibrary: true);
        token.ThrowIfCancellationRequested();
        if (!IsNativeConsoleMenu || !CanLaunchLibraryGame) return;
        IsStarting = true;
        StopLoop();
        try
        {
            var config = BuildConfig();
            await Task.Run(() => Engine.LaunchLibraryGame(game, config, token), token);
            _libraryCustomName = game.CustomId is null ? null : game.Name;
            LibraryLaunchText = LocalizationService.Get(game.PlayniteId is null ? "LibraryLaunching" : "LibrarySent", game.Name);
            if (game.PlayniteId is null) App.MainWindowInstance?.AppWindow.Hide();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            AppLog.Write($"Biblioteca: falha ao iniciar ({ex.GetType().Name})");
            SetStatus(LocalizationService.Get("LibraryLaunchFailed", game.Name), InfoBarSeverity.Error);
        }
        finally
        {
            IsStarting = false;
            if (Engine.State.IsActive && !token.IsCancellationRequested) StartLoop();
        }
    });

    private void UpdateLibraryPlayback(string? result)
    {
        if (result == "menu")
        {
            if (_libraryCustomName is { } finished) LibraryLaunchText = LocalizationService.Get("LibraryStopped", finished);
            _libraryCustomName = null;
            _ = ReopenConsoleMenuAsync();
        }
        else if (result == "library" && Engine.Playback is { } playback)
        {
            LibraryLaunchText = LocalizationService.Get(playback.Phase switch
            {
                GamePhase.Running => "LibraryRunning",
                GamePhase.Stopped => "LibraryStopped",
                _ => "LibraryUnconfirmed"
            }, playback.Game.Name);
            NotifyStartState();
            if (playback.Phase == GamePhase.Stopped) _ = ReopenConsoleMenuAsync(playback);
        }
        else if (_libraryCustomName is { } name && Engine.State.HasAppeared)
            LibraryLaunchText = LocalizationService.Get("LibraryRunning", name);
    }
}
