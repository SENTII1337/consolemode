using System.Text.Json;
using System.Text.Json.Serialization;
using ConsoleMode.Services;

namespace ConsoleMode.Models;

public sealed class AppConfig
{
    /// <summary>2 = monitor fields hold <see cref="MonitorInfo.StableId"/>; 0/1 = GDI names (\\.\DISPLAYn).</summary>
    public int Version { get; set; }
    /// <summary>
    /// Settings this version doesn't have: the Legacy build's (which interface it shows, its tour) or a newer
    /// version's. Kept as they came and saved back, so switching between builds loses nothing on either side.
    /// </summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? OtherSettings { get; set; }
    /// <summary>Empty until the user (or the installer) picks one; the app then follows Windows.</summary>
    public string AppLanguage { get; set; } = "";
    public string FocusMonitor { get; set; } = "";
    /// <summary>An intentionally empty role must not trigger first-run display selection on reload.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FocusMonitorCleared { get; set; }
    public List<string> HideMonitors { get; set; } = [];
    public string HideStrategy { get; set; } = "disconnect";
    public string FullscreenMode { get; set; } = "bigPicture";

    /// <summary>Playnite folder or exe chosen by the user (portable installs); empty = auto-detect.</summary>
    public string RtssPath { get; set; } = "";
    public string PlaynitePath { get; set; } = "";

    /// <summary>"customApp" mode: the exe to launch, its optional arguments, and an optional process to
    /// watch instead of it (for launcher stubs that hand off to another process). Always the custom app
    /// selected in CustomApps (kept here for the engine and for older versions reading this file).</summary>
    public string CustomAppPath { get; set; } = "";
    public string CustomAppWorkingDirectory { get; set; } = "";
    public bool CustomAppLauncherMouse { get; set; }
    public bool SteamLauncherMouse { get; set; } = true;
    public string CustomAppArguments { get; set; } = "";
    public string CustomAppWatchProcess { get; set; } = "";

    /// <summary>Every custom app, each a tile on Home; CustomAppId is the selected one (CustomApp.Selected).</summary>
    public List<CustomAppEntry> CustomApps { get; set; } = [];
    public LibraryPreferences Library { get; set; } = new();
    public string CustomAppId { get; set; } = "";
    public string AudioDeviceId { get; set; } = "";
    public string AudioDeviceName { get; set; } = "";
    public bool AudioAutoSwitch { get; set; }
    public int FpsLimit { get; set; }
    /// <summary>RtssOverlay style: "external" | "off" | "compact" (FPS only) | "stats" | "detailed" | "custom". Applied over the game during a session.</summary>
    public string FpsOverlay { get; set; } = RtssOverlay.External;
    public FpsOverlayLayout FpsOverlayLayout { get; set; } = new();
    public Dictionary<string, SavedDisplayMode> MonitorModes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool HdrEnable { get; set; }
    public bool VrrEnable { get; set; }
    public bool LowResourceMode { get; set; }
    public string? SessionPowerPlan { get; set; }
    /// <summary>Quiet Windows notifications during the prepared game session, then restore the previous profile.</summary>
    public bool FocusModeEnabled { get; set; } = true;
    /// <summary>"auto" | "xbox" | "playstation": which controller symbols to show in the console UI.</summary>
    public string ControllerLayout { get; set; } = "auto";

    /// <summary>
    /// The console interface's first-run tour was finished or skipped. A new flag, not the desktop interface's old
    /// TourDone: everyone sees this tour once, since the interface they knew is gone.
    /// </summary>
    public bool ConsoleTourDone { get; set; }

    /// <summary>The first-run display/TV wizard was finished or explicitly skipped.</summary>
    public bool SetupWizardDone { get; set; }

    /// <summary>The session menu's tour was taken, finished or declined: it is no longer offered when the menu opens.</summary>
    public bool SessionMenuTourDone { get; set; }

    /// <summary>
    /// Game screen + mode the user confirmed they can see ("id|WxH@Hz"). A different setup
    /// asks for confirmation on the TV before launching, and rolls back if nobody answers.
    /// </summary>
    public string ConfirmedSetup { get; set; } = "";

    /// <summary>Look for new GitHub releases on startup.</summary>
    public bool CheckUpdates { get; set; } = true;
    /// <summary>Also offer alpha/beta releases (Settings → Receive test versions).</summary>
    public bool BetaUpdates { get; set; }

