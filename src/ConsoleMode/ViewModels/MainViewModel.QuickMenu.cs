using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessionMenuTabIndex), nameof(IsQuickTab), nameof(IsWindowsTab), nameof(IsToolsTab))]
    private SessionMenuTab _sessionMenuTab;

    private bool _menuHasHdr, _menuHasModes, _menuHasOutputs;
    private int _quickRead;
    public int SessionMenuTabIndex => (int)SessionMenuTab;
    public bool IsQuickTab => SessionMenuTab == SessionMenuTab.Quick;
    public bool IsWindowsTab => SessionMenuTab == SessionMenuTab.Windows;
    public bool IsToolsTab => SessionMenuTab == SessionMenuTab.Tools;
    public string SessionBackHint => LocalizationService.Get(IsSessionMenuPreview ? "CloseMenu" : "BackToGame");

    // The tour explains every control, also the ones this screen or output doesn't have.
    private QuickMenuOptions Options => new(!IsSessionTourOpen, CanEditMenuDisplay, _menuHasModes, _menuHasHdr,
        _menuHasOutputs, VolumePercent);
    public bool ShowMenuMode => Options.ShowMode;
    public bool ShowMenuHdr => Options.ShowHdr;
    public bool ShowMenuAudio => Options.ShowAudio;
    public bool ShowMenuVolume => Options.ShowVolume;

    /// <summary>LB/RB and F2, around the ends: F2 only goes one way. False while something else has the menu.</summary>
    public bool StepSessionTab(int step) => TrySetSessionTab((SessionMenuTab)(((int)SessionMenuTab + step + 3) % 3));

    [RelayCommand]
    private void SelectSessionTab(string tab) => TrySetSessionTab((SessionMenuTab)int.Parse(tab));

    private bool TrySetSessionTab(SessionMenuTab tab)
    {
        if (!IsCurrentMenu(_sessionMenu) || IsSessionMenuBusy || IsSessionPickerOpen || IsSessionTourOpen) return false;
        SessionMenuTab = tab;
        return true;
    }

    // The windows are read when their tab is entered, not every time the menu opens.
    partial void OnSessionMenuTabChanged(SessionMenuTab value)
    {
        DropSwitcher();
        if (IsWindowsTab) _ = RefreshSwitcherAsync();
    }

    private void RefreshQuickRows()
    {
        OnPropertyChanged(nameof(ShowMenuMode));
        OnPropertyChanged(nameof(ShowMenuHdr));
        OnPropertyChanged(nameof(ShowMenuAudio));
        OnPropertyChanged(nameof(ShowMenuVolume));
    }

    // Only when the menu opens, or once after a change. The picker
    // still obtains a fresh inventory and validates the chosen item on use.
    private async Task ReadQuickOptionsAsync()
    {
        var menu = _sessionMenu;
        var id = _menuMonitorId;
        var read = ++_quickRead;
        var (modes, audio) = await Task.Run(() => QuickMenuOptions.Probe(id.Length > 0, Engine.CanSwitchAudio,
            () => GameDisplayMode.HasOptions(id, Engine.Monitors.CurrentLayout, NativeWindows.HasDisplayMode),
            Engine.Audio.HasActiveOutput,
            ex => AppLog.Write($"Menu rápido: opção indisponível ({ex.GetType().Name})")));
        if (read != _quickRead || !IsCurrentMenu(menu)) return;
        _menuHasModes = modes;
        _menuHasOutputs = audio;
        RefreshQuickRows();
    }

    [RelayCommand]
    private void ReturnFromMenu()
    {
        if (!IsCurrentMenu(_sessionMenu) || IsSessionMenuBusy || IsSessionPickerOpen || IsSessionTourOpen) return;
        DismissToGame();
    }

    private void DismissToGame()
    {
        if (IsSessionMenuLive && CanResumeGame && !_gameResume.TryResume())
        {
            CanResumeGame = _gameResume.CanResume;
            // The game can exit while the menu is up. Don't trap the user or focus a different process.
            AppLog.Write("Menu da sessão: janela do jogo indisponível ao fechar");
        }
        CloseSessionMenu();
    }
}
