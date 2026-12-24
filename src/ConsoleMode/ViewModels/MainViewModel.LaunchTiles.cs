using System.Buffers;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using ConsoleMode.Native;
using ConsoleMode.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ConsoleMode.ViewModels;

/// <summary>One launcher in the console Home row (Steam, Playnite, Xbox, custom app).</summary>
public sealed partial class LaunchTile : ObservableObject
{
    public required ComboOption Option { get; init; }
    /// <summary>The "+" tile after the launchers: A on it adds a custom app; the focus on it picks nothing.</summary>
    public bool IsAdd { get; init; }
    public bool IsLauncher => !IsAdd;
    public string Text => Option.Text;
    internal void UpdateName(string name)
    {
        if (name == Option.Text) return;
        Option.Text = name;
        OnPropertyChanged(nameof(Text));
    }
    public string Glyph { get; init; } = "";
    public Brush Background { get; init; } = null!;
    /// <summary>The landscape on the tile; the gradient above shows until it is read, and on "+".</summary>
    [ObservableProperty] private ImageSource? _scene;
    /// <summary>The launcher's own logo (Steam's, Playnite's, the Xbox app's, the custom app's); until then, or without it, the glyph.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasLogo), nameof(ShowGlyph))] private ImageSource? _logo;
    public bool HasLogo => Logo is not null;
    /// <summary>The app whose logo this tile is waiting for (exe path or Store app id).</summary>
    public string? LogoKey { get; init; }
    internal int DrawnAt { get; set; }
    public bool ShowGlyph => Logo is null;
    [ObservableProperty] private bool _isSelected;
}

// The console Home is a row of launchers: the focus only shows a launcher's name and landscape
// (see ConsoleHomeView); A or a click plays.
public partial class MainViewModel
{
    public ObservableCollection<LaunchTile> LaunchTiles { get; } = [];

    /// <summary>The tile with the focus, "+" included; null while the focus is elsewhere.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShownTile))] private LaunchTile? _pointedTile;
    /// <summary>What Home shows large: the tile in focus, else the launcher used last.</summary>
    public LaunchTile? ShownTile => PointedTile ?? LaunchTiles.FirstOrDefault(t => t.IsSelected);

    /// <summary>The line under the launcher name: audio, FPS, HDR, VRR (the launcher itself is the title).</summary>
    [ObservableProperty] private string _homeMetaText = "";

