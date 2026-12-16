using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace ConsoleMode.Views;

public sealed partial class ConsoleHomeView
{
    private void AddSearchShortcut()
    {
        var find = new KeyboardAccelerator { Modifiers = VirtualKeyModifiers.Control, Key = VirtualKey.F };
        find.Invoked += (_, e) =>
        {
            if (!CanSearch) return;
            e.Handled = true;
            SearchPage();
        };
        Root.KeyboardAccelerators.Add(find);
    }

    private bool CanSearch => Navigation.Layer == ConsoleLayer.Settings
        || Navigation.Layer == ConsoleLayer.Page && ViewModel.IsLibraryTab && !ViewModel.IsUpdateOpen;

    private void OnFindSetting(object sender, RoutedEventArgs args) => SearchPage();

    private async void SearchPage()
    {
        if (!CanSearch || XamlRoot is not { } root) return;
        try
        {
            if (ViewModel.IsLibraryTab)
            {
                if (LibraryPanel.Children.FirstOrDefault() is GameLibraryView library) await library.SearchAsync();
                return;
            }
            var options = SearchableSettings();
            var dialog = new ConsoleSearchDialog("", options.Select(option => option.Label).ToArray()) { XamlRoot = root };
            await ViewModel.ShowDialogAsync(dialog);
            if (Navigation.Layer != ConsoleLayer.Settings || !_windowActive) return;
            if (dialog.Selected < 0 || dialog.Selected >= options.Count)
            {
                FindSettingButton.Focus(FocusState.Keyboard);
                return;
            }
            var (_, category, row) = options[dialog.Selected];
            ViewModel.SystemCategory = category;
            _lastSettingsRow = null;
            _rowsEdges.Snap();
            SettingsRows.UpdateLayout();
            if (_navigator?.CanFocus(row) == true && row.Focus(FocusState.Keyboard)) row.StartBringIntoView();
            else FocusSystemCategory();
        }
        catch (Exception ex) { AppLog.Write($"Pesquisa de opções: {ex.GetType().Name}"); }
    }

    // Build on demand from the live, localized controls. Never index a text
    // box's value, a paired device address, executable path or argument list.
    internal List<(SearchEntry Label, int Category, Control Row)> SearchableSettings()
    {
        var entries = new List<(SearchEntry, int, Control)>();
        for (var index = 0; index <= 6; index++)
        {
            var category = Label(CategoryButton(index).Content);
            foreach (var row in SettingsIn(SystemSection(index)))
            {
                var title = row switch
                {
                    TextBox input => input.Header as string,
                    Button button => Label(button.Content),
                    _ => null
                };
                if (string.IsNullOrWhiteSpace(title)) continue;
                var entry = new SearchEntry(title, category, AutomationProperties.GetHelpText(row) ?? "", entries.Count);
                entries.Add((entry, index, row));
            }
        }
        return entries;

        static IEnumerable<Control> SettingsIn(Panel panel)
        {
            foreach (var child in panel.Children)
            {
                if (child.Visibility != Visibility.Visible) continue;
                if (child is Control { IsEnabled: true } control && control is Button or TextBox) yield return control;
                else if (child is Panel nested)
                    foreach (var item in SettingsIn(nested)) yield return item;
            }
        }

        static string Label(object? content) => content switch
        {
            TextBlock label => label.Text,
            Panel panel => panel.Children.OfType<TextBlock>().FirstOrDefault(t => Grid.GetColumn(t) == 0)?.Text ?? "",
            _ => ""
        };
    }
}
