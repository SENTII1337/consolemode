using ConsoleMode.Services;
using ConsoleMode.ViewModels;
using ConsoleMode.Models;
using ConsoleMode.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ConsoleMode
{
    public partial class App
    {
        internal static XamlRoot? ProbeRoot;
        private async Task RunAuditAsync()
        {
            var dir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
            var expected = Environment.GetEnvironmentVariable("CM_WINUI_PROBE");
            if (!string.Equals(dir, expected, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(AppPaths.ResolveExeDir(), dir, StringComparison.OrdinalIgnoreCase)
                || !dir.StartsWith(Path.Combine(Path.GetTempPath(), "CM-WinUI-"), StringComparison.OrdinalIgnoreCase)
                || !File.Exists(Path.Combine(dir, ".probe-ready"))
                || File.Exists(Path.Combine(dir, "ConsoleMode.installed"))
                || Directory.Exists(Path.Combine(dir, "ConsoleMode_Data")))
            {
                Exit();
                return;
            }
            var dest = Path.Combine(dir, "audit.out");
            void Report(string line) => File.AppendAllText(dest, line + Environment.NewLine);
            try
            {
                if (!AppPaths.ResolveDataDir(dir).StartsWith(Path.Combine(dir, "ConsoleMode_Data") + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase)) throw new Exception("Wrong output path");
                AppPaths.Initialize();
                if (!AppPaths.DataDir.StartsWith(Path.Combine(AppPaths.ResolveExeDir(),"ConsoleMode_Data")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new Exception("Wrong data path");
                _=ConfigService.Read();
                var host = new Microsoft.UI.Xaml.Window();
                host.AppWindow.IsShownInSwitchers = false;
                host.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(-27000, -26000, 1400, 900));
                var initial = new Grid();
                var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                initial.Loaded += (_, _) => loaded.TrySetResult();
                host.Content = initial;
                host.AppWindow.Show(false);
                await loaded.Task.WaitAsync(TimeSpan.FromSeconds(8));
                ProbeRoot = initial.XamlRoot ?? throw new Exception("No initial XAML root");
                ViewModel = new MainViewModel();
                await ViewModel.AuditAsync(Report);
                await ViewModel.AuditLayoutAsync(host,Report);
                Report("DONE"); GC.KeepAlive(host);
            }
            catch(Exception e){Report("ERROR: "+e);}
            Exit();
        }
    }
}
namespace ConsoleMode.ViewModels
{
    public partial class MainViewModel
    {
        private bool _denyWrite;
        private Func<ContentDialog,ContentDialogResult>? _dialogAction;
        private int _dialogs;
        private Action? _onEnumerate;
        internal async Task AuditAsync(Action<string> report)
        {
            var failures=0;
            void Check(bool success, string label)
            {
                report((success?"PASS ":"FAIL ")+label);
                if(!success) failures++;
            }
            void Prepare(AppConfig c)
            {
                c.InterfaceSounds=false;
                c.CheckUpdates=false;
                Apply(new LoadResult(new ConfigRead(c), [new LoadedMonitor(new MonitorInfo {
                    Name="DISPLAY1", MonitorName="Screen", WindowsDisplayNumber=1, IsPrimary=true, IsActive=true,
                    Width=1920, Height=1080, LeftTop="0, 0" }, [])], [], default, new RtssStatus("FakePath", "1.0", false, false), null));
            }
            void Menu(bool on, bool native)
            {
                Engine.State.NativeMenuSession=native;
                Engine.State.FullscreenMode=native?ConsoleMenuSession.Mode:"bigPicture";
                Engine.State.IsActive=on;
                // Simulate session state without starting polling, artwork or the session hint.
#pragma warning disable MVVMTK0034
                _isConsoleActive=on;
#pragma warning restore MVVMTK0034
                OnPropertyChanged(nameof(IsConsoleActive));
                OnPropertyChanged(nameof(IsIdle));
                OnPropertyChanged(nameof(ShowActiveSession));
                NotifyStartState();
            }
            static StackPanel Body(ContentDialog d)=> (StackPanel)((ScrollViewer)d.Content).Content;
            static CheckBox Toggle(ContentDialog d)=>Body(d).Children.OfType<CheckBox>().Single();
            const ContentDialogResult yes=ContentDialogResult.Primary, remove=ContentDialogResult.Secondary, cancel=ContentDialogResult.None;
            var config=new AppConfig { AppLanguage="pl-PL", FullscreenMode="playnite", SetupWizardDone=true, Library = new() {
                StartPage="favorites", Favorites=["steam:42"], Shortcuts=[new("Test","steam://run/42")], Sort="favorites" } };
            Prepare(config);
            SelectStartPage();
            Check(IsHomeTab && !StepConsoleTab(-1) && StepConsoleTab(1) && IsSessionTab && StepConsoleTab(1) && IsSystemTab && !StepConsoleTab(1),"three tab controller traversal and boundaries");
            SelectConsoleTabCommand.Execute("3");
            Check(IsSystemTab && ConsoleTabIndex==2, "obsolete tab index ignored");
            SystemCategory=1;
            var page=new ConsoleHomeView();
            page.AuditInit();
            Check(page.AuditTabs(), "XAML tab targets 0 1 2");
            foreach(var language in new[]{"en-US","pt-BR","es-ES","de-DE","fr-FR","ru-RU","pl-PL"})
            {
                LocalizationService.SetLanguage(language);
                var rows=page.AuditRows();
                var titles=new[]{"GameProfilesCard","PlayHistoryTitle"}.Select(k=>LocalizationService.Get(k)).ToArray();
                var found=rows.Where(x=>x.Category==1&&titles.Contains(x.Label.Title)).ToList();
                Check(found.Count==2 && found.All(x=>x.Row.IsEnabled && ((Button)x.Row).Command?.CanExecute(null)==true &&
                    new ConsoleSearch(x.Label.Title).Results(rows.Select(r=>r.Label))[0].Title==x.Label.Title),language+" rows localized, enabled and searchable");
            }
            var search=new ConsoleSearchDialog(page.AuditRows().Select(r=>r.Label).ToArray());
            search.AuditTyping(Check);
            Check(GameSettingsAvailable && !HistoryEnabled && page.AuditHistoryText()==OnOff(false),"history starts disabled");
            _dialogAction=d=>{Check(string.Equals((string)d.Content,LocalizationService.Get("GameProfilesDescription")), "empty profile guidance");return cancel;};
            await OpenGameProfilesCommand.ExecuteAsync(null);
            Check(!IsPickerOpen && _dialogs==1, "empty profile command opens guidance once");
            config.GameProfiles=[new() { SteamAppId=42, Name="Twin", Hdr=false, FpsLimit=0, AudioDeviceId="absent", AudioDeviceName="Audio test", LaunchArguments="-saved",
                 Mode=new SavedDisplayMode {Width=3840,Height=2160,Frequency=120} },new() { SteamAppId=7,Name="Twin",FpsLimit=90 }];
            Prepare(config);
            Check(TrySave(BuildConfig()),"write synthetic settings");
            async Task Edit(int id)
            {
                await OpenGameProfilesCommand.ExecuteAsync(null);
                if(!IsPickerOpen) throw new Exception("picker closed");
                var item=PickerOptions.Single(r=>r.ProfileChoice?.Saved.SteamAppId==id);
                await PickOptionCommand.ExecuteAsync(item);
            }
            _dialogAction=d=>{var p=((GameProfileDialog)d).Profile();
                Check(p is {SteamAppId:42,Hdr:false,FpsLimit:0,AudioDeviceId:"absent",Mode:{Width:3840,Height:2160,Frequency:120},LaunchArguments:"-saved"},"offline hardware and explicit off/zero roundtrip");
                Check(Body(d).Children.OfType<ComboBox>().Count()==5,"five settings in editor");
                return cancel;};
            await Edit(42);
            Check(PickerOptions.Select(i=>i.Text).Distinct().Count()==2 && !IsPickerOpen && ConfigService.Read().Settings.GameProfiles.Count==2,"cancel duplicate names keeps data");
            string? firstTitle=null,secondTitle=null;
            _dialogAction=d=>{firstTitle=d.Title?.ToString();return cancel;};
            await Edit(42);
            _dialogAction=d=>{secondTitle=d.Title?.ToString();return cancel;};
            await Edit(7);
            Check(firstTitle!=secondTitle && firstTitle?.Contains("42")==true && secondTitle?.Contains("7")==true, "editor identifies duplicate names, even with the same settings");
            var before=_dialogs;
            _dialogAction=d=>{if(d is GameProfileDialog)return remove; Check(d.DefaultButton==ContentDialogButton.Close, "safe delete default");return cancel;};
            await Edit(7);
            Check(_dialogs==before+2 && _gameProfiles.Count==2 && ConfigService.Read().Settings.GameProfiles.Count==2,"cancel delete leaves both profiles");
            _dialogAction=d=>{var hdr=Body(d).Children.OfType<ComboBox>().ElementAt(2);hdr.SelectedIndex=0;return yes;};
            _denyWrite=true;
            await Edit(42);
            _denyWrite=false;
            Check(_gameProfiles.Single(p=>p.SteamAppId==42).Hdr==false && ConfigService.Read().Settings.GameProfiles.Single(p=>p.SteamAppId==42).Hdr==false, "denied write keeps disk and profile in sync");
            await Edit(42);
            var edited=ConfigService.Read().Settings.GameProfiles.Single(p=>p.SteamAppId==42);
            Check(edited is { Hdr:null, FpsLimit:0, LaunchArguments:"-saved", AudioDeviceId:"absent",Mode:{Frequency:120} },"editor clears only HDR");
            Check(ConfigService.Read().Settings.GameProfiles.Single(p=>p.SteamAppId==7).FpsLimit==90,"other profile untouched");
            _dialogAction=d=>{var fps=Body(d).Children.OfType<ComboBox>().Last();fps.SelectedIndex=0;return yes;};
            before=_dialogs;
            _onEnumerate=()=>LoadGameProfiles(_gameProfiles);
            await Edit(42);
            _onEnumerate=null;
            Check(_dialogs==before && _gameProfiles.Single(p=>p.SteamAppId==42).FpsLimit==0,"late device read ignored on source refresh");
            _dialogAction=d=>{LoadGameProfiles(_gameProfiles);return remove;};
            await Edit(42);
            Check(_dialogs==before+1 && _gameProfiles.Count==2,"stale profile does not reach delete");
            _dialogAction=d=>{Toggle(d).IsChecked=true;return cancel;};
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(!HistoryEnabled && !ConfigService.Read().Settings.Library.HistoryEnabled,"cancel history leaves toggle off");
            _dialogAction=d=>{Toggle(d).IsChecked=true;return yes;};
            _denyWrite=true;
            await OpenHistoryCommand.ExecuteAsync(null);
            _denyWrite=false;
            Check(!HistoryEnabled&&!ConfigService.Read().Settings.Library.HistoryEnabled,"denied write leaves history unchanged");
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(HistoryEnabled && page.AuditHistoryText()==OnOff(true) && ConfigService.Read().Settings.Library.HistoryEnabled, "toggle enables history and updates bound row");
            var fromDisk=ConfigService.Read().Settings;
            Check(fromDisk.Library is {StartPage:"home",Favorites.Count:1,Shortcuts.Count:1,Sort:"favorites"} && fromDisk.FullscreenMode=="playnite","editing preserves legacy preferences and default launcher");
            Prepare(fromDisk);
            SelectStartPage();
            Check(IsHomeTab && HistoryEnabled && _gameProfiles.Count==2,"restart keeps history and profiles on Home");
            before=_dialogs;
            await OpenHistoryCommand.ExecuteAsync(null);
            await OpenGameProfilesCommand.ExecuteAsync(null);
            Check(_dialogs==before&&!IsPickerOpen,"stale commands on Home do nothing");
            ConsoleTabIndex=2;
            SystemCategory=1;
            Menu(true,false);
            await OpenGameProfilesCommand.ExecuteAsync(null);
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(_dialogs==before&&!IsPickerOpen,"normal active session blocks game settings");
            Menu(true,true);
            Check(page.AuditRows().Count(r=>r.Category==1&&r.Row is Button b&&(b.Command==OpenHistoryCommand||b.Command==OpenGameProfilesCommand))==2,"native TV menu exposes both commands");
            Engine.History.Configure(true);
            _dialogAction=d=>{Toggle(d).IsChecked=false;return yes;};
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(!Engine.History.Enabled&&!HistoryEnabled&&!ConfigService.Read().Settings.Library.HistoryEnabled,"native mode updates live history on successful save");
            _dialogAction=d=>d is GameProfileDialog?remove:yes;
            await Edit(7);
            Check(Engine.State.GameProfiles.Count==1 &&_gameProfiles.Single().SteamAppId==42 &&ConfigService.Read().Settings.GameProfiles.Single().SteamAppId==42,"native mode confirms delete of correct twin");
            Menu(false,false);
            Check(GameSettingsAvailable && page.AuditHistoryText()==OnOff(false),"desktop return restores state");
            var h=Engine.History;
            h.Configure(true);
            h.Clear();
            for(int i=1;i<=5;i++)
            {
                h.Observe(GameKey.Steam(i),i*10000,1700000000+i*10,_=>"Lab "+i,null);
                h.Observe(GameKey.Steam(i),i*10000+3000,1700000003+i*10,_=>"Lab "+i,null);
            }
            h.Stop();
            Check(h.Read().Length==5,"record five synthetic sessions");
            _dialogAction=d=>{
                if(d is PlayHistoryDialog hist && hist.AuditPick()) return cancel;
                return d is PlayHistoryDialog ?cancel:yes;
            };
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(h.Read().Length==4 && !h.Read().Any(r=>r.Key=="steam:1"),"delete single entry on second page");
            bool skip=false;
            _dialogAction=d=>{if(d is PlayHistoryDialog){if(skip)return cancel;skip=true;return remove;} return cancel;};
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(h.Read().Length==4,"cancel history clear");
            _dialogAction=d=>d is PlayHistoryDialog ? h.Read().Length>0?remove:cancel : yes;
            await OpenHistoryCommand.ExecuteAsync(null);
            Check(h.Read().Length==0 && ConfigService.Read().Settings.GameProfiles.Single().SteamAppId==42, "history clear leaves profiles intact");
            report($"FAILURES {failures}");
        }
    }
}
namespace ConsoleMode.Views
{
    public sealed partial class ConsoleHomeView
    {
        internal void AuditInit()=>Bindings.Initialize();
        internal bool AuditTabs()=>TabBar.Children.OfType<Button>().Select(b=>b.CommandParameter as string).SequenceEqual(new[]{"0","1","2"});
        internal List<(SearchEntry Label,int Category,Control Row)> AuditRows(){Bindings.Update();return SearchableSettings();}
        internal string AuditHistoryText()=>((Grid)SystemSection1.Children.OfType<Button>().Single(b=>b.Command==ViewModel.OpenHistoryCommand).Content).Children.OfType<TextBlock>().Last().Text;
    }
    internal sealed partial class ConsoleSearchDialog
    {
        internal void AuditTyping(Action<bool,string> check)
        {
            _input.Text="HXR"; _input.Select(1,1); Append("D");
            check(_input.Text=="HDR" && _input.SelectionStart==2, "screen keyboard replaces selected text");
            _input.Text="ABCD"; _input.Select(2,0); Backspace();
            check(_input.Text=="ACD" && _input.SelectionStart==1,"screen keyboard deletes before caret");
        }
    }
    internal sealed partial class PlayHistoryDialog
    {
        internal bool AuditPick()
        {
            if(_entries.Count!=5)return false;
            Render(1);
            if(Page!=1)throw new Exception("no page 2");
            Deletion=_entries[4];return true;
        }
    }
}