    /// <summary>
    /// Controller shortcuts the user picked, as XInput button bits (see ControllerShortcuts);
    /// 0 = not set. Only ConfigStore initializes the menu on a real first run.
    /// Home: from the tray, enters console mode. Menu: in a session, opens the menu over the
    /// game. Exit: in a session, goes back to the PC.
    /// </summary>
    public int HomeShortcut { get; set; }
    /// <summary>"start" preserves the original Home shortcut; "show" opens the Console Mode menu.</summary>
    public string HomeShortcutAction { get; set; } = "start";
    public int MenuShortcut { get; set; }
    /// <summary>Separate from the tour: older profiles persisted both skipped and disabled as zero.</summary>
    public bool MenuShortcutOffered { get; set; }
    public int ExitShortcut { get; set; }
    /// <summary>
    /// Opens Windows' Task View (Win + Tab), driven with the controller; 0 = turned off. Set from the start to
    /// Select + X (Back | X), also for a config from before it existed; one that collides with another shortcut is dropped.
    /// </summary>
    public int TaskViewShortcut { get; set; } = 0x0020 | 0x4000;

    /// <summary>
    /// A PlayStation controller drives Task View opened from the shortcut (Windows already does it for Xbox ones).
    /// Off for whoever has a tool that makes the pad an Xbox one too (DS4Windows, Steam), where moves would repeat.
    /// </summary>
    public bool TaskViewPlayStation { get; set; } = true;

    /// <summary>How many times the Task View shortcut showed how to drive it before opening (it stops after a few).</summary>
    public int TaskViewHintsShown { get; set; }

    /// <summary>The shortcuts setup (first run of the version that made them configurable) was finished or skipped.</summary>
    public bool ShortcutsOnboardingDone { get; set; }

    /// <summary>A short press of the Guide button is enough (Game Bar's own shortcut is turned off).</summary>
    public bool HomeButtonShortPress { get; set; }
    /// <summary>Guide: one tap for Steam, two taps for this window, five seconds for the session overlay.</summary>
    public bool GuideButtonGestures { get; set; } = true;

    /// <summary>
    /// Going back to the PC closes Steam's client window to the tray, unless a game is running.
    /// Big Picture itself is always closed.
    /// </summary>
    public bool CloseSteamOnRestore { get; set; } = true;

    /// <summary>Put the desktop icons back where they were after the session (issue #30).</summary>
    public bool RestoreDesktopIcons { get; set; } = true;

    /// <summary>Hide the desktop icons while the session runs and show them again after it (issue #210). Off by default.</summary>
    public bool HideDesktopIcons { get; set; }

    /// <summary>Move the mouse pointer to a corner of the game screen once the launcher is up, and back afterwards (issue #172).</summary>
    public bool ParkPointer { get; set; } = true;

    /// <summary>Enter console mode when a controller connects while the app is in the tray.</summary>
    public bool AutoStartOnController { get; set; }

    /// <summary>Sounds for moving, picking and going back in the console interface.</summary>
    public bool InterfaceSounds { get; set; } = true;

    /// <summary>The opening with the logo and a loading bar when the app opens (BootIntro).</summary>
    public bool IntroAnimation { get; set; } = true;

    /// <summary>The opening's sound; has its own switch, apart from the interface sounds.</summary>
    public bool IntroSound { get; set; } = true;

    /// <summary>
    /// "console" (the app's own), "x360" or "ps4": the opening's style, once picked in System → App. Null while never
    /// picked: the app's own then, with the console-inspired ones now and then as a surprise (BootIntro.PickForOpening).
    /// </summary>
    public string? IntroStyle { get; set; }

    /// <summary>Minimizing the main window hides it in the tray instead of leaving it on the taskbar.</summary>
    public bool MinimizeToTray { get; set; }

    /// <summary>The menu shortcut also opens the Session menu outside console mode (the tray and consolemode://menu always do).</summary>
    public bool MenuOutsideSession { get; set; } = true;

    /// <summary>Console background: "auto" (the built-in wallpaper), "covers" (of the installed Steam games), "gradient" or "image".</summary>
    public string ConsoleBackground { get; set; } = "auto";

    /// <summary>The picture used when the background is "image".</summary>
    public string ConsoleBackgroundImage { get; set; } = "";

    /// <summary>A version the user chose to skip; newer ones are still announced.</summary>
    public string SkippedUpdateVersion { get; set; } = "";

    /// <summary>Turning the TV on / to the PC's input when console mode starts (issue #75).</summary>
    public TvControlConfig Tv { get; set; } = new();

