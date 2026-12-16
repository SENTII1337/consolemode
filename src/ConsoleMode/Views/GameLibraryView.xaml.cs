using ConsoleMode.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace ConsoleMode.Views;

public sealed partial class GameLibraryView : UserControl
{
    public MainViewModel ViewModel { get; }

    public GameLibraryView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += (_, _) => ViewModel.PropertyChanged += OnPropertyChanged;
        Unloaded += (_, _) => ViewModel.PropertyChanged -= OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.LibraryTiles)) return;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (!ViewModel.IsLibraryTab || !ViewModel.IsMainWindowActive || ViewModel.ActiveDialog is not null
                || !IsEnabled || XamlRoot is null || Search.FocusState != FocusState.Unfocused) return;
            var focused = FocusManager.GetFocusedElement(XamlRoot);
            if (focused is null || ReferenceEquals(focused, Sort) || focused is Control { IsEnabled: false }) FocusGame();
        });
    }

    internal bool SearchFocused => Search.FocusState != FocusState.Unfocused;

    private async void OnSearch(object sender, RoutedEventArgs e) => await SearchAsync();

    internal async Task SearchAsync()
    {
        if (ViewModel.ActiveDialog is not null || !ViewModel.IsLibraryTab || XamlRoot is null) return;
        try
        {
            var dialog = new ConsoleSearchDialog(ViewModel.LibraryQuery) { XamlRoot = XamlRoot };
            var result = await ViewModel.ShowDialogAsync(dialog);
            if (!ViewModel.IsLibraryTab || !ViewModel.IsMainWindowActive
                || (result != ContentDialogResult.Primary && !dialog.Submitted)) return;
            ViewModel.LibraryQuery = dialog.Query;
            FocusGame();
        }
        catch (Exception ex) { Services.AppLog.Write($"Pesquisa de jogos: {ex.GetType().Name}"); }
    }

    internal void FocusGame()
    {
        Games.UpdateLayout();
        var tile = FocusManager.FindFirstFocusableElement(Games) as Control;
        (tile ?? Sort).Focus(FocusState.Keyboard);
    }
}
