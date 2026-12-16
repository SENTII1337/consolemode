using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace ConsoleMode.Views;

/// <summary>One input surface for games and settings. Choosing a setting only
/// moves focus. The selected control gets its own, separate confirmation.</summary>
internal sealed class ConsoleSearchDialog : ContentDialog
{
    private const int PageSize = 3;
    private readonly TextBox _input = new() { MaxLength = 120, FontSize = 20, IsSpellCheckEnabled = false };
    private readonly StackPanel _keyboard = new() { Spacing = 4 };
    private readonly StackPanel _results = new() { Spacing = 4 };
    private readonly TextBlock _count = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly Button _alphabet = Key("ABC");
    private readonly Button _previous = Key("‹");
    private readonly Button _next = Key("›");
    private readonly IReadOnlyList<SearchEntry>? _options;
    private SearchEntry[] _matches = [];
    private bool _cyrillic = LocalizationService.Language == LocalizationService.RussianRussia;
    private int _page;

    internal int Selected { get; private set; } = -1;
    internal string Query => _input.Text.Trim();
    internal bool Submitted { get; private set; }

    internal ConsoleSearchDialog(string text, IReadOnlyList<SearchEntry>? settings = null)
    {
        _options = settings;
        RequestedTheme = ElementTheme.Dark;
        var title = LocalizationService.Get(settings is null ? "LibrarySearch" : "FindSetting");
        Title = title;
        CloseButtonText = LocalizationService.Get("Cancel");
        if (settings is null) PrimaryButtonText = LocalizationService.Get("SearchApply");
        _input.PlaceholderText = title;
        AutomationProperties.SetName(_input, title);
        _input.Text = text;
        var body = new StackPanel { Spacing = 10, Children = { _input, _keyboard } };
        Content = new ScrollViewer
        {
            Content = body, MaxHeight = 510, IsTabStop = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        BuildKeys();
        var space = Key(LocalizationService.Get("SearchSpace"));
        space.Click += (_, _) => Append(" ");
        var erase = Key("⌫");
        AutomationProperties.SetName(erase, LocalizationService.Get("SearchErase"));
        erase.Click += (_, _) => Backspace();
        var clear = Key(LocalizationService.Get("PlaynitePathClear"));
        clear.Click += (_, _) => _input.Text = "";
        AutomationProperties.SetName(_alphabet, LocalizationService.Get("SearchAlphabet"));
        _alphabet.Click += (_, _) => { _cyrillic = !_cyrillic; BuildKeys(); };
        body.Children.Add(Row([(_alphabet, 1.1), (space, 2.4), (erase, 1.1), (clear, 2.0)]));
        if (settings is not null)
        {
            AutomationProperties.SetName(_previous, LocalizationService.Get("Back"));
            AutomationProperties.SetName(_next, LocalizationService.Get("Next"));
            _previous.Click += (_, _) => Render(_page - 1);
            _next.Click += (_, _) => Render(_page + 1);
            body.Children.Add(Row([(_previous, 1), (_count, 5), (_next, 1)]));
            _count.HorizontalAlignment = HorizontalAlignment.Center;
            AutomationProperties.SetLiveSetting(_count, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            body.Children.Add(_results);
            _input.TextChanged += (_, _) => Refresh();
            Refresh();
        }
        Opened += (_, _) => { _input.Focus(FocusState.Keyboard); _input.SelectAll(); };
        _input.KeyDown += (_, e) =>
        {
            if (e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            if (settings is null) { Submitted = true; Hide(); }
            else if (_matches.Length > 0) Select(_matches[_page * PageSize]);
        };
    }

    internal bool Intercept(ControllerAction action)
    {
        if (action == ControllerAction.Option) { Backspace(); return true; }
        if (action == ControllerAction.Alt) { Append(" "); return true; }
        if (action == ControllerAction.Confirm && _input.FocusState != FocusState.Unfocused)
        {
            (FocusManager.FindFirstFocusableElement(_keyboard) as Control)?.Focus(FocusState.Keyboard);
            return true;
        }
        return false;
    }

    private static Grid Row(IEnumerable<(FrameworkElement Element, double Width)> items)
    {
        var grid = new Grid { ColumnSpacing = 4 };
        foreach (var (element, width) in items)
        {
            Grid.SetColumn(element, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            grid.Children.Add(element);
        }
        return grid;
    }

    private static Button Key(string label) => new()
    {
        Content = label, Height = 36, FontSize = 16, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        Padding = new Thickness(0), CornerRadius = new CornerRadius(7)
    };

    private void BuildKeys()
    {
        _keyboard.Children.Clear();
        foreach (var line in ConsoleSearch.Alphabet(_cyrillic))
        {
            var row = new List<(FrameworkElement, double)>();
            foreach (var ch in line)
            {
                var key = Key(ch.ToString());
                key.Click += (_, _) => Append(ch.ToString());
                row.Add((key, 1));
            }
            _keyboard.Children.Add(Row(row));
        }
        _alphabet.Content = _cyrillic ? "ABC" : "АБВ";
    }

    private void Append(string letter)
    {
        if (_input.Text.Length + letter.Length > _input.MaxLength) return;
        _input.Text += letter;
        _input.SelectionStart = _input.Text.Length;
    }

    private void Backspace()
    {
        _input.Text = ConsoleSearch.Backspace(_input.Text);
        _input.SelectionStart = _input.Text.Length;
    }

    private void Refresh()
    {
        _matches = new ConsoleSearch(Query).Results(_options!);
        Render(0);
    }

    private void Render(int page)
    {
        var last = Math.Max(0, (_matches.Length - 1) / PageSize);
        _page = Math.Clamp(page, 0, last);
        _previous.IsEnabled = _page > 0;
        _next.IsEnabled = _page < last;
        _count.Text = _matches.Length == 0 ? LocalizationService.Get("SearchNoMatch")
            : LocalizationService.Get("SearchCount", _matches.Length, _page + 1, last + 1);
        _results.Children.Clear();
        foreach (var match in _matches.Skip(PageSize * _page).Take(PageSize))
        {
            var labels = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = match.Title, FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = match.Category, FontSize = 12, Opacity = 0.8, TextTrimming = TextTrimming.CharacterEllipsis }
                }
            };
            var result = new Button
            {
                Content = labels, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(12, 4, 12, 4)
            };
            AutomationProperties.SetName(result, $"{match.Title} · {match.Category}");
            AutomationProperties.SetHelpText(result, match.Help);
            ToolTipService.SetToolTip(result, match.Title);
            result.Click += (_, _) => Select(match);
            _results.Children.Add(result);
        }
    }

    private void Select(SearchEntry match)
    {
        Selected = match.Index;
        Hide();
    }
}