    /// <summary>Settings for a Steam game or explicitly watched executable during a session.</summary>
    public List<GameProfile> GameProfiles { get; set; } = [];

    /// <summary>
    /// A copy with other monitor fields and every other setting as it is here. A copy, not a field-by-field
    /// rebuild: a setting added later is carried along without anyone having to remember it.
    /// </summary>
    public AppConfig WithMonitors(string focusMonitor, List<string> hideMonitors, Dictionary<string, SavedDisplayMode> monitorModes)
    {
        var copy = (AppConfig)MemberwiseClone();
        copy.FocusMonitor = focusMonitor;
        if (!string.IsNullOrWhiteSpace(focusMonitor)) copy.FocusMonitorCleared = false;
        copy.HideMonitors = hideMonitors;
        copy.MonitorModes = monitorModes;
        return copy;
    }

    [JsonIgnore]
    public string SetupKey =>
        $"{FocusMonitor}|{(MonitorModes.TryGetValue(FocusMonitor, out var mode) ? mode.Key : "current")}"
        + (HdrEnable ? "|hdr" : "") + (VrrEnable ? "|vrr" : "");

    internal AppConfig ForLauncher(string mode)
    {
        var copy = (AppConfig)MemberwiseClone();
        copy.FullscreenMode = mode;
        return copy;
    }
}

public sealed record SamsungTvOptions(int WakeAttempts = 1, int ConfirmationSeconds = 0,
    int HdmiOverride = 0, bool StandbyAfterWake = false);

public enum SamsungStage { None, WakeSent, Identified, RemoteReady, PowerConfirmed, InputConfirmed }

public sealed class TvControlConfig
{
    public const string None = "none";
    public const string AndroidTv = "androidTv";
    public const string Samsung = "samsungWol";

    /// <summary>Optional IP Remote endpoint; separate from Android settings.</summary>
    public string SamsungHost { get; set; } = "";

    /// <summary>Opaque Samsung identity used to recover the TV after DHCP/interface changes.</summary>
    public string SamsungDeviceId { get; set; } = "";

    /// <summary>Per device, keyed by a hash of the stable TV identity. Zero means automatic.</summary>
    public Dictionary<string, SamsungTvOptions> SamsungProfiles { get; set; } = new();
    [JsonIgnore] internal ConsoleMode.Services.Tv.SamsungWakeProof? SamsungWake { get; set; }
    [JsonIgnore] public SamsungStage SamsungProgress { get; set; }
    [JsonIgnore] public int SamsungAttemptsSent { get; set; }
    [JsonIgnore] public string SamsungMonitorId { get; set; } = "";
    [JsonIgnore] public int? SamsungDetectedInput { get; set; }
    [JsonIgnore] public bool SamsungConnectionUpdated { get; set; }

    /// <summary>"none" | "androidTv" | "samsungWol".</summary>
    public string Provider { get; set; } = None;

    /// <summary>The TV's IP address or host name, optionally with ":port".</summary>
    public string Host { get; set; } = "";

    /// <summary>For Wake-on-LAN; required for Samsung, optional for Android TV.</summary>
    public string MacAddress { get; set; } = "";

    /// <summary>Only inactive providers use these slots. The active address stays in MacAddress.</summary>
    public string? SamsungMacAddress { get; set; }
    public string? AndroidMacAddress { get; set; }

    /// <summary>HDMI input the PC is plugged into (1-4).</summary>
    public int HdmiInput { get; set; } = 1;

    /// <summary>Android TV: shell command that switches to the PC's input, for TVs that ignore the HDMI key codes.</summary>
    public string InputCommand { get; set; } = "";

    /// <summary>Put the TV in standby after the desk is restored. Off by default.</summary>
    public bool TurnOffOnRestore { get; set; }

    /// <summary>Android TV: shell command sent when the desk is back, before standby (Home screen, another input…).</summary>
    public string RestoreCommand { get; set; } = "";

    /// <summary>Something to send the TV when going back to the PC.</summary>
    [JsonIgnore]
    public bool HasRestoreStep => Provider == Samsung ? SamsungWake is { Armed: true }
        : TurnOffOnRestore || !string.IsNullOrWhiteSpace(RestoreCommand);

    [JsonIgnore]
    public bool IsEnabled => !string.IsNullOrWhiteSpace(Provider) && Provider != None;
}

