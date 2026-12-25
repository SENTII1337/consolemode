using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode.Controls;

/// <summary>
/// Names a row for screen readers after its first text (its label), which follows the language by itself.
/// Set by the ConsoleRow style; a row that names itself with AutomationProperties.Name keeps that name.
/// </summary>
public static class RowName
{
    public static readonly DependencyProperty FromTextProperty = DependencyProperty.RegisterAttached(
        "FromText", typeof(bool), typeof(RowName), new PropertyMetadata(false, OnChanged));

    public static bool GetFromText(DependencyObject target) => (bool)target.GetValue(FromTextProperty);
    public static void SetFromText(DependencyObject target, bool value) => target.SetValue(FromTextProperty, value);

    private static void OnChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not Button row) return;
        row.Loaded -= OnLoaded;
        if (e.NewValue is true) row.Loaded += OnLoaded;
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        var row = (Button)sender;
        if (AutomationProperties.GetName(row).Length == 0 && FirstText(row.Content) is { } label)
            AutomationProperties.SetLabeledBy(row, label);
    }

    private static TextBlock? FirstText(object? content) => content switch
    {
        TextBlock text => text,
        Border border => FirstText(border.Child),
        Panel panel => panel.Children.Select(FirstText).FirstOrDefault(text => text is not null),
        _ => null
    };
}
