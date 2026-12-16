using ConsoleMode.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.Views;

// Home is disabled while preparing. Keep cancellation independent of Home,
// including when a session started from a shortcut becomes visible later.
public sealed partial class SessionPreparationView : UserControl
{
    public MainViewModel ViewModel { get; }

    internal SessionPreparationView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Bindings.Update();
    }

    internal void FocusCancel() => CancelStart.Focus(FocusState.Programmatic);
}