/// <summary>
/// One game's own settings, saved from the session menu while it runs. Every field left empty keeps
/// the session's value. Applied when the game starts, undone when it closes.
/// </summary>
public sealed class GameProfile
{
    public int SteamAppId { get; set; }
    /// <summary>SHA-256 of a watched executable's normalized path. Absent for Steam games.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExecutableId { get; set; }
    /// <summary>Local library launches only. Null keeps the launcher's existing defaults.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LaunchArguments { get; set; }
    public string Name { get; set; } = "";
    public SavedDisplayMode? Mode { get; set; }
    public bool? Hdr { get; set; }
    /// <summary>0 = no limit; null = leave the session's.</summary>
    public int? FpsLimit { get; set; }
    public string? AudioDeviceId { get; set; }
    public string? AudioDeviceName { get; set; }
}

/// <summary>What the game screen looked like when a game started, to go back to when it closes.</summary>
public sealed class GameBaseline
{
    public SavedDisplayMode? Mode { get; set; }
    public bool? Hdr { get; set; }
    public int FpsLimit { get; set; }
    public bool HadSessionLimit { get; set; }
    public string? AudioDeviceId { get; set; }
    public AudioDefaults? AudioDefaults { get; set; }
    internal ProfileFields Overrides { get; set; }
    internal SavedDisplayMode? AppliedMode { get; set; }
    internal bool? AppliedHdr { get; set; }
    internal int? AppliedLimit { get; set; }
    internal string? AppliedOutput { get; set; }
}

public sealed class SavedDisplayMode
{
    public int Width { get; set; }
    public int Height { get; set; }
    public int Frequency { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DisplayRate? ExactRate { get; set; }
    [JsonIgnore] public string RateText => DisplayRate.Label(Frequency, ExactRate);
    [JsonIgnore] public string Key => $"{Width}x{Height}@{DisplayRate.Key(Frequency, ExactRate)}";
    [JsonIgnore] public string Label => Width > 0 ? $"{Width} × {Height} @ {RateText} Hz" : $"{RateText} Hz";

    internal static SavedDisplayMode From(LayoutEntry mode) => new()
    {
        Width = mode.Width, Height = mode.Height, Frequency = mode.Frequency, ExactRate = mode.ExactRate
    };
}

public sealed class MonitorInfo
{
    internal bool IsSavedOnly { get; init; }
    internal LayoutEntry? ActiveLayout { get; init; }
    internal string DevicePath { get; init; } = "";
    public string Name { get; set; } = "";
    public int WindowsDisplayNumber { get; set; }
    public string Resolution { get; set; } = "N/A";
    public string MaximumResolution { get; set; } = "";
    public int MaxWidth { get; set; }
    public int MaxHeight { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Frequency { get; set; } = "";
    public string Colors { get; set; } = "";
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; }
    public bool IsDisconnected { get; set; }
    public string MonitorName { get; set; } = "";
    public string ShortId { get; set; } = "";
    public string MonitorId { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public int? HdmiInput { get; set; }
    public string LeftTop { get; set; } = "";

    /// <summary>
    /// Survives Windows renumbering \\.\DISPLAYn when a screen is disabled and re-enabled.
    /// </summary>
    public string StableId =>
        !string.IsNullOrWhiteSpace(MonitorId) ? MonitorId
        : !string.IsNullOrWhiteSpace(ShortId) ? $"{ShortId}#{SerialNumber}"
        : Name;

    public bool Matches(string idOrName) =>
        !string.IsNullOrWhiteSpace(idOrName) &&
        (string.Equals(StableId, idOrName, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(Name, idOrName, StringComparison.OrdinalIgnoreCase));

    public string FriendlyName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(MonitorName)) return MonitorName;
            if (ShortId.Length >= 3)
            {
                var vendor = PnpVendors.GetValueOrDefault(ShortId[..3]) ?? ShortId[..3];
                return $"{vendor} ({ShortId})";
            }
            return Name.Replace(@"\\.\", "");
        }
    }

    public string ResolutionText
    {
        get
        {
            var w = Width > 0 ? Width : MaxWidth;
            var h = Height > 0 ? Height : MaxHeight;
            if (w <= 0 || h <= 0) return "";
            var hz = int.TryParse(Frequency, out var f) && f > 0 ? $" @ {DisplayRate.Label(f, ActiveLayout?.ExactRate)} Hz" : "";
            return $"{w} × {h}{hz}";
        }
    }

