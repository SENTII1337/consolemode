using ConsoleMode.Models;
using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.Views;

/// <summary>Works inside the same ContentDialog focus scope as setup. All
/// selections are a draft until Save, including Reset and missing devices.</summary>
internal sealed class GameProfileDialog : ContentDialog
{
    private readonly GameKey _id;
    private readonly string _name;
    private readonly Choice<(int Width, int Height)> _resolution = new("ProfileResolution");
    private readonly Choice<SavedDisplayMode?> _rate = new("ProfileRefresh");
    private readonly Choice<bool?> _hdr = new("HdrCard");
    private readonly Choice<int?> _fps = new("FpsCard");
    private readonly Choice<AudioDevice?> _audio = new("AudioOutputCard");
    private readonly TextBox _arguments = new();
    private readonly IReadOnlyList<SavedDisplayMode> _modes;
    private readonly (int Width, int Height) _inherited;

    internal GameProfileDialog(GameKey id, string name, GameProfile? saved,
        IReadOnlyList<SavedDisplayMode> modes, (int, int) inherited, bool hdrAvailable,
        IEnumerable<int> caps, IEnumerable<AudioDevice> outputs, bool directImage)
    {
        _id = id;
        _name = name;
        _modes = modes;
        _inherited = inherited;
        Title = LocalizationService.Get("ProfileEdit", name);
        PrimaryButtonText = LocalizationService.Get("ProfileSave");
        SecondaryButtonText = LocalizationService.Get("ProfileReset");
        CloseButtonText = LocalizationService.Get("Cancel");
        RequestedTheme = ElementTheme.Dark;
        var body = new StackPanel { Spacing = 12 };
        Content = new ScrollViewer
        {
            Content = body, MaxHeight = 490, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, IsTabStop = false
        };
        var original = saved?.Mode;
        var savedSize = (original?.Width ?? 0, original?.Height ?? 0);
        foreach (var size in modes.Select(m => (m.Width, m.Height)).Distinct())
            _resolution.Add(size, $"{size.Width} × {size.Height}", size == savedSize);
        if (savedSize.Item1 > 0 && _resolution.Value != savedSize)
            _resolution.Add(savedSize, $"{savedSize.Item1} × {savedSize.Item2}" + LocalizationService.Get("SavedModeSuffix"), true);
        _resolution.Control.SelectionChanged += (_, _) => FillRates(null);
        FillRates(original);

        if (hdrAvailable || saved?.Hdr.HasValue == true)
        {
            if (hdrAvailable || saved?.Hdr == true) _hdr.Add(true, LocalizationService.Get("GameProfileHdrOn"), saved?.Hdr == true);
            if (hdrAvailable || saved?.Hdr == false) _hdr.Add(false, LocalizationService.Get("GameProfileHdrOff"), saved?.Hdr == false);
        }
        var limits = caps.ToList();
        if (saved?.FpsLimit is >= 0 and var selected && !limits.Contains(selected)) limits.Add(selected);
        foreach (var cap in limits.Order())
            _fps.Add(cap, cap == 0 ? LocalizationService.Get("FpsNoLimit") : $"{cap} FPS", cap == saved?.FpsLimit);
        foreach (var output in outputs.Where(d => d.IsActive && !string.IsNullOrWhiteSpace(d.FriendlyId)))
            _audio.Add(output, output.Name, output.FriendlyId == saved?.AudioDeviceId);
        if (!string.IsNullOrWhiteSpace(saved?.AudioDeviceId) && _audio.Value is null)
        {
            var old = new AudioDevice { FriendlyId = saved.AudioDeviceId, Name = saved.AudioDeviceName ?? saved.AudioDeviceId };
            _audio.Add(old, old.Name + LocalizationService.Get("SavedModeSuffix"), true);
        }

        if (!directImage)
            body.Children.Add(new TextBlock { Text = LocalizationService.Get("ProfileWatchNote"), TextWrapping = TextWrapping.Wrap });
        foreach (var control in new[] { _resolution.Control, _rate.Control, _hdr.Control, _audio.Control, _fps.Control })
        {
            if (!directImage) control.Visibility = Visibility.Collapsed;
            body.Children.Add(control);
        }
        _arguments.Header = LocalizationService.Get("CustomAppArgumentsCard");
        _arguments.MaxLength = GameLaunchOptions.MaxArguments;
        _arguments.Text = saved?.LaunchArguments ?? "";
        _arguments.PlaceholderText = LocalizationService.Get("ProfileInherit");
        AutomationProperties.SetName(_arguments, LocalizationService.Get("CustomAppArgumentsCard"));
        body.Children.Add(_arguments);
        body.Children.Add(new TextBlock { Text = LocalizationService.Get("ProfileArgsHelp"), TextWrapping = TextWrapping.Wrap });
        SecondaryButtonClick += (_, args) =>
        {
            args.Cancel = true;
            _resolution.Reset();
            _rate.Reset();
            _hdr.Reset();
            _audio.Reset();
            _fps.Reset();
            _arguments.Text = "";
        };
    }

    private void FillRates(SavedDisplayMode? saved)
    {
        _rate.Clear();
        var (width, height) = _resolution.Value == default ? _inherited : _resolution.Value;
        foreach (var mode in _modes.Where(m => m.Width == width && m.Height == height && m.Frequency > 0))
            _rate.Add(mode, $"{mode.RateText} Hz", saved is not null && (saved.ExactRate is { } exact
                ? exact.Equivalent(mode.ExactRate) : mode.ExactRate is null && mode.Frequency == saved.Frequency));
        if (saved is { Frequency: > 0 } && _rate.Value is null)
            _rate.Add(saved, $"{saved.RateText} Hz" + LocalizationService.Get("SavedModeSuffix"), true);
    }

    internal GameProfile? Profile()
    {
        var (width, height) = _resolution.Value;
        var mode = new SavedDisplayMode { Width = width, Height = height, Frequency = _rate.Value?.Frequency ?? 0, ExactRate = _rate.Value?.ExactRate };
        return GameLaunchOptions.Create(_id, _name, mode, _hdr.Value, _fps.Value,
            _audio.Value?.FriendlyId, _audio.Value?.Name, _arguments.Text);
    }

    private sealed class Choice<T>
    {
        private readonly List<T> _values = [];
        internal ComboBox Control { get; } = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
        internal T Value => Control.SelectedIndex is var index && index >= 0 && index < _values.Count ? _values[index] : default!;

        internal Choice(string title)
        {
            Control.Header = LocalizationService.Get(title);
            AutomationProperties.SetName(Control, LocalizationService.Get(title));
            Clear();
        }

        internal void Add(T value, string label, bool selected)
        {
            _values.Add(value);
            Control.Items.Add(label);
            Control.IsEnabled = _values.Count > 1;
            if (selected) Control.SelectedIndex = _values.Count - 1;
        }

        internal void Clear()
        {
            Control.Items.Clear();
            _values.Clear();
            Add(default!, LocalizationService.Get("ProfileInherit"), true);
        }

        internal void Reset() => Control.SelectedIndex = 0;
    }
}
