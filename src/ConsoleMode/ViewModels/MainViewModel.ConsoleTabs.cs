using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;
using Microsoft.UI.Xaml;

namespace ConsoleMode.ViewModels;

// Preserve the existing tab IDs used by the tour, shortcuts and settings.
public partial class MainViewModel
{
    public const int HomeTabIndex = 0;
    public const int SessionTabIndex = 1;
    public const int SystemTabIndex = 2;

    internal void SelectStartPage() => ConsoleTabIndex = HomeTabIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHomeTab), nameof(IsSessionTab), nameof(IsSystemTab))]
    private int _consoleTabIndex;

    public bool IsHomeTab => ConsoleTabIndex == HomeTabIndex;
    public bool IsSessionTab => ConsoleTabIndex == SessionTabIndex;
    public bool IsSystemTab => ConsoleTabIndex == SystemTabIndex;

    public string HintLb => IsPlayStationHints ? "L1" : "LB";
    public string HintRb => IsPlayStationHints ? "R1" : "RB";

    public string PageHint(bool settings, string inSettings, string onPage) => settings ? inSettings : onPage;

    public Visibility ActionHintVisibility(bool settings, bool update, bool canStart) =>
        new ConsoleNavigation(Settings: settings, Update: update).CanShowActionHint(canStart)
            ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ToggleHintVisibility(bool update) =>
        new ConsoleNavigation(Update: update).CanToggleSettings ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The System tab's category on the left; only its options show on the right.</summary>
    [ObservableProperty] private int _systemCategory;

    private bool GameSettingsAvailable => IsSystemTab && SystemCategory == 1 && IsIdle
        && ActiveDialog is null && !IsSetupWizardOpen && !IsLoading && !IsStarting && !IsRestoring
        && !IsUpdating && !IsPickerOpen && !IsRolePanelOpen && !IsSessionMenuOpen && !IsConsoleTourOpen
        && !IsShortcutEditorOpen && !IsControllerTestOpen && !IsIntroShowing;

    // Keep the initiating row enabled so WinUI can return focus to it. Serialize
    // these actions here, including the read before a dialog is actually visible.
    private bool _gameSettingsBusy;
    private async Task RunGameSettingsAsync(Func<Task> action)
    {
        if (_gameSettingsBusy || !GameSettingsAvailable) return;
        _gameSettingsBusy = true;
        try { await action(); }
        finally { _gameSettingsBusy = false; }
    }

    /// <summary>x:Bind helper: the options of one System category show only while it is the chosen one.</summary>
    public Visibility CategoryVisibility(int current, int category) =>
        current == category ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>x:Bind helper: the accent bar shows only next to the chosen System category (it fades, so it's an opacity).</summary>
    public double IndicatorOpacity(int current, int category) => current == category ? 1.0 : 0.0;

    /// <summary>x:Bind helper: a veil that shows (fading) only while the flag is on.</summary>
    public double ShownOpacity(bool shown) => shown ? 1.0 : 0.0;

    /// <summary>x:Bind helper: the active tab is fully lit, the others dimmed.</summary>
    public double TabOpacity(int current, int tab) => current == tab ? 1.0 : 0.55;

    // The System tab is the old "all settings" list: the flag stays in step with it.
    partial void OnConsoleTabIndexChanged(int value)
    {
        IsConsoleSettingsOpen = value == SystemTabIndex;
        RefreshVisibleSettings();
        if (WakeSettingsVisible) _ = RefreshControllerWakeAsync();
    }

    partial void OnSystemCategoryChanged(int value)
    {
        RefreshVisibleSettings();
        if (WakeSettingsVisible) _ = RefreshControllerWakeAsync();
    }

    private void RefreshVisibleSettings()
    {
        if (!IsSystemTab) return;
        switch (SystemCategory)
        {
            case 2: RefreshHomeButtonHint(); break;
            case 4: RefreshPerformanceSettings(); break;
            case 5: StartWithWindows = StartupService.IsEnabled; break;
        }
    }

    [RelayCommand]
    private void SelectConsoleTab(string index)
    {
        if (int.TryParse(index, out var value) && value is >= HomeTabIndex and <= SystemTabIndex) ConsoleTabIndex = value;
    }

    /// <summary>LB (-1) / RB (+1). The tabs don't wrap, like the Xbox ones. Returns whether it moved.</summary>
    public bool StepConsoleTab(int step)
    {
        var next = Math.Clamp(ConsoleTabIndex + step, HomeTabIndex, SystemTabIndex);
        if (next == ConsoleTabIndex) return false;
        ConsoleTabIndex = next;
        return true;
    }
}
