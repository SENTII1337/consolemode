using ConsoleMode.Services;
using ConsoleMode.ViewModels;
using ConsoleMode.Models;
using ConsoleMode.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace ConsoleMode.ViewModels
{
    public partial class MainViewModel
    {
        private bool _realDialogs;
        internal async Task AuditLayoutAsync(Microsoft.UI.Xaml.Window host, Action<string> report)
        {
            _realDialogs=true;
            var failures=0;
            void Check(bool success, string label)
            {
                report((success?"PASS ":"FAIL ")+label);
                if(!success) failures++;
            }
            var page=new ConsoleHomeView();
            var win=host.AppWindow;
            win.IsShownInSwitchers=false;
            win.MoveAndResize(new Windows.Graphics.RectInt32(-27000,-26000,1400,900));
            host.Content=page;
            win.Show(false);
            try
            {
                await Task.Delay(320);
                App.ProbeRoot=page.XamlRoot??throw new Exception("missing root");
                Check(page.IsLoaded && !page.AuditInputActive(),"loaded offscreen without controller polling");
                page.AuditActiveFocus();
                Check(ActiveDialog==null && IsSystemTab && SystemCategory==1, "starts in settings");
                foreach(var size in new[]{(1920,1080),(1280,720),(1050,670)})
                {
                    win.Resize(new Windows.Graphics.SizeInt32(size.Item1,size.Item2));
                    await Task.Delay(80);
                    foreach(var lang in new[]{"pl-PL","en-US","pt-BR","es-ES","fr-FR","de-DE","ru-RU"})
                    {
                        LocalizationService.SetLanguage(lang);
                        await Task.Delay(28);
                        page.UpdateLayout();
                        var rows=page.SearchableSettings();
                        var game=page.AuditGameButton(false);
                        var history=page.AuditGameButton(true);
                        var ok=rows.Exists(r=>r.Label.Title==LocalizationService.Get("GameProfilesCard")&&r.Row==game)
                            && rows.Exists(r=>r.Label.Title==LocalizationService.Get("PlayHistoryTitle")&&r.Row==history)
                            && page.AuditHistoryText()==OnOff(false)
                            && page.AuditLayout(game,history);
                        Check(ok,$"layout {lang} {size.Item1}x{size.Item2}");
                        Check(page.AuditSearchPosition(), $"search above categories {lang} {size.Item1}x{size.Item2}");
                    }
                }
                LocalizationService.SetLanguage("pl-PL");
                win.Resize(new Windows.Graphics.SizeInt32(1400,900));
                await Task.Delay(100);
                var labels=page.AuditFooter();
                Check(labels.Contains((HintOption,Texts.FindSetting)) && !labels.Any(h=>h.Item1==HintMenu),"settings footer exposes search instead of launch");
                Check(labels.Contains((HintAlt,Texts.TabHome)),"settings toggle leads to home");
                IsUpdateOpen=true;
                await Task.Delay(50);
                Check(page.AuditFooter().Count==2,"no blocked footer shortcuts during update notice");
                IsUpdateOpen=false;
                ConsoleTabIndex=HomeTabIndex;
                await Task.Delay(75);
                labels=page.AuditFooter();
                Check(labels.Contains((HintAlt,Texts.Settings)) && !labels.Any(h=>h.Item1==HintOption),"home footer targets settings");
                Check(labels.Contains((HintMenu,StartButtonText))==CanStart,"launch hint matches availability");
                ConsoleTabIndex=SystemTabIndex;
                SystemCategory=1;
                await Task.Delay(200);
                var time=TimeSpan.FromSeconds(4);
                async Task<T> WaitDialog<T>() where T:ContentDialog
                {
                    var start=DateTime.UtcNow;
                    while (ActiveDialog is not T{IsLoaded:true} && DateTime.UtcNow-start<time) await Task.Delay(50);
                    await Task.Delay(350);
                    return ActiveDialog as T ?? throw new Exception($"No live {typeof(T).Name}");
                }
                Check(page.AuditGameButton(true).Focus(FocusState.Keyboard),"history row focusable");
                var run=OpenHistoryCommand.ExecuteAsync(null);
                var repeat=OpenHistoryCommand.ExecuteAsync(null);
                var different=OpenGameProfilesCommand.ExecuteAsync(null);
                Check(repeat.IsCompletedSuccessfully&&different.IsCompletedSuccessfully&&!IsPickerOpen,"double press during load cannot stack dialogs");
                var historyDialog=await WaitDialog<PlayHistoryDialog>();
                Check(page.AuditGameButton(true).IsEnabled, "history opener stays enabled");
                Check(historyDialog.XamlRoot==page.XamlRoot && historyDialog.IsLoaded && historyDialog.ActualHeight>0,"history dialog rendered");
                Check(historyDialog.AuditCanFocus(page),"history checkbox inside navigator root");
                var recording=historyDialog.Recording;
                historyDialog.AuditTrigger();
                await Task.Delay(150);
                Check(recording!=historyDialog.Recording,"gamepad activation toggles actual history checkbox");
                historyDialog.Hide();
                await run.WaitAsync(time);
                await Task.Delay(180);
                Check(!HistoryEnabled&& ActiveDialog==null,"dismissal cancels live history changes");
                Check(page.AuditFocusInfo()=="history","history returns to opener, got "+page.AuditFocusInfo());
                var existing = _gameProfiles;
                LoadGameProfiles([]);
                page.AuditGameButton(false).Focus(FocusState.Keyboard);
                var empty=OpenGameProfilesCommand.ExecuteAsync(null);
                Check(OpenGameProfilesCommand.ExecuteAsync(null).IsCompletedSuccessfully,"empty profile double press ignored");
                var guide=await WaitDialog<ContentDialog>();
                guide.Hide();
                await empty.WaitAsync(time);
                await Task.Delay(180);
                Check(page.AuditFocusInfo()=="profiles","profile guide returns to opener, got "+page.AuditFocusInfo());
                LoadGameProfiles(existing);
                Check(page.AuditGameButton(false).Focus(FocusState.Keyboard),"profiles row focusable");
                await OpenGameProfilesCommand.ExecuteAsync(null);
                await Task.Delay(200);
                var command=page.AuditPickerButton();
                Check(command!=null && command.IsEnabled && command.Command==PickOptionCommand && ReferenceEquals(command.CommandParameter,PickerOptions[0]),"XAML picker row bound to profile and action");
                command?.Focus(FocusState.Keyboard);
                var pr=PickOptionCommand.ExecuteAsync(PickerOptions[0]);
                var profileDialog=await WaitDialog<GameProfileDialog>();
                var controls=((StackPanel)((ScrollViewer)profileDialog.Content).Content).Children.OfType<ComboBox>().ToList();
                var first=controls.First(c=>c.IsEnabled);
                Check(page.AuditCanFocus(first) && first.Focus(FocusState.Keyboard),"editor keyboard focus and pad scope");
                GamepadNavigator.Invoke(first);
                await Task.Delay(230);
                Check(first.IsDropDownOpen, "gamepad opens profile drop-down");
                var firstItem=first.ContainerFromIndex(0) as ComboBoxItem;
                Check(firstItem is not null && page.AuditCanFocus(firstItem),"popup item belongs to current dialog");
                GamepadNavigator.Invoke(firstItem);
                await Task.Delay(150);
                Check(!first.IsDropDownOpen && first.SelectedIndex==0,"gamepad selects and closes drop-down");
                await page.AuditRenderAsync("dialog-profile-pl.png",(UIElement)VisualTreeHelper.GetChild(profileDialog,0));
                profileDialog.Hide();
                await pr.WaitAsync(time);
                Check(!IsPickerOpen && ActiveDialog==null && _gameProfiles.Count==1, "dismiss profile via dialog");
                await Task.Delay(180);
                Check(page.AuditFocusInfo()=="profiles","edit returns to opener, got "+page.AuditFocusInfo());
                report($"LAYOUT_FAILURES {failures}");
                IsStatusOpen=false;
                _applying=true;
                SelectedControllerLayout=ControllerLayoutOptions.Single(o=>o.Value=="playstation");
                // Display a synthetic path so screenshots cannot expose the local profile or temp directory.
                _playnite=new PlayniteLocation(@"D:\Playnite\Playnite.FullscreenApp.exe",true);
                PlaynitePath=_playnite.Executable ?? throw new Exception("Missing fixture executable path");
                _applying=false;
                win.Resize(new Windows.Graphics.SizeInt32(1576,1030));
                await Task.Delay(200);
                await page.AuditScreenshotAsync();
                ConsoleTabIndex=HomeTabIndex;
                await Task.Delay(400);
                var last=LaunchTiles.Single(t=>t.IsSelected);
                Check(page.AuditFocusedTile()==last,"home starts on the launcher used last");
                var other=LaunchTiles.FirstOrDefault(t=>!t.IsAdd && t!=last);
                if(other is not null)
                {
                    var chosen=SelectedLaunch;
                    Check(page.AuditFocusTile(other),"launcher tile focusable");
                    await Task.Delay(50);
                    Check(ShownTile==other && SelectedLaunch==chosen,"Home follows the focus without changing the launcher");
                    Check(page.AuditFocusTile(LaunchTiles.Single(t=>t.IsAdd)),"add tile focusable");
                    await Task.Delay(50);
                    Check(ShownTile is {IsAdd:true} && SelectedLaunch==chosen,"add tile names itself without changing the launcher");
                    page.AuditFocusTile(last);
                }
                foreach(var lang in new[]{"de-DE","ru-RU","pl-PL"})
                {
                    LocalizationService.SetLanguage(lang);
                    foreach(var (tab,name) in new[]{(HomeTabIndex,"home"),(SessionTabIndex,"session"),(SystemTabIndex,"system")})
                    {
                        ConsoleTabIndex=tab;
                        await Task.Delay(600);
                        await page.AuditRenderAsync($"{name}-{lang[..2]}.png");
                    }
                }
                // The longest sound choice, in every language.
                var sound=SelectedAudio;
                ConsoleTabIndex=SessionTabIndex;
                foreach(var lang in new[]{"en-US","pt-BR","es-ES","fr-FR","de-DE","ru-RU","pl-PL"})
                {
                    LocalizationService.SetLanguage(lang);
                    SelectedAudio=AudioOptions.Single(o=>o.Value==ConsoleEngine.AudioOnConnectId);
                    await Task.Delay(200);
                    Check(page.AuditSessionTexts(),"session values fit "+lang);
                }
                await page.AuditRenderAsync("session-audio-pl.png");
                SelectedAudio=sound;
                foreach(var tab in new[]{HomeTabIndex,SessionTabIndex,SystemTabIndex})
                    for(var category=0;category<(tab==SystemTabIndex?8:1);category++)
                    {
                        ConsoleTabIndex=tab; SystemCategory=category; await Task.Delay(150);
                        var unnamed=ConsoleHomeView.AuditUnnamed(page);
                        Check(unnamed.Length==0,$"buttons named for screen readers, tab {tab} category {category} {unnamed}");
                    }
                // Everything that opens over a page, once.
                ConsoleTabIndex=SessionTabIndex;
                await Task.Delay(300);
                OpenRolePanelCommand.Execute(Monitors[0]);
                await Task.Delay(300);
                await page.AuditRenderAsync("role-pl.png");
                CloseRolePanelCommand.Execute(null);
                await OpenPickerCommand.ExecuteAsync("launch");
                await Task.Delay(300);
                await page.AuditRenderAsync("picker-pl.png");
                ClosePickerCommand.Execute(null);
                ConsoleTabIndex=SystemTabIndex;
                OpenShortcutEditorCommand.Execute("home");
                await Task.Delay(300);
                await page.AuditRenderAsync("shortcuts-pl.png");
                CloseShortcutEditorCommand.Execute(null);
                SystemCategory=7;
                await Task.Delay(300);
                await page.AuditRenderAsync("apps-pl.png");
                ConsoleTourIndex=ConsoleTour.Stops.ToList().IndexOf(ConsoleTourStop.Launchers);
                await Task.Delay(700);
                await page.AuditRenderAsync("tour-pl.png");
                ConsoleTourIndex=-1;
                async Task Shoot(ContentDialog dialog,string file)
                {
                    dialog.XamlRoot=page.XamlRoot;
                    var shown=dialog.ShowAsync();
                    await Task.Delay(600);
                    await page.AuditRenderAsync(file,(UIElement)dialog.Content is FrameworkElement f && VisualTreeHelper.GetChildrenCount(dialog)>0 ? (UIElement)VisualTreeHelper.GetChild(dialog,0) : dialog);
                    dialog.Hide();
                    await Task.Delay(200);
                }
                await Shoot(new ConsoleSearchDialog(page.AuditRows().Select(r=>r.Label).ToArray()),"dialog-search-pl.png");
                await Shoot(new SetupWizardDialog(Monitors,FocusRow,LaunchOptions,SelectedLaunch,new TvControlConfig(),false,(_,_)=>Task.CompletedTask,false),"dialog-setup-pl.png");
                IsConsoleActive=true;
                await Task.Delay(500);
                await page.AuditRenderAsync("active-pl.png");
                IsConsoleActive=false;
                var area=new ScreenRect{X=-27000,Y=-26000,Width=1920,Height=1080};
                foreach(var (small,file) in new (Microsoft.UI.Xaml.Window,string)[]{(new ConfirmWindow(area,15),"confirm-pl.png"),(new SessionHintWindow(LocalizationService.Get("SessionMenuTitle"),MenuSessionHint,area,TimeSpan.FromSeconds(7)),"hint-pl.png")})
                {
                    small.AppWindow.Show(false);
                    await Task.Delay(900);
                    await ConsoleHomeView.AuditSaveAsync((UIElement)small.Content,file);
                    small.Close();
                }
                await AuditSessionMenuAsync(Check);
                report($"MENU_FAILURES {failures}");
            }
            finally
            {
                ActiveDialog?.Hide();
                win.Hide();_realDialogs=false;
            }
        }
        // The panel over the game, offscreen and never activated: no session, no pad, no device is touched.
        private async Task AuditSessionMenuAsync(Action<bool,string> check)
        {
            var menu=_sessionMenu=CreateSessionMenu(new ScreenRect{X=-27000,Y=-26000,Width=1920,Height=1080});
            void Fill()
            {
                VolumePercent=45; SessionModeText="3840 × 2160 · 120 Hz"; SessionAudioText="Soundbar (HDMI)"; SessionHdrOn=true;
                SessionFpsText="60 FPS"; SessionOverlayText=OnOff(false); SessionProfileText=OnOff(true); IsSessionGameRunning=true;
                SessionClock="21:40"; SessionElapsed=LocalizationService.Get("SessionElapsed","1 h 12 min");
                _menuMonitorId="probe"; _menuHasHdr=_menuHasModes=_menuHasOutputs=true;
                RefreshSessionController(); RefreshQuickRows(); ApplyMenuFps(new SessionFpsOptions{Limit=true,Overlay=true});
            }
            try
            {
                IsSessionMenuPreview=true; IsSessionMenuOpen=true; Fill();
                ShortcutMenuRoot=true; // no tour offer: it has its own checks below
                menu.AuditShow();
                await Task.Delay(600);
                check(menu.AuditFocus()=="FirstRow","menu starts on back to game, got "+menu.AuditFocus());
                foreach(var step in new[]{"VolumeRow","ModeRow","HdrRow","AudioRow","GameProfileRow","BackToPcRow","BackToPcRow"})
                {
                    menu.AuditMove(FocusNavigationDirection.Down); await Task.Delay(40);
                    check(menu.AuditFocus()==step,$"menu down to {step}, got {menu.AuditFocus()}");
                }
                check(StepSessionTab(1) && IsWindowsTab,"menu tab: windows");
                SwitcherWindows.Clear(); OnPropertyChanged(nameof(SwitcherIsEmpty));
                await Task.Delay(400);
                _switcherLoad?.Cancel(); SwitcherWindows.Clear(); OnPropertyChanged(nameof(SwitcherIsEmpty));
                await Task.Delay(120);
                check(menu.AuditFocus()=="NoWindowsRow","no windows: focus stays off the way out, got "+menu.AuditFocus());
                for(var i=1;i<=12;i++) SwitcherWindows.Add(new SwitchWindowItem(new SwitchWindow(i,$"Window {i}: a long title that has to be cut somewhere","Program "+i,null,1,1,1,"Probe")));
                OnPropertyChanged(nameof(SwitcherIsEmpty));
                await Task.Delay(200);
                check(menu.AuditFocus()=="Window 1","windows arrive: first one focused, got "+menu.AuditFocus());
                for(var i=2;i<=12;i++) { menu.AuditMove(FocusNavigationDirection.Down); await Task.Delay(30); }
                check(menu.AuditFocus()=="Window 12","down reaches the windows scrolled out of sight, got "+menu.AuditFocus());
                for(var i=0;i<5;i++) { menu.AuditMove(FocusNavigationDirection.Up); await Task.Delay(60); }
                await Task.Delay(400);
                await menu.AuditRenderAsync("menu-windows-pl.png");
                menu.AuditClose(); await Task.Delay(100);
                check(menu.AuditFocus()=="CancelCloseButton","closing a window asks first, got "+menu.AuditFocus());
                check(menu.AuditRing(),"the question shows which button is focused");
                await menu.AuditRenderAsync("menu-close-pl.png");
                menu.AuditCancel(); await Task.Delay(100);
                check(menu.AuditFocus()=="Window 7","cancel returns to the window, got "+menu.AuditFocus());
                check(menu.AuditRing(),"the window focused after cancel is outlined");
                check(StepSessionTab(1) && IsToolsTab && StepSessionTab(1) && IsQuickTab,"menu tabs go around");
                await Task.Delay(100);
                check(menu.AuditFocus()=="FirstRow","menu tab focuses its first row, got "+menu.AuditFocus());
                Fill();
                SessionPickerTitle=LocalizationService.Get("ResolutionRefreshCard");
                SessionPickerOptions=PickerRows([("3840 × 2160 · 120 Hz","a",true),("3840 × 2160 · 60 Hz","b",false),("1920 × 1080 · 120 Hz","c",false)]);
                IsSessionPickerOpen=true; await Task.Delay(400);
                await menu.AuditRenderAsync("menu-picker-pl.png");
                IsSessionPickerOpen=false; await Task.Delay(100);
                foreach(var lang in new[]{"en-US","pt-BR","es-ES","fr-FR","de-DE","ru-RU","pl-PL"})
                {
                    LocalizationService.SetLanguage(lang);
                    StartSessionTour(invite:true);
                    var fits=true;
                    for(var stop=0;IsSessionTourOpen && stop<12;stop++) { await Task.Delay(100); fits&=menu.AuditTourButtons(); SessionTourNextCommand.Execute(null); }
                    check(fits,"tour buttons fit their text "+lang);
                }
                Fill();
                StartSessionTour(invite:true);
                for(var stop=0;IsSessionTourOpen && stop<12;stop++)
                {
                    await Task.Delay(350);
                    check(menu.AuditTour() && !SessionTourPrimaryText.StartsWith('['),$"tour {SessionTourStop}: bubble inside the panel, row outlined and in sight, button has its text");
                    if(SessionTourStop is SessionTourStop.Invite or SessionTourStop.Display or SessionTourStop.Exit) await menu.AuditRenderAsync($"menu-tour{(int)SessionTourStop}-pl.png");
                    SessionTourNextCommand.Execute(null);
                }
                await Task.Delay(100);
                check(IsQuickTab && menu.AuditFocus()=="FirstRow","tour ends on the first row, got "+menu.AuditFocus());
                // What a session looks like. From here on only pictures.
                IsSessionMenuPreview=false;
                foreach(var lang in new[]{"en-US","pt-BR","es-ES","fr-FR","de-DE","ru-RU","pl-PL"})
                {
                    LocalizationService.SetLanguage(lang); Fill();
                    foreach(var (tab,name) in new[]{(SessionMenuTab.Quick,"quick"),(SessionMenuTab.Tools,"tools")})
                    {
                        SessionMenuTab=tab; await Task.Delay(300);
                        if(tab==SessionMenuTab.Quick) { menu.AuditMove(FocusNavigationDirection.Down); await Task.Delay(300); }
                        if(tab==SessionMenuTab.Tools) check(menu.AuditToolTexts(),$"menu tools follow the language and fit {lang}");
                        if(lang=="pl-PL") { var unnamed=ConsoleHomeView.AuditUnnamed(menu.AuditRoot); check(unnamed.Length==0,$"menu buttons named for screen readers, {name} {unnamed}"); }
                        await menu.AuditRenderAsync($"menu-{name}-{lang[..2]}.png");
                    }
                }
            }
            finally
            {
                IsSessionGameRunning=false;
                menu.Close();
                ReleaseSessionHost();
            }
        }
    }
}
namespace ConsoleMode
{
    public sealed partial class SessionMenuView
    {
        internal void AuditShow() { Backing.Opacity=1; _showRequested=true; _window.AppWindow.IsShownInSwitchers=false; _window.AppWindow.Show(false); EnterWhenReady(); }
        internal string AuditFocus()=>FocusManager.GetFocusedElement(Root.XamlRoot) is not Control c?"none":c.DataContext is SwitchWindowItem w?w.Title.Split(':')[0]:c.Name;
        // The outline is only drawn for a keyboard focus.
        internal bool AuditRing()=>FocusManager.GetFocusedElement(Root.XamlRoot) is Control { FocusState: FocusState.Keyboard };
        internal bool AuditToolTexts()=>new[]{(ControlFsRow,ViewModel.ControlFsRowText),(JoyChromiumRow,ViewModel.JoyChromiumRowText)}
            .All(r=>AuditTexts(r.Item1).Any(t=>t.Text==r.Item2) && AuditTexts(r.Item1).All(t=>!t.IsTextTrimmed));
        private static IEnumerable<TextBlock> AuditTexts(DependencyObject o)=>Enumerable.Range(0,VisualTreeHelper.GetChildrenCount(o)).Select(i=>VisualTreeHelper.GetChild(o,i))
            .SelectMany(c=>c is TextBlock t?[t]:AuditTexts(c));
        internal DependencyObject AuditRoot=>Root;
        // A button cuts what does not fit without marking the text as trimmed: compare the widths.
        internal bool AuditTourButtons()=>new[]{TourPrimaryButton,TourSecondaryButton}.All(b=>b.Content is StackPanel s
            && s.Children.Cast<FrameworkElement>().Sum(c=>c.ActualWidth)+s.Spacing*(s.Children.Count-1)<=b.ActualWidth-b.Padding.Left-b.Padding.Right+0.5);
        internal void AuditMove(FocusNavigationDirection direction)=>_navigator.Navigate(direction);
        internal void AuditClose()=>CloseFocusedWindow();
        internal void AuditCancel()=>CancelCloseConfirmation();
        internal bool AuditTour()
        {
            var b=BoundsInTour(TourBubble);
            var rings=TourRings.Children.OfType<Border>().Select(BoundsInTour).ToList();
            return b.Top>=0 && b.Bottom<=TourOverlay.ActualHeight && b.Left>=0 && b.Right<=TourOverlay.ActualWidth
                && (ViewModel.IsSessionTourInvite ? rings.Count==0 : rings.Count>0)
                && (ViewModel.SessionTourStop==SessionTourStop.Windows || rings.TrueForAll(r=>r.Bottom<=b.Top || r.Top>=b.Bottom));
        }
        internal async Task AuditRenderAsync(string file)
        {
            UpdateLayout();
            await Task.Delay(140);
            await ConsoleMode.Views.ConsoleHomeView.AuditSaveAsync(ScaleArea,file);
        }
    }
}
namespace ConsoleMode.Views
{
    public sealed partial class ConsoleHomeView
    {
        internal Button AuditGameButton(bool history)=>SystemSection1.Children.OfType<Button>().Single(b=>b.Command==(history?ViewModel.OpenHistoryCommand:ViewModel.OpenGameProfilesCommand));
        internal bool AuditInputActive()=>_navigator?.IsRunning==true;
        internal List<(string,string)> AuditFooter()
        {
            var footer = IdleContent.Children.OfType<ConsoleMode.Controls.WrapPanel>().Single();
            return footer.Children.OfType<StackPanel>().Where(s=>s.Visibility==Visibility.Visible).Select(s=>
                (((TextBlock)((Border)s.Children[0]).Child).Text,((TextBlock)s.Children[1]).Text)).ToList();
        }
        internal void AuditActiveFocus()=>_windowActive=true;
        internal static IEnumerable<T> AuditAll<T>(DependencyObject o) where T:DependencyObject=>Enumerable.Range(0,VisualTreeHelper.GetChildrenCount(o)).Select(i=>VisualTreeHelper.GetChild(o,i))
            .SelectMany(c=>(c is T t?new[]{t}:[]).Concat(AuditAll<T>(c)));
        internal bool AuditSessionTexts()=>AuditAll<TextBlock>(QuickCards).All(t=>!t.IsTextTrimmed);
        /// <summary>The first text of every button on show that a screen reader would announce without a name, or with only a pad glyph.</summary>
        internal static string AuditUnnamed(DependencyObject root)=>string.Join(", ",AuditAll<Button>(root).Where(b=>b.ActualWidth>0
            && Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(b).GetName().Trim().Length<2)
            .Select(b=>AuditAll<TextBlock>(b).FirstOrDefault()?.Text??b.Name));
        internal async Task AuditScreenshotAsync()
        {
            var history=AuditGameButton(true);
            history.Focus(FocusState.Keyboard);
            history.StartBringIntoView();
            SettingsRows.ChangeView(null,SettingsRows.ScrollableHeight,null,true);
            UpdateLayout();
            await Task.Delay(480);
            await AuditRenderAsync("settings-pl.png");
        }
        internal LaunchTile? AuditFocusedTile()=>FocusedLaunchTile();
        internal bool AuditFocusTile(LaunchTile tile)=>
            LaunchRow.ContainerFromItem(tile) is { } c && FocusManager.FindFirstFocusableElement(c) is Control b && b.Focus(FocusState.Keyboard);
        internal async Task AuditRenderAsync(string file, UIElement? target=null)
        {
            if(target is null) Clip=new RectangleGeometry { Rect=new Windows.Foundation.Rect(0,0,ActualWidth,ActualHeight) };
            if(target is null) Root.Clip=new RectangleGeometry { Rect=new Windows.Foundation.Rect(0,0,Root.ActualWidth,Root.ActualHeight) };
            UpdateLayout();
            await Task.Delay(140);
            await AuditSaveAsync(target??this,file);
        }
        internal static async Task AuditSaveAsync(UIElement target, string file)
        {
            var bitmap=new RenderTargetBitmap();
            await bitmap.RenderAsync(target);
            var pixels=await bitmap.GetPixelsAsync();
            using var stream=File.Create(Path.Combine(AppContext.BaseDirectory,file));
            using var random=stream.AsRandomAccessStream();
            var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,random);
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight,96,96,pixels.ToArray());
            await encoder.FlushAsync();
        }
        internal bool AuditCanFocus(Control control)=>_navigator?.CanFocus(control)==true;
        internal string AuditFocusInfo()
        {
            var control=FocusManager.GetFocusedElement(XamlRoot);
            return ReferenceEquals(control,AuditGameButton(true))?"history":ReferenceEquals(control,AuditGameButton(false))?"profiles":control is Button b?"button "+b.Name+" "+b.CommandParameter:control?.GetType().Name??"none";
        }
        internal bool AuditSearchPosition()
        {
            var buttons = CategoryRail.Children.OfType<Button>().ToList();
            return buttons.Count > 1 && buttons[0] == FindSettingButton
                && FindSettingButton.IsEnabled && FindSettingButton.ActualHeight > 0
                && AuditCanFocus(FindSettingButton)
                && FindSettingButton.TransformToVisual(buttons[1]).TransformPoint(default).Y <= -FindSettingButton.ActualHeight + 1;
        }
        internal bool AuditLayout(Button a, Button b)
        {
            bool size(Button row)=>row.ActualWidth>0 && row.ActualHeight>0 && ((Grid)row.Content).Children.OfType<TextBlock>().All(text=>text.ActualWidth>0 && text.ActualHeight>0);
            return ActualHeight>0 && size(a) && size(b) && a.TransformToVisual(b).TransformPoint(default).Y<=-a.ActualHeight+1 && AuditCanFocus(a)&&AuditCanFocus(b);
        }
        internal Button? AuditPickerButton()
        {
            static Button? First(DependencyObject? root)
            {
                if(root is Button b)return b;
                if(root is null)return null;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                   if(First(VisualTreeHelper.GetChild(root,i)) is { } child)return child;
                return null;
            }
            return First(PickerList);
        }
    }
    internal sealed partial class PlayHistoryDialog
    {
        internal bool AuditCanFocus(ConsoleHomeView page)=>page.AuditCanFocus(_optIn);
        internal void AuditTrigger()=>GamepadNavigator.Invoke(_optIn);
    }
}
