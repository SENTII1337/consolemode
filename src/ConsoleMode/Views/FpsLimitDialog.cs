using ConsoleMode.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace ConsoleMode.Views;

/// <summary>Both the session card and System edit a draft. Only Save changes the cap.</summary>
internal sealed class FpsLimitDialog : ContentDialog
{
    private readonly TextBox _input = new();
    internal int? Limit => FpsLimits.ParseCustom(_input.Text);

    internal FpsLimitDialog(int current)
    {
        RequestedTheme = ElementTheme.Dark;
        Title = LocalizationService.Get("FpsCard");
        PrimaryButtonText = LocalizationService.Get("ProfileSave");
        CloseButtonText = LocalizationService.Get("Cancel");
        DefaultButton = ContentDialogButton.Primary;
        _input.Header = LocalizationService.Get("FpsCustom");
        _input.PlaceholderText = LocalizationService.Get("FpsPlaceholder");
        _input.InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } };
        _input.Text = current > 0 ? current.ToString() : "";
        _input.TextChanged += (_, _) => ValidateInput();
        _input.Loaded += (_, _) => _input.SelectAll();
        ValidateInput();
        Content = _input;
    }

    private void ValidateInput()
    {
        IsPrimaryButtonEnabled = Limit.HasValue;
        _input.Description = IsPrimaryButtonEnabled ? null : LocalizationService.Get("FpsPositiveInteger");
    }
}
