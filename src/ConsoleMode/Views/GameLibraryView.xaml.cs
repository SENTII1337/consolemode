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

    internal void FocusGame()
    {
        Games.UpdateLayout();
        var tile = FocusManager.FindFirstFocusableElement(Games) as Control;
        (tile ?? Sort).Focus(FocusState.Keyboard);
    }
}
