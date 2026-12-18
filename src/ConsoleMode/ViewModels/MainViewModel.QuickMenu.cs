using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFullMenu), nameof(ShowMenuRestore), nameof(QuickMenuLabel), nameof(SwitcherTitle),
        nameof(SwitcherEmptyText), nameof(SessionBackHint), nameof(IsFpsOverlayAvailable), nameof(ShowMenuProfile))]
    private bool _isQuickMenu;

    private bool _menuHasHdr, _menuHasModes, _menuHasOutputs;
    private int _quickRead;
    public bool IsFullMenu => !IsQuickMenu;
    public bool ShowMenuRestore => !ShortcutMenuRoot || IsFullMenu;
    public bool ShowMenuProfile => IsFullMenu && IsSessionGameRunning;
    public string QuickMenuLabel => LocalizationService.Get(IsQuickMenu ? "MenuAllSettings" : "MenuQuickSettings");
    public string SwitcherTitle => LocalizationService.Get(IsQuickMenu ? "MenuGames" : "SessionWindowsCard");
    public string SwitcherEmptyText => LocalizationService.Get(IsQuickMenu ? "MenuNoGames" : "SwitcherEmpty");
    public string SessionBackHint => LocalizationService.Get(IsQuickMenu == ShortcutMenuRoot
        ? "BackToGame" : IsQuickMenu ? "MenuAllSettings" : "MenuQuickSettings");

    private QuickMenuOptions Options => new(IsQuickMenu, CanEditMenuDisplay, _menuHasModes, _menuHasHdr,
        _menuHasOutputs, VolumePercent);
    public bool ShowMenuMode => Options.ShowMode;
    public bool ShowMenuHdr => Options.ShowHdr;
    public bool ShowMenuAudio => Options.ShowAudio;
    public bool ShowMenuVolume => Options.ShowVolume;

    [RelayCommand]
    private void ToggleQuickMenu()
    {
        if (IsCurrentMenu(_sessionMenu) && !IsSessionMenuBusy && !IsSessionPickerOpen && !IsSessionTourOpen)
            IsQuickMenu = !IsQuickMenu;
    }

    partial void OnIsQuickMenuChanged(bool value)
    {
        _quickRead++;
        _menuHasModes = _menuHasOutputs = false;
        RefreshQuickRows();
        if (!IsSessionMenuOpen) return;
        DropSwitcher();
        if (value) _ = ReadQuickOptionsAsync();
        if (!ShortcutMenuRoot || !value) _ = RefreshSwitcherAsync();
    }

    private void RefreshQuickRows()
    {
        OnPropertyChanged(nameof(ShowMenuMode));
        OnPropertyChanged(nameof(ShowMenuHdr));
        OnPropertyChanged(nameof(ShowMenuAudio));
        OnPropertyChanged(nameof(ShowMenuVolume));
    }

    // Only on entry to Quick Settings, or once after a change. The picker
    // still obtains a fresh inventory and validates the chosen item on use.
    private async Task ReadQuickOptionsAsync()
    {
        var menu = _sessionMenu;
        var id = _menuMonitorId;
        var read = ++_quickRead;
        var (modes, audio) = await Task.Run(() =>
        {
            bool Available(Func<PickerItem[]> readChoices)
            {
                try { return readChoices().Length > 0; }
                catch (Exception ex)
                {
                    AppLog.Write($"Menu rápido: opção indisponível ({ex.GetType().Name})");
                    return false;
                }
            }
            return (id.Length > 0 && Available(() => ReadModeChoices(id)), Available(ReadAudioChoices));
        });
        if (!IsQuickMenu || read != _quickRead || !IsCurrentMenu(menu)) return;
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
