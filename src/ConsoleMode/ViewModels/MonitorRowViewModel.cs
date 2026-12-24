using CommunityToolkit.Mvvm.ComponentModel;
using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace ConsoleMode.ViewModels;

public enum MonitorRole
{
    Focus = 0,
    Hide = 1,
    Keep = 2
}

public partial class MonitorRowViewModel : ObservableObject
{
    private readonly Action<MonitorRowViewModel> _onRoleChanged;
    private readonly Action<MonitorRowViewModel> _onSelected;
    private int _roleIndex;
    private DisplayModeOption _selectedMode;

    public static IReadOnlyList<string> RoleOptions =>
        [LocalizationService.Get("RolePlayHere"), LocalizationService.Get("RoleTurnOff"), LocalizationService.Get("RoleKeepOn")];

    public MonitorInfo Monitor { get; }

    public MonitorRowViewModel(MonitorInfo monitor, MonitorRole role, DisplayModeOption selected, IReadOnlyList<DisplayModeOption> modes,
        Action<MonitorRowViewModel> onRoleChanged, Action<MonitorRowViewModel> onSelected)
    {
        Monitor = monitor;
        _roleIndex = (int)role;
        Modes = modes;
        _selectedMode = selected;
        _onRoleChanged = onRoleChanged;
        _onSelected = onSelected;
    }

    public string Title => Monitor.IsActive ? Name : $"{Name}  ·  {LocalizationService.Get("MonitorOff")}";
    public string Name => Monitor.IsSavedOnly ? LocalizationService.Get("SavedGameDisplay") : Monitor.FriendlyName;
    public string Details => Monitor.IsSavedOnly ? LocalizationService.Get("SavedDisplayNotDetected") : Monitor.IsActive
        ? Monitor.ResolutionText
        : string.IsNullOrEmpty(Monitor.ResolutionText)
            ? LocalizationService.Get("DisplayOffNow")
            : $"{Monitor.ResolutionText} · {LocalizationService.Get("DisplayOffNow")}";

    public IReadOnlyList<DisplayModeOption> Modes { get; private set; }

    internal void UpdateTimings(SavedDisplayMode[] available)
    {
        Modes = DisplayModeOptions.Live(Modes, SelectedMode, available);
        OnPropertyChanged(nameof(Modes));
    }

    // The settings ComboBoxes are rebound when another screen is selected and briefly push
    // -1 / null back; ignoring those keeps each screen's role and mode intact.
    public int RoleIndex
    {
        get => _roleIndex;
        set
        {
            if (value is < 0 or > 2 || !SetProperty(ref _roleIndex, value)) return;
            OnPropertyChanged(nameof(Role));
            OnPropertyChanged(nameof(IsFocus));
            OnPropertyChanged(nameof(IsHide));
            OnPropertyChanged(nameof(IsKeep));
            OnPropertyChanged(nameof(RoleLabel));
            OnPropertyChanged(nameof(RoleGlyph));
            OnPropertyChanged(nameof(TileOpacity));
            OnPropertyChanged(nameof(ConsoleTileBackground));
            OnPropertyChanged(nameof(ScreenFill));
            _onRoleChanged(this);
        }
    }

    public DisplayModeOption SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (value is null) return;
            SetProperty(ref _selectedMode, value);
        }
    }

    [ObservableProperty]
    private double _layoutX;

    [ObservableProperty]
    private double _layoutY;

    [ObservableProperty]
    private double _tileWidth = 160;

    [ObservableProperty]
    private double _tileHeight = 100;

    [ObservableProperty]
    private bool _isSelected;

    public MonitorRole Role
    {
        get => (MonitorRole)_roleIndex;
        set => RoleIndex = (int)value;
    }

    public bool IsFocus => Role == MonitorRole.Focus;
    public bool IsHide => Role == MonitorRole.Hide;
    public bool IsKeep => Role == MonitorRole.Keep;

    /// <summary>Off in Windows right now; drawn dashed next to the live desktop.</summary>
    public bool IsOff => !Monitor.IsActive;

    public string RoleLabel => Role switch
    {
        MonitorRole.Focus => LocalizationService.Get("RolePlayHere"),
        MonitorRole.Hide => LocalizationService.Get("RoleTurnOff"),
        _ => LocalizationService.Get("RoleKeepOn")
    };

    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Details));
        OnPropertyChanged(nameof(RoleLabel));
        // "Não alterar" / "(cache)" / "(estimado)" live in the mode labels themselves.
        foreach (var mode in Modes) mode.RefreshText();
    }

    public string RoleGlyph => Role switch
    {
        MonitorRole.Focus => "",
        MonitorRole.Hide => "",
        _ => ""
    };

    public double TileOpacity => IsHide ? 0.55 : 1.0;

    // Console home tiles: the screen drawn as art, lit by what will happen to it (play = bright
    // green, keep on = dim blue, turn off = dark).
    public Brush ConsoleTileBackground => IsFocus ? Gradient(0xFF1F6B4A, 0xFF10362B) : Gradient(0xFF1D3A44, 0xFF10262E);
    public Brush ScreenFill => IsFocus ? Gradient(0xFF7DF0CB, 0xFF23A67F) : IsHide ? Solid(0xFF0A0D10u) : Gradient(0xFF48698D, 0xFF22344A);

    private static SolidColorBrush Solid(uint argb) => new(Argb(argb));

    private static LinearGradientBrush Gradient(uint top, uint bottom) => new()
    {
        StartPoint = new Windows.Foundation.Point(0, 0),
        EndPoint = new Windows.Foundation.Point(0, 1),
        GradientStops =
        {
            new GradientStop { Color = Argb(top), Offset = 0 },
            new GradientStop { Color = Argb(bottom), Offset = 1 }
        }
    };

    private static Windows.UI.Color Argb(uint v) =>
        Microsoft.UI.ColorHelper.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);

    /// <summary>Tile click on the home screen.</summary>
    public void MakeFocus() => Role = MonitorRole.Focus;

    /// <summary>Tile click in settings: pick the screen to edit.</summary>
    public void Select() => _onSelected(this);


}
