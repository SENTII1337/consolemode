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
            }
            finally
            {
                ActiveDialog?.Hide();
                win.Hide();_realDialogs=false;
            }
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
        internal async Task AuditScreenshotAsync()
        {
            var history=AuditGameButton(true);
            history.Focus(FocusState.Keyboard);
            history.StartBringIntoView();
            SettingsRows.ChangeView(null,SettingsRows.ScrollableHeight,null,true);
            UpdateLayout();
            await Task.Delay(480);
            Clip=new RectangleGeometry { Rect=new Windows.Foundation.Rect(0,0,ActualWidth,ActualHeight) };
            Root.Clip=new RectangleGeometry { Rect=new Windows.Foundation.Rect(0,0,Root.ActualWidth,Root.ActualHeight) };
            UpdateLayout();
            await Task.Delay(140);
            var bitmap=new RenderTargetBitmap();
            await bitmap.RenderAsync(this);
            var pixels=await bitmap.GetPixelsAsync();
            using var stream=File.Create(Path.Combine(AppContext.BaseDirectory,"settings-pl.png"));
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
