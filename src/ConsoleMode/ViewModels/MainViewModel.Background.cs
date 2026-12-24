using CommunityToolkit.Mvvm.ComponentModel;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ConsoleMode.ViewModels;

// The console background: by default the built-in wallpaper (soft glows drawn in XAML); or a collage of
// the covers of the user's installed Steam games under a solid-colour gradient, just the gradient, or a
// picture of their own.
public partial class MainViewModel
{
    /// <summary>Covers in the collage: enough to fill a 4K screen of 220 px posters.</summary>
    private const int BackgroundCoverCount = 48;

    [ObservableProperty] private IReadOnlyList<ImageSource> _backgroundCovers = [];

    [ObservableProperty] private string _consoleBackgroundMode = ConsoleBackgroundService.ModeAuto;
    [ObservableProperty] private string _consoleBackgroundImage = "";
    [ObservableProperty] private ImageSource? _backgroundCustomImage;

    /// <summary>The window asks for a file picker (the mode is "image" and no picture is set yet, or the row was pressed).</summary>
    public event Action? PickBackgroundImageRequested;

    public bool IsBackgroundImageMode => ConsoleBackgroundMode == ConsoleBackgroundService.ModeImage;
    public bool ShowBackgroundWallpaper => ConsoleBackgroundMode == ConsoleBackgroundService.ModeAuto;
    public bool ShowBackgroundCovers => ConsoleBackgroundMode == ConsoleBackgroundService.ModeCovers && BackgroundCovers.Count > 0;
    public bool ShowBackgroundCustom => ConsoleBackgroundMode == ConsoleBackgroundService.ModeImage && BackgroundCustomImage is not null;

    public string BackgroundModeText => LocalizationService.Get(ConsoleBackgroundMode switch
    {
        ConsoleBackgroundService.ModeCovers => "BackgroundCovers",
        ConsoleBackgroundService.ModeGradient => "BackgroundGradient",
        ConsoleBackgroundService.ModeImage => "BackgroundImage",
        _ => "BackgroundAuto"
    });

    partial void OnConsoleBackgroundModeChanged(string value)
    {
        NotifyBackground();
        if (_applying || IsLoading) return;
        SaveQuietly();
        _ = RefreshBackgroundAsync();
        if (value == ConsoleBackgroundService.ModeImage && !SteamArt.IsSupportedImage(ConsoleBackgroundImage))
            PickBackgroundImageRequested?.Invoke();
    }

    partial void OnConsoleBackgroundImageChanged(string value)
    {
        if (_applying || IsLoading) return;
        SaveQuietly();
        _ = RefreshBackgroundAsync();
    }

    partial void OnBackgroundCustomImageChanged(ImageSource? value) => NotifyBackground();

    private void NotifyBackground()
    {
        OnPropertyChanged(nameof(ShowBackgroundWallpaper));
        OnPropertyChanged(nameof(ShowHomeScenes));
        OnPropertyChanged(nameof(ShowBackgroundCovers));
        OnPropertyChanged(nameof(IsBackgroundImageMode));
        OnPropertyChanged(nameof(ShowBackgroundCustom));
        OnPropertyChanged(nameof(BackgroundModeText));
    }

    /// <summary>Wallpaper → covers → gradient → image → wallpaper (the console rows cycle with A).</summary>
    public void CycleBackgroundMode()
    {
        var modes = ConsoleBackgroundService.Modes;
        var next = (Array.IndexOf(modes, ConsoleBackgroundMode) + 1) % modes.Length;
        ConsoleBackgroundMode = modes[next];
    }

    public void PickBackgroundImage() => PickBackgroundImageRequested?.Invoke();

    /// <summary>Sets the picture and switches to it.</summary>
    public void SetBackgroundImage(string path)
    {
        if (!SteamArt.IsSupportedImage(path)) return;
        ConsoleBackgroundImage = path;
        ConsoleBackgroundMode = ConsoleBackgroundService.ModeImage;
    }

    /// <summary>Reads the covers off disk (not on the UI thread) and shows them, or loads the user's picture.</summary>
    private bool _backgroundUiReady;
    private string? _backgroundLoadedKey;
    private string? _backgroundPendingKey;
    private Task? _backgroundRefresh;
    private int _backgroundRequest;

    private void UpdateHomeArt()
    {
        ScheduleLaunchLogos();
        UpdateTileScenes();
        if (!GamingPolicy.ReleaseHomeArt(Activity))
        {
            if (IsMainWindowActive) _ = EnsureBackgroundAsync();
            return;
        }

        // A cover scan can finish after the launcher takes focus. Invalidate it before
        // clearing the bound images, including the small bitmaps kept for instant return.
        ++_backgroundRequest;
        _backgroundUiReady = false;
        _backgroundPendingKey = _backgroundLoadedKey = null;
        _backgroundRefresh = null;
        BackgroundCovers = [];
        BackgroundCustomImage = null;
        NotifyBackground();
        foreach (var tile in LaunchTiles)
        {
            tile.Logo = null;
            tile.DrawnAt = 0;
        }
    }

    public Task EnsureBackgroundAsync()
    {
        _backgroundUiReady = true;
        if (IsLoading || _backgroundLoadedKey == ConsoleBackgroundMode + "\n" + ConsoleBackgroundImage)
            return Task.CompletedTask;
        return RefreshBackgroundAsync();
    }

    public Task RefreshBackgroundAsync()
    {
        if (!_backgroundUiReady) return Task.CompletedTask;
        var key = ConsoleBackgroundMode + "\n" + ConsoleBackgroundImage;
        if (_backgroundRefresh is { IsCompleted: false } && _backgroundPendingKey == key) return _backgroundRefresh;
        _backgroundPendingKey = key;
        return _backgroundRefresh = ReadBackgroundAsync(++_backgroundRequest, key);
    }

    private async Task ReadBackgroundAsync(int request, string key)
    {
        try
        {
            var mode = ConsoleBackgroundMode;
            var custom = ConsoleBackgroundImage;
            var covers = mode == ConsoleBackgroundService.ModeCovers
                ? await Task.Run(() => ConsoleBackgroundService.FindCovers(BackgroundCoverCount))
                : [];
            var hasImage = mode == ConsoleBackgroundService.ModeImage && SteamArt.IsSupportedImage(custom)
                && await Task.Run(() => File.Exists(custom));
            if (request != _backgroundRequest || mode != ConsoleBackgroundMode || custom != ConsoleBackgroundImage) return;   // changed while reading

            BackgroundCovers = covers.Select(path => (ImageSource)new BitmapImage { DecodePixelWidth = 240, UriSource = new Uri(path) }).ToArray();
            BackgroundCustomImage = hasImage
                ? new BitmapImage { DecodePixelWidth = 1920, UriSource = new Uri(custom) }
                : null;
            _backgroundLoadedKey = key;
            NotifyBackground();
            AppLog.Write($"Fundo: modo={mode}, capas={BackgroundCovers.Count}");
        }
        catch (Exception ex)
        {
            AppLog.Write($"Fundo: {ex.Message}");
        }
    }
}