    private void RebuildLaunchTiles()
    {
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var app in _customApps) paths.TryAdd(app.Id, CustomApp.CleanPath(app.Path));
        var keep = paths.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var old in _customDetails.Keys.Where(k => !keep.Contains(k)).ToArray()) _customDetails.Remove(old);
        PointedTile = null;
        LaunchTiles.Clear();
        foreach (var option in LaunchOptions)
        {
            var art = LaunchArt.For(option.Value);
            LaunchTiles.Add(new LaunchTile
            {
                Option = option,
                Glyph = art.Glyph,
                LogoKey = LogoSource(option.Value, paths),
                Background = TileGradient(art.From, art.To),
                IsSelected = ReferenceEquals(option, SelectedLaunch)
            });
        }
        var add = LaunchArt.For(LaunchArt.AddCustomApp);
        LaunchTiles.Add(new LaunchTile
        {
            Option = new ComboOption { Text = LocalizationService.Get("AddCustomAppTile"), Value = LaunchArt.AddCustomApp },
            Glyph = add.Glyph,
            Background = TileGradient(add.From, add.To),
            IsAdd = true
        });
        UpdateTileScenes();
        OnPropertyChanged(nameof(ShownTile));
        ScheduleLaunchLogos();
    }

    /// <summary>The landscapes are on: the built-in wallpaper is chosen and no game needs their memory.</summary>
    public bool ShowHomeScenes => ShowBackgroundWallpaper && !GamingPolicy.ReleaseHomeArt(Activity);

    internal static Uri SceneUri(string scene) => new($"ms-appx:///Assets/Home/{scene}.jpg");

    private void UpdateTileScenes()
    {
        var release = GamingPolicy.ReleaseHomeArt(Activity);
        foreach (var tile in LaunchTiles)
        {
            if (release || tile.IsAdd) tile.Scene = null;
            // Twice the tile's height, for a 4K TV.
            else tile.Scene ??= new BitmapImage { DecodePixelHeight = 424, UriSource = SceneUri(LaunchArt.For(tile.Option.Value).Scene) };
        }
        OnPropertyChanged(nameof(ShowHomeScenes));
    }

    /// <summary>Read at this size (pixels), enough for a 4K TV; each tile then gets it shrunk to what it draws.</summary>
    private const int LaunchLogoSize = 256;

    private readonly LaunchLogoJobs _logoJobs = new();
    private readonly Dictionary<string, IconBitmap> _launchLogos = new(StringComparer.OrdinalIgnoreCase);
    private DispatcherQueueTimer? _logoTimer;
    private int _logoRequest;
    private int _logoSize = LaunchLogoJobs.PixelSize(1);

    private string? LogoSource(string mode, IReadOnlyDictionary<string, string> paths) => mode switch
    {
        "bigPicture" => mode,
        "playnite" => _playnite.Executable,
        "xboxMode" => LaunchArt.XboxAppId,
        _ when CustomApp.EntryId(mode) is { } id => paths.GetValueOrDefault(id),
        _ => null
    };

    public void SetLogoScale(double scale)
    {
        var size = LaunchLogoJobs.PixelSize(scale);
        if (size <= 0 || size == _logoSize) return;
        _logoSize = size;
        ScheduleLaunchLogos(resizing: true);
    }

    private bool CanLoadLogos => _settingsLoaded && IsMainWindowActive && IsIdle && !IsStarting && !IsLoading;

    private void ScheduleLaunchLogos(bool resizing = false)
    {
        _logoRequest = _logoJobs.Invalidate();
        _logoTimer?.Stop();
        if (!IsMainWindowActive || !IsIdle || IsStarting)
        {
            // Low resource mode also releases the bound bitmaps in UpdateHomeArt.
            _launchLogos.Clear();
            return;
        }
        if (!CanLoadLogos || LaunchTiles.Count == 0) return;
        if (_logoTimer is null)
        {
            _logoTimer = _dispatcher.CreateTimer();
            _logoTimer.IsRepeating = false;
            _logoTimer.Tick += (_, _) => _ = LoadVisibleLogosAsync(_logoRequest, _logoSize);
        }
        _logoTimer.Interval = TimeSpan.FromMilliseconds(resizing ? 120 : 1);
        _logoTimer.Start();
    }

    private async Task LoadVisibleLogosAsync(int request, int size)
    {
        if (!CanLoadLogos || !_logoJobs.IsCurrent(request)) return;
        var groups = LaunchTiles.Where(t => !string.IsNullOrWhiteSpace(t.LogoKey))
            .GroupBy(t => t.LogoKey!, StringComparer.OrdinalIgnoreCase).ToArray();
        var keys = groups.Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var old in _launchLogos.Keys.Where(k => !keys.Contains(k)).ToArray()) _launchLogos.Remove(old);
        await _logoJobs.RunAsync(request, groups, async group =>
        {
            try
            {
                if (!_customDetails.ContainsKey(group.Key) && group.Any(t => CustomApp.IsEntryMode(t.Option.Value)))
                {
                    var details = await Task.Run(() => CustomApp.ReadDetails(group.Key,
                        static path => FileVersionInfo.GetVersionInfo(path).FileDescription));
                    if (!_logoJobs.IsCurrent(request)) return;
                    _customDetails[group.Key] = details;
                    foreach (var tile in group)
                        if (CustomApp.EntryId(tile.Option.Value) is { } id && _customApps.FirstOrDefault(a => a.Id == id) is { } app) tile.UpdateName(CustomAppTitle(app));
                    if (string.Equals(CustomApp.CleanPath(CustomAppPath), group.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        OnPropertyChanged(nameof(CustomAppName));
                        OnPropertyChanged(nameof(CustomAppPathText));
                        if (IsCustomApp)
                        {
                            OnPropertyChanged(nameof(SelectedLaunch));
                            UpdateSummary();
                        }
                    }
                }
                if (_customDetails.TryGetValue(group.Key, out var current) && current.Issue != CustomApp.Problem.None)
                {
                    foreach (var tile in group)
                    {
                        tile.Logo = null;
                        tile.DrawnAt = 0;
                    }
                    return;
                }
                if (group.All(t => t.DrawnAt == size)) return;
                if (!_launchLogos.TryGetValue(group.Key, out var source))
                {
                    source = await Task.Run(() => ReadLogoSourceAsync(group.Key));
                    if (!_logoJobs.IsCurrent(request) || source is null) return;
                    if (_launchLogos.Count < 16) _launchLogos[group.Key] = source;
                }

                var (width, height) = IconPixels.FitInside(source.Width, source.Height, size);
                if (width <= 0 || height <= 0) return;
                var length = width * height * 4;
                var pixels = ArrayPool<byte>.Shared.Rent(length);
                try
                {
                    await Task.Run(() => IconPixels.ShrinkInto(source.Pixels, source.Width, source.Height, width, height, pixels));
                    if (!_logoJobs.IsCurrent(request)) return;
                    var image = new WriteableBitmap(width, height);
                    using (var stream = image.PixelBuffer.AsStream()) stream.Write(pixels, 0, length);
                    foreach (var tile in group)
                    {
                        tile.Logo = image;
                        tile.DrawnAt = size;
                    }
                }
                finally { ArrayPool<byte>.Shared.Return(pixels); }
            }
            catch (Exception ex) { AppLog.Write($"Início: ícone indisponível ({ex.GetType().Name})"); }
        });
    }

    private async Task<IconBitmap?> ReadLogoSourceAsync(string key)
    {
        if (key == LaunchArt.XboxAppId)
        {
            if (PackageLogos.Find(key) is { } file)
            {
                try { return await ReadLogoFileAsync(file); }
                catch (Exception ex) { AppLog.Write($"Início: logo do Xbox indisponível ({ex.GetType().Name})"); }
            }
            return WindowIcons.ForApp(null, key, LaunchLogoSize);
        }
        var exe = key switch
        {
            "bigPicture" => SteamSession.FindSteamExe(),
            _ => key
        };
        return WindowIcons.ForApp(exe, null, LaunchLogoSize);
    }

    /// <summary>A package's logo file as premultiplied BGRA, no larger than <see cref="LaunchLogoSize"/>.</summary>
    private static async Task<IconBitmap> ReadLogoFileAsync(string file)
    {
        var storage = await Windows.Storage.StorageFile.GetFileFromPathAsync(file);
        using var stream = await storage.OpenReadAsync();
        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
        var (width, height) = IconPixels.FitInside((int)decoder.PixelWidth, (int)decoder.PixelHeight, LaunchLogoSize);
        var transform = new Windows.Graphics.Imaging.BitmapTransform
        {
            ScaledWidth = (uint)width,
            ScaledHeight = (uint)height,
            InterpolationMode = Windows.Graphics.Imaging.BitmapInterpolationMode.Fant
        };
        var data = await decoder.GetPixelDataAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,
            Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied, transform,
            Windows.Graphics.Imaging.ExifOrientationMode.IgnoreExifOrientation,
            Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage);
        return new IconBitmap(width, height, data.DetachPixelData());
    }


    private void SyncLaunchTiles()
    {
        foreach (var tile in LaunchTiles) tile.IsSelected = !tile.IsAdd && ReferenceEquals(tile.Option, SelectedLaunch);
    }

    private void SelectLaunchTile(LaunchTile? tile)
    {
        if (tile is not null && !tile.IsAdd && !ReferenceEquals(SelectedLaunch, tile.Option)) SelectedLaunch = tile.Option;
    }

    /// <summary>
    /// A (or a click) on a tile makes that launcher the one used last and opens it. When it can't start (no game
    /// screen, no Playnite...), StartCoreAsync says why. On "+", add a custom app.
    /// </summary>
    [RelayCommand]
    private async Task ChooseLaunchTile(LaunchTile? tile)
    {
        if (tile?.IsAdd == true) { await AddCustomAppAsync(); return; }
        if (tile is null || !StartCommand.CanExecute(null)) return;
        SelectLaunchTile(tile);
        await StartCommand.ExecuteAsync(null);
    }

    private void UpdateHomeMeta()
    {
        // SummaryItems starts with the launcher, which is already the title. The resolution comes
        // before this text in the view, so every item here is led by its separator.
        HomeMetaText = string.Concat(SummaryItems.Skip(1).Select(item => "  ·  " + item));
    }

    private static LinearGradientBrush TileGradient(uint from, uint to) => new()
    {
        StartPoint = new Windows.Foundation.Point(0, 0),
        EndPoint = new Windows.Foundation.Point(1, 1),
        GradientStops =
        {
            new GradientStop { Color = Argb(from), Offset = 0 },
            new GradientStop { Color = Argb(to), Offset = 1 }
        }
    };

    private static Windows.UI.Color Argb(uint v) =>
        Microsoft.UI.ColorHelper.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
}