    public string DisplayTitle
    {
        get
        {
            // WindowsDisplayNumber is CSV order, not the number Windows shows in "Identify".
            var status = IsActive ? "" : $"  ·  {LocalizationService.Get("MonitorOff")}";
            return $"{FriendlyName}{status}";
        }
    }

    private static readonly Dictionary<string, string> PnpVendors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ACR"] = "Acer", ["AOC"] = "AOC", ["AUS"] = "ASUS", ["BNQ"] = "BenQ", ["DEL"] = "Dell",
        ["GSM"] = "LG", ["HWP"] = "HP", ["LEN"] = "Lenovo", ["MSI"] = "MSI", ["PHL"] = "Philips",
        ["SAM"] = "Samsung", ["SNY"] = "Sony", ["TCL"] = "TCL", ["VSC"] = "ViewSonic", ["GBT"] = "Gigabyte",
        ["HSD"] = "HannStar", ["IVM"] = "iiyama", ["XMI"] = "Xiaomi", ["HIS"] = "Hisense", ["PHI"] = "Philips"
    };
}

public sealed class AudioDevice
{
    public string Name { get; set; } = "";
    public string FriendlyId { get; set; } = "";
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
}

public sealed class DisplayModeOption : System.ComponentModel.INotifyPropertyChanged
{
    private string _text = "";

    public int Width { get; set; }
    public int Height { get; set; }
    public int Frequency { get; set; }
    public int BitsPerPel { get; set; }
    public DisplayRate? ExactRate { get; set; }
    public string Key { get; set; } = "";
    public bool UseCurrent { get; set; }

    /// <summary>
    /// Catalog key of the whole label (the "don't change" entry) or of the suffix such as
    /// " (cache)"; lets <see cref="RefreshText"/> follow a language switch.
    /// </summary>
    public string? TextKey { get; set; }

    public string Text
    {
        get => _text;
        set
        {
            if (_text == value) return;
            _text = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Text)));
        }
    }

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Rebuilds <see cref="Text"/> in the current app language.</summary>
    public DisplayModeOption RefreshText()
    {
        if (UseCurrent)
        {
            if (TextKey is not null) Text = LocalizationService.Get(TextKey);
            return this;
        }
        var text = DisplayRate.Label(Frequency, ExactRate);
        var freq = Frequency > 0 ? $" @ {text} Hz" : "";
        var suffix = TextKey is null ? "" : LocalizationService.Get(TextKey);
        Text = Width == 0 && Height == 0 && Frequency > 0
            ? $"{text} Hz{suffix}" : $"{Width} x {Height}{freq}{suffix}";
        return this;
    }

    public override string ToString() => Text;
}

public sealed class ComboOption
{
    public string Text { get; set; } = "";
    public string Value { get; set; } = "";

    public override string ToString() => Text;
}

public sealed class RestoreResult
{
    public bool Success { get; set; } = true;
    public List<string> Issues { get; } = [];
}

public sealed class OperationResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
}

public sealed class ScreenRect
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

