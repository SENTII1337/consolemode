using System.Globalization;
using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.Views;

internal sealed class PlayHistoryDialog : ContentDialog
{
    private const int PageSize = 4;
    private readonly IReadOnlyList<PlayRecord> _entries;
    private readonly CheckBox _optIn;
    private readonly StackPanel _rows = new() { Spacing = 10 };
    private readonly Button _previous = new() { Content = new FontIcon { Glyph = "\uE76B", FontSize = 16 } };
    private readonly Button _next = new() { Content = new FontIcon { Glyph = "\uE76C", FontSize = 16 } };
    private readonly TextBlock _count = new() { VerticalAlignment = VerticalAlignment.Center };
    internal bool Recording => _optIn.IsChecked == true;
    internal PlayRecord? Deletion { get; private set; }
    internal int Page { get; private set; }

    internal PlayHistoryDialog(bool enabled, IReadOnlyList<PlayRecord> entries, bool unavailable, int page)
    {
        _entries = entries;
        Title = LocalizationService.Get("PlayHistoryTitle");
        RequestedTheme = ElementTheme.Dark;
        PrimaryButtonText = LocalizationService.Get("ProfileSave");
        CloseButtonText = LocalizationService.Get("Cancel");
        if (entries.Count > 0 || unavailable || enabled)
            SecondaryButtonText = LocalizationService.Get("PlayHistoryClear");
        var body = new StackPanel { Spacing = 12, Padding = new Thickness(4) }; // room for the focus outline
        _optIn = new CheckBox { Content = Note(LocalizationService.Get("PlayHistoryEnable")), IsChecked = enabled };
        AutomationProperties.SetName(_optIn, LocalizationService.Get("PlayHistoryEnable"));
        body.Children.Add(_optIn);
        body.Children.Add(Note(LocalizationService.Get("PlayHistoryDescription", PlayHistory.Limit)));
        if (unavailable) body.Children.Add(Note(LocalizationService.Get("PlayHistoryFailure")));
        if (!unavailable && entries.Count == 0) body.Children.Add(Note(LocalizationService.Get("PlayHistoryEmpty")));
        body.Children.Add(_rows);
        if (entries.Count > PageSize)
        {
            AutomationProperties.SetName(_previous, LocalizationService.Get("Back"));
            AutomationProperties.SetName(_next, LocalizationService.Get("Next"));
            _previous.Click += (_, _) => Render(Page - 1);
            _next.Click += (_, _) => Render(Page + 1);
            body.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 14, Children = { _previous, _count, _next }
            });
        }
        Content = new ScrollViewer
        {
            Content = body, MaxHeight = 490, IsTabStop = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Render(page);
    }

    private static TextBlock Note(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    private void Render(int requested)
    {
        _rows.Children.Clear();
        var last = Math.Max(0, (_entries.Count - 1) / PageSize);
        Page = Math.Clamp(requested, 0, last);
        _count.Text = $"{Page + 1} / {last + 1}";
        _previous.IsEnabled = Page > 0;
        _next.IsEnabled = Page < last;
        var culture = CultureInfo.GetCultureInfo(LocalizationService.Language);
        foreach (var record in _entries.Skip(Page * PageSize).Take(PageSize))
        {
            var when = DateTimeOffset.FromUnixTimeSeconds(record.StartedUtc).ToLocalTime().ToString("g", culture);
            var elapsed = TimeSpan.FromSeconds(record.Seconds);
            var time = $"{(long)elapsed.TotalHours}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var details = new StackPanel { Spacing = 2 };
            var title = new TextBlock { Text = record.Name, FontSize = 17, TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTipService.SetToolTip(title, record.Name);
            details.Children.Add(title);
            details.Children.Add(Note($"{when}   ·   {time}"));
            var samples = new List<string>();
            if (record.CpuPercent is { } cpu) samples.Add($"{LocalizationService.Get("FpsOverlayShowCpu")} {cpu}%");
            if (record.GpuPercent is { } gpu) samples.Add($"{LocalizationService.Get("FpsOverlayShowGpu")} {gpu}%");
            if (samples.Count > 0)
                details.Children.Add(Note(LocalizationService.Get("PlayHistoryAverage", string.Join("  ·  ", samples))));
            var remove = new Button { Content = new FontIcon { Glyph = "\uE74D", FontSize = 17 } };
            var action = LocalizationService.Get("PlayHistoryDelete", record.Name, when);
            AutomationProperties.SetName(remove, action);
            ToolTipService.SetToolTip(remove, action);
            remove.Click += (_, _) => { Deletion = record; Hide(); };
            Grid.SetColumn(remove, 1);
            row.Children.Add(details);
            row.Children.Add(remove);
            _rows.Children.Add(row);
        }
    }
}
