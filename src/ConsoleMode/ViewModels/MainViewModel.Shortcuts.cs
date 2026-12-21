using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Models;
using Microsoft.UI.Xaml.Controls;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    /// <summary>Raised (as a PropertyChanged) whenever any shortcut changes.</summary>
    public const string ShortcutsProperty = "Shortcuts";

    private readonly ushort[] _shortcuts = new ushort[ControllerShortcuts.Slots.Length];
    private ControllerShortcuts.Issue[] _shortcutIssues = [];
    private int _shortcutCaptures;

    [ObservableProperty] private bool _guideButtonGestures = true;
    public bool CanChangeHomeAction => !GuideButtonGestures || GetShortcut(ShortcutSlot.Home) != ControllerShortcuts.Guide;
    partial void OnGuideButtonGesturesChanged(bool value)
    {
        OnPropertyChanged(nameof(CanChangeHomeAction));
        OnPropertyChanged(nameof(HomeShortcutActionText));
        OnPropertyChanged(nameof(CanToggleShortPress));
        OnPropertyChanged(ShortcutsProperty);
        RefreshHomeButtonHint();
        SaveQuietly();
    }
    [RelayCommand]
    private void ToggleGuideButtonGestures() => GuideButtonGestures = !GuideButtonGestures;

    [ObservableProperty] private bool _homeShortcutShowsMenu;

    public string HomeShortcutActionText => LocalizationService.Get(
        HomeShortcutShowsMenu || !CanChangeHomeAction ? "HomeShortcutActionShow" : "HomeShortcutActionStart");

    partial void OnHomeShortcutShowsMenuChanged(bool value)
    {
        OnPropertyChanged(nameof(HomeShortcutActionText));
        OnPropertyChanged(ShortcutsProperty);
        SaveQuietly();
    }

    [RelayCommand]
    private void ToggleHomeShortcutAction()
    {
        if (CanChangeHomeAction) HomeShortcutShowsMenu = !HomeShortcutShowsMenu;
    }

    public ushort GetShortcut(ShortcutSlot slot) => _shortcuts[(int)slot];

    public bool HomeShortcutSet => _shortcuts[(int)ShortcutSlot.Home] != 0;
    public bool ExitShortcutSet => _shortcuts[(int)ShortcutSlot.Exit] != 0;
    public bool MenuShortcutSet => _shortcuts[(int)ShortcutSlot.Menu] != 0;
    public bool TaskViewShortcutSet => _shortcuts[(int)ShortcutSlot.TaskView] != 0;

    /// <summary>True while a "press the buttons you want" capture is running: no shortcut may fire.</summary>
    public bool IsCapturingShortcut => _shortcutCaptures > 0;

    public bool NeedsShortcutOnboarding => !_loadedConfig.ShortcutsOnboardingDone;

    /// <summary>"Select + Y" / "Create + △" for the pad in use, or the "not set" text.</summary>
    public string ShortcutText(ShortcutSlot slot)
    {
        var mask = GetShortcut(slot);
        return mask == 0
            ? LocalizationService.Get("ShortcutNotSet")
            : ControllerShortcuts.Format(mask, IsPlayStationHints);
    }

    public string ShortcutName(ShortcutSlot slot) => LocalizationService.Get(slot switch
    {
        ShortcutSlot.Home => "ShortcutHome",
        ShortcutSlot.Menu => "ShortcutMenu",
        ShortcutSlot.TaskView => "ShortcutTaskView",
        _ => "ShortcutExit"
    });

    public string HomeShortcutText => ShortcutText(ShortcutSlot.Home);
    public string MenuShortcutText => ShortcutText(ShortcutSlot.Menu);
    public string MenuHoldText => MenuShortcutSet
        ? LocalizationService.Get("MenuShortcutHold", MenuShortcutText, ControllerShortcuts.MenuHoldSeconds)
        : LocalizationService.Get("MenuShortcutConfigure");
    public string MenuSessionHint => MenuShortcutSet
        ? LocalizationService.Get("SessionHintBody", MenuShortcutText, ControllerShortcuts.MenuHoldSeconds)
        : LocalizationService.Get("MenuShortcutConfigure");

    private async Task OfferMenuShortcutAsync()
    {
        if (!ControllerShortcuts.OfferMenu(_loadedConfig.MenuShortcut, _loadedConfig.MenuShortcutOffered, _currentConfig.RequiresReview)
            || MenuShortcutSet || App.MainWindowInstance?.Content?.XamlRoot is not { } root) return;
        var suggested = ControllerShortcuts.Suggested(ShortcutSlot.Menu);
        var combo = ControllerShortcuts.Format(suggested, IsPlayStationHints);
        var conflict = ControllerShortcuts.FindConflict(ShortcutSlot.Menu, suggested, _shortcuts);
        var body = conflict is { } taken
            ? LocalizationService.Get("ShortcutInUse", combo, ShortcutName(taken))
            : LocalizationService.Get("MenuShortcutOffer", combo, ControllerShortcuts.MenuHoldSeconds);
        if (conflict is null)
            body += $"\n\n{LocalizationService.Get("MenuOutsideSessionCard")} · {OnOff(MenuOutsideSession)}";
        if (HomeShortcutShowsMenu && (GetShortcut(ShortcutSlot.Home) & ControllerShortcuts.Guide) != 0)
            body += "\n\n" + LocalizationService.Get("HomeButtonSteamHint");
        try
        {
            var answer = await ShowDialogAsync(new ContentDialog
            {
                XamlRoot = root, Title = LocalizationService.Get("ShortcutMenu"), Content = body,
                PrimaryButtonText = LocalizationService.Get(conflict is null ? "ShortcutSet" : "ShortcutChange"),
                CloseButtonText = LocalizationService.Get("Cancel"),
                DefaultButton = ContentDialogButton.Close
            });
            if (_currentConfig.RequiresReview || MenuShortcutSet) return;
            var config = BuildConfig();
            config.MenuShortcutOffered = true;
            var accept = answer == ContentDialogResult.Primary;
            if (accept && conflict is null && ControllerShortcuts.FindConflict(ShortcutSlot.Menu, suggested, _shortcuts) is null)
                config.MenuShortcut = suggested;
            if (!TrySave(config)) return;
            if (config.MenuShortcut != 0) LoadShortcuts(config);
            else if (accept) OpenShortcutEditor("menu");
        }
        catch (Exception ex) { AppLog.Write($"Controle: oferta de atalho indisponível ({ex.GetType().Name})"); }
    }

    public string ExitShortcutText => ShortcutText(ShortcutSlot.Exit);
    public string TaskViewShortcutText => ShortcutText(ShortcutSlot.TaskView);

    /// <summary>The "or hold … to go back" line on the console screen; empty when the shortcut isn't set.</summary>
    public string ConsoleActiveHintText => ExitShortcutSet
        ? LocalizationService.Get("ConsoleActiveHint", ExitShortcutText)
        : "";

    /// <summary>
    /// Sets a shortcut. Returns null on success, or the message to show when the combo is not
    /// allowed or already belongs to another shortcut.
    /// </summary>
    public string? TrySetShortcut(ShortcutSlot slot, ushort mask)
    {
        if (!ControllerShortcuts.IsAcceptable(mask))
            return LocalizationService.Get("ShortcutNotAllowed");
        var conflict = ControllerShortcuts.FindConflict(slot, mask, _shortcuts);
        if (conflict is { } other)
            return LocalizationService.Get("ShortcutInUse", ControllerShortcuts.Format(mask, IsPlayStationHints), ShortcutName(other));

        _shortcuts[(int)slot] = mask;
        ShortcutsChanged();
        return null;
    }

    public void ClearShortcut(ShortcutSlot slot)
    {
        if (_shortcuts[(int)slot] == 0) return;
        _shortcuts[(int)slot] = 0;
        ShortcutsChanged();
    }

    /// <summary>Fills the shortcuts that are still empty with the suggested combos (they never overlap each other).</summary>
    public void UseSuggestedShortcuts()
    {
        foreach (var slot in ControllerShortcuts.Slots)
        {
            if (_shortcuts[(int)slot] != 0) continue;
            var suggested = ControllerShortcuts.Suggested(slot);
            if (ControllerShortcuts.FindConflict(slot, suggested, _shortcuts) is null)
                _shortcuts[(int)slot] = suggested;
        }
        ShortcutsChanged();
    }

    public void BeginShortcutCapture()
    {
        _shortcutCaptures++;
        OnPropertyChanged(ShortcutsProperty);
    }

    public void EndShortcutCapture()
    {
        if (_shortcutCaptures > 0) _shortcutCaptures--;
        OnPropertyChanged(ShortcutsProperty);
    }

    /// <summary>Finishing or skipping the first-run setup: it is not offered again.</summary>
    public void CompleteShortcutOnboarding()
    {
        if (_loadedConfig.ShortcutsOnboardingDone) return;
        var config = BuildConfig();
        config.ShortcutsOnboardingDone = true;
        TrySave(config);
    }

    private void LoadShortcuts(AppConfig config)
    {
        _shortcutIssues = ControllerShortcuts.Load(
            [config.HomeShortcut, config.MenuShortcut, config.ExitShortcut, config.TaskViewShortcut], _shortcuts);
        NotifyShortcutTexts();
    }

    /// <summary>Console interface: A on the row turns the shortcut off, or sets the suggested combo (capturing needs the desktop settings).</summary>
    private void ToggleSuggestedShortcut(ShortcutSlot slot)
    {
        if (GetShortcut(slot) != 0) { ClearShortcut(slot); return; }
        var error = TrySetShortcut(slot, ControllerShortcuts.Suggested(slot));
        if (error is not null) SetStatus(error, Microsoft.UI.Xaml.Controls.InfoBarSeverity.Warning);
    }

    private void ShortcutsChanged()
    {
        _shortcutIssues = [];
        RefreshHomeButtonHint();
        NotifyShortcutTexts();
        SaveQuietly();
    }

    private void NotifyShortcutTexts()
    {
        OnPropertyChanged(nameof(CanChangeHomeAction));
        OnPropertyChanged(nameof(CanToggleShortPress));
        OnPropertyChanged(nameof(HomeShortcutSet));
        OnPropertyChanged(nameof(MenuShortcutSet));
        OnPropertyChanged(nameof(ExitShortcutSet));
        OnPropertyChanged(nameof(TaskViewShortcutSet));
        OnPropertyChanged(nameof(HomeShortcutText));
        OnPropertyChanged(nameof(HomeShortcutActionText));
        OnPropertyChanged(nameof(MenuShortcutText));
        OnPropertyChanged(nameof(MenuHoldText));
        OnPropertyChanged(nameof(MenuSessionHint));
        OnPropertyChanged(nameof(ExitShortcutText));
        OnPropertyChanged(nameof(TaskViewShortcutText));
        OnPropertyChanged(nameof(ConsoleActiveHintText));
        OnPropertyChanged(ShortcutsProperty);
    }
}
