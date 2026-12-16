using System.Collections.ObjectModel;
using System.Runtime.InteropServices.WindowsRuntime;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ConsoleMode.Native;
using ConsoleMode.Services;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ConsoleMode.ViewModels;

/// <summary>One card of the window switcher in the session menu.</summary>
public sealed partial class SwitchWindowItem : ObservableObject
{
    public SwitchWindowItem(SwitchWindow window) => Window = window;

    public SwitchWindow Window { get; }
    public string Title => Window.Title;
    public string ProcessName => Window.ProcessName;

    /// <summary>The program's icon, loaded after the card shows; the card draws a generic one until then.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNoIcon))] private ImageSource? _icon;

    /// <summary>Still on the generic icon (loading, or the program has none).</summary>
    public bool HasNoIcon => Icon is null;
}

// The "Alt + Tab" inside the session menu: the open windows, always on screen, picked with the pad.
public partial class MainViewModel
{
    public ObservableCollection<SwitchWindowItem> SwitcherWindows { get; } = [];

    [ObservableProperty] private string _sessionWindowsText = "";

    public bool SwitcherIsEmpty => SwitcherWindows.Count == 0;

    private CancellationTokenSource? _switcherLoad;

    private void DropSwitcher()
    {
        _switcherLoad?.Cancel();
        SwitcherWindows.Clear();
        SessionWindowsText = "";
        OnPropertyChanged(nameof(SwitcherIsEmpty));
    }

    /// <summary>Show the cards first and keep at most two shell icon lookups
    /// in flight. Work from a closed menu cannot fill the next menu.</summary>
    public async Task RefreshSwitcherAsync()
    {
        if (!IsSessionMenuOpen) return;
        _switcherLoad?.Cancel();
        using var load = _switcherLoad = new CancellationTokenSource();
        try
        {
            var quick = IsQuickMenu;
            var custom = quick ? _customApps.Select(app => CustomApp.CleanPath(app.Path)).ToArray() : [];
            var current = Engine.State.RunningGame;
            var windows = await Task.Run(() =>
            {
                var open = WindowSwitcher.List();
                if (!quick || open.Count == 0) return open;
                var installed = SteamLibrary.Read(Path.GetDirectoryName(SteamSession.FindSteamExe(localOnly: true)), load.Token);
                return GameWindowRules.Select(open, installed, custom, current);
            }, load.Token);
            if (load.IsCancellationRequested) return;
            SwitcherWindows.Clear();
            foreach (var window in windows) SwitcherWindows.Add(new SwitchWindowItem(window));
            SessionWindowsText = LocalizationService.Get(quick ? "MenuGameCount" : "SessionWindowsCount", windows.Count);
            OnPropertyChanged(nameof(SwitcherIsEmpty));

            // Only the UI continuations advance the cursor and create WinUI objects.
            var items = SwitcherWindows.ToArray();
            var index = 0;
            async Task LoadNextAsync()
            {
                while (!load.IsCancellationRequested && index < items.Length)
                {
                    var item = items[index++];
                    var bitmap = await Task.Run(() => WindowIcons.Load(item.Window, 128), load.Token);
                    if (load.IsCancellationRequested || bitmap is null) continue;
                    try
                    {
                        var image = new WriteableBitmap(bitmap.Width, bitmap.Height);
                        using (var stream = image.PixelBuffer.AsStream()) stream.Write(bitmap.Pixels);
                        item.Icon = image;
                    }
                    catch (Exception ex) { AppLog.Write($"Janelas: falha no ícone ({ex.GetType().Name})"); }
                }
            }
            await Task.WhenAll(LoadNextAsync(), LoadNextAsync());
        }
        catch (OperationCanceledException) when (load.IsCancellationRequested) { }
        catch (Exception ex) { AppLog.Write($"Janelas: atualização indisponível ({ex.GetType().Name})"); }
        finally { if (_switcherLoad == load) _switcherLoad = null; }
    }

    /// <summary>A on a card: bring that window to the front and leave the menu.</summary>
    [RelayCommand]
    private void SwitchToWindow(SwitchWindowItem? item)
    {
        if (item is null || !IsCurrentMenu(_sessionMenu) || IsSessionMenuBusy || !SwitcherWindows.Contains(item)) return;
        var ok = WindowSwitcher.Activate(item.Window);
        AppLog.Write($"Janelas: troca de janela => {(ok ? "ok" : "não conseguiu")}");
        if (ok) CloseSessionMenu();
        else
        {
            SessionNotice = LocalizationService.Get("SessionWindowChanged");
            _ = RefreshSwitcherAsync();
        }
    }

    /// <summary>X on a card: ask the window to close, then drop its card once it is gone.</summary>
    public async Task CloseSwitcherWindowAsync(SwitchWindowItem item)
    {
        if (IsQuickMenu || !IsCurrentMenu(_sessionMenu) || IsSessionMenuBusy || !SwitcherWindows.Contains(item)) return;
        SessionNotice = "";
        if (!WindowSwitcher.RequestClose(item.Window))
        {
            AppLog.Write("Janelas: pedido de fechamento não enviado, atualizando a lista");
            SessionNotice = LocalizationService.Get("SessionWindowChanged");
            await RefreshSwitcherAsync();
            return;
        }
        AppLog.Write("Janelas: pedido de fechamento enviado");
        // Give it a moment: a window that asks to save stays, and so does its card.
        await Task.Delay(450);
        if (!IsSessionMenuOpen || !SwitcherWindows.Contains(item)) return;
        var current = await Task.Run(() => WindowSwitcher.Read(item.Window.Handle));
        if (!item.Window.Matches(current) && SwitcherWindows.Remove(item))
        {
            SessionWindowsText = LocalizationService.Get("SessionWindowsCount", SwitcherWindows.Count);
            OnPropertyChanged(nameof(SwitcherIsEmpty));
        }
    }
}