public sealed class ConsoleRuntimeState
{
    public bool IsActive { get; set; }
    /// <summary>TV control used for this session, for the optional standby on restore.</summary>
    public TvControlConfig? Tv { get; set; }
    public bool ShouldExit { get; set; }
    public bool RestoreInProgress { get; set; }
    public bool SteamMoved { get; set; }
    public int MoveCount { get; set; }
    public bool HasAppeared { get; set; }
    /// <summary>The native Console Mode menu owns this session between external launchers.</summary>
    public bool NativeMenuSession { get; set; }
    public bool ModeLaunched { get; set; }
    public DateTime? LaunchTime { get; set; }
    public int AbsenceCount { get; set; }
    public string? FocusMonitor { get; set; }
    public ScreenRect? FocusMonitorRect { get; set; }
    /// <summary>The selected device, independent of its current Windows display number.</summary>
    public string? FocusMonitorId { get; set; }
    public string? OriginalPrimary { get; set; }
    public bool FocusWasInactive { get; set; }
    public List<string> HideMonitors { get; set; } = [];
    public string HideStrategy { get; set; } = "disconnect";
    public string FullscreenMode { get; set; } = "bigPicture";
    public bool CloseSteamOnRestore { get; set; } = true;
    public string? AudioDeviceId { get; set; }
    public bool AudioAutoSwitch { get; set; }
    public nint CachedBigPictureHandle { get; set; }
    public uint CachedLauncherProcessId { get; set; }
    public long? PlayniteLastHiddenCheck { get; set; }
    public DateTime? PlayniteWindowMissingSince { get; set; }
    /// <summary>Playnite's big window last seen showing; it stays (hidden) while a game it started runs.</summary>
    public nint PlayniteWindow { get; set; }
    /// <summary>That window is put away for a game; only so the log says it once per game.</summary>
    public bool PlayniteWindowPutAway { get; set; }
    /// <summary>"customApp": the process name that keeps the session going, and when it went missing.</summary>
    public string CustomAppWatchName { get; set; } = "";
    public DateTime? CustomAppGoneSince { get; set; }
    public bool CustomAppTimeoutLogged { get; set; }
    /// <summary>The process started for the custom app, so a launcher that hands off to a child can be followed.</summary>
    public int? CustomAppLaunchPid { get; set; }
    /// <summary>Nobody named a process to watch: the app may follow the launched exe's child (CustomApp.HandOffTarget).</summary>
    public bool CustomAppFollowChildren { get; set; }
    public bool CustomAppHandedOff { get; set; }
    public nint CachedXboxHandle { get; set; }
    public bool BigPictureWatchActive { get; set; }
    public int FpsLimit { get; set; }
    public RtssBackup? RtssBackup { get; set; }
    public bool RtssLimitApplied { get; set; }
    public bool HdrApplied { get; set; }
    public string? HdrMonitor { get; set; }
    public bool VrrApplied { get; set; }
    /// <summary>The session menu turned off an HDR that was on before the session; Stop() turns it back on.</summary>
    public bool HdrTurnedOffByUser { get; set; }
    public DateTime? SessionStartedAt { get; set; }
    public string? BackupAudioId { get; set; }
    public AudioDefaults? BackupAudioDefaults { get; set; }
    /// <summary>The desktop icons read before the session; null when they aren't restored.</summary>
    public List<DesktopIcon>? DesktopIcons { get; set; }
    /// <summary>The session hid the desktop icons (they were showing): the restore shows them again.</summary>
    public bool DesktopIconsHidden { get; set; }
    /// <summary>JoyChromium was opened from the session menu this session (it goes back to a window with the desk).</summary>
    public bool JoyChromiumOpened { get; set; }
    /// <summary>Park the pointer this session; how many times it was parked, when, and where it was before.</summary>
    public bool ParkPointer { get; set; }
    public int PointerParks { get; set; }
    public DateTime? LastPointerPark { get; set; }
    public (int X, int Y)? PointerBefore { get; set; }
    /// <summary>Per-game profiles for this session; the session menu updates them as they are saved.</summary>
    public List<GameProfile> GameProfiles { get; set; } = [];
    /// <summary>The game running now, and the screen as it was when it started.</summary>
    internal GameKey RunningGame { get; set; } = GameKey.None;
    public int RunningGameId { get => RunningGame.SteamAppId; set => RunningGame = GameKey.Steam(value); }
    public GameBaseline? GameBaseline { get; set; }
    /// <summary>A profile changed the screen for the running game; it is undone when the game closes.</summary>
    public bool GameProfileApplied { get; set; }
}

public sealed class RtssBackup
{
    [JsonRequired] public int FramerateLimit { get; set; }
    [JsonRequired] public bool LimiterEnabled { get; set; }
    public string SavedAt { get; set; } = "";
}

public sealed class MonitorBackupMeta
{
    public string? OriginalPrimary { get; set; }
    public bool FocusWasInactive { get; set; }
    public string? FocusMonitor { get; set; }
    public List<string> HideMonitors { get; set; } = [];
    public string? HideStrategy { get; set; }
}

public sealed class MonitorRestoreContext
{
    public string? OriginalPrimary { get; set; }
    public bool FocusWasInactive { get; set; }
    public string? FocusMonitor { get; set; }
    public List<string> HideMonitors { get; set; } = [];
    public string HideStrategy { get; set; } = "disconnect";
}

/// <summary>One custom app ("customApp" launch mode): any .exe, with its arguments and the process that marks its end.</summary>
public sealed class CustomAppEntry
{
    public string Id { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = "";
    public string Name { get; set; } = "";
    public bool LauncherMouse { get; set; }
    public string WatchProcess { get; set; } = "";
}

public sealed class LibraryPreferences
{
    public List<string> Favorites { get; set; } = [];
    public List<GameShortcut> Shortcuts { get; set; } = [];
    public string Sort { get; set; } = "name";
    public string StartPage { get; set; } = "home";
    public bool HistoryEnabled { get; set; }
}

public sealed record GameShortcut(string Name, string Target);
