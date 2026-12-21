using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace ConsoleMode.Services;

/// <summary>Explicit, portable localization independent of the Windows display language.</summary>
public static class LocalizationService
{
    public const string PortugueseBrazil = "pt-BR";
    public const string EnglishUnitedStates = "en-US";
    public const string SpanishSpain = "es-ES";
    public const string GermanGermany = "de-DE";
    public const string FrenchFrance = "fr-FR";
    public const string RussianRussia = "ru-RU";
    public const string PolishPoland = "pl-PL";

    /// <summary>A UI language: its culture code and how it names itself in the language picker.</summary>
    public sealed record LanguageInfo(string Code, string NativeName);

    /// <summary>
    /// Every embedded catalog (Resources/Strings.{code}.json). To add one: drop the file in,
    /// embed it in ConsoleMode.csproj and the tests project, and list it here. English is the
    /// fallback for missing keys and for Windows languages we don't have.
    /// </summary>
    public static readonly IReadOnlyList<LanguageInfo> SupportedLanguages =
    [
        new(PortugueseBrazil, "Português (Brasil)"),
        new(EnglishUnitedStates, "English (United States)"),
        new(SpanishSpain, "Español"),
        new(GermanGermany, "Deutsch"),
        new(FrenchFrance, "Français"),
        new(RussianRussia, "Русский"),
        new(PolishPoland, "Polski")
    ];

    private static readonly TranslationCatalogs Catalogs = new(Load);

    private static string _language = PortugueseBrazil;

    public static string Language => _language;
    public static LocalizedStrings Texts { get; } = new();
    public static event EventHandler? LanguageChanged;

    public static bool SetLanguage(string? language)
    {
        var next = Normalize(language);
        if (string.Equals(_language, next, StringComparison.Ordinal)) return false;

        _language = next;
        Texts.NotifyAll();
        LanguageChanged?.Invoke(null, EventArgs.Empty);
        return true;
    }

    public static string Get(string key, params object?[] arguments)
    {
        var language = _language;
        var value = Catalogs.Lookup(language, key);
        return arguments.Length == 0
            ? value
            : string.Format(CultureInfo.GetCultureInfo(language), value, arguments);
    }

    public static IReadOnlyCollection<string> GetKeys(string language) =>
        Catalogs.Keys(Normalize(language));

    /// <summary>
    /// Language for this run: the saved choice wins, then the installer's language dialog,
    /// then the Windows display language (matched by language, so pt-PT → pt-BR, es-MX → es-ES;
    /// anything we don't have → en-US).
    /// </summary>
    public static string ResolveInitial(string? saved, string? installerChoice, string? windowsCulture)
    {
        if (!string.IsNullOrWhiteSpace(saved)) return Normalize(saved);
        if (!string.IsNullOrWhiteSpace(installerChoice)) return Normalize(installerChoice);
        return Normalize(windowsCulture);
    }

    /// <summary>Exact code, else the first catalog in the same language (by prefix), else English.</summary>
    public static string Normalize(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return EnglishUnitedStates;
        var exact = SupportedLanguages.FirstOrDefault(l => string.Equals(l.Code, language, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact.Code;
        var prefix = language.Split('-', '_')[0];
        var sameLanguage = SupportedLanguages.FirstOrDefault(l => l.Code.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase));
        return sameLanguage?.Code ?? EnglishUnitedStates;
    }

    private static IReadOnlyDictionary<string, string> Load(string language)
    {
        var name = $"ConsoleMode.Localization.Strings.{language}.json";
        using var stream = typeof(LocalizationService).Assembly.GetManifestResourceStream(name)
                          ?? throw new InvalidOperationException($"Localization resource '{name}' was not embedded.");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
               ?? throw new InvalidOperationException($"Localization resource '{name}' is empty or invalid.");
    }
}

// The tray usually needs a single language. UI and background readers can
// race on first use, but each immutable resource is decoded at most once.
internal sealed class TranslationCatalogs(Func<string, IReadOnlyDictionary<string, string>> load)
{
    private readonly Dictionary<string, Lazy<IReadOnlyDictionary<string, string>>> _catalogs =
        LocalizationService.SupportedLanguages.ToDictionary(l => l.Code,
            l => new Lazy<IReadOnlyDictionary<string, string>>(() => load(l.Code)), StringComparer.OrdinalIgnoreCase);

    internal string Lookup(string language, string key) =>
        _catalogs[language].Value.GetValueOrDefault(key)
        ?? _catalogs[LocalizationService.EnglishUnitedStates].Value.GetValueOrDefault(key)
        ?? _catalogs[LocalizationService.PortugueseBrazil].Value.GetValueOrDefault(key)
        ?? $"[{key}]";

    internal IReadOnlyCollection<string> Keys(string language) => _catalogs[language].Value.Keys.ToArray();
}

public sealed class LocalizedStrings : INotifyPropertyChanged
{
    public string StartCancelKey => LocalizationService.Get(nameof(StartCancelKey));
    public string SaveDiagnostics => LocalizationService.Get(nameof(SaveDiagnostics));
    public string LibraryTab => LocalizationService.Get(nameof(LibraryTab));
    public string LibrarySearch => LocalizationService.Get(nameof(LibrarySearch));
    public string LibraryRefresh => LocalizationService.Get(nameof(LibraryRefresh));
    public string LibraryPrevious => LocalizationService.Get(nameof(LibraryPrevious));
    public string LibraryNext => LocalizationService.Get(nameof(LibraryNext));
    public string LibraryEmptyText => LocalizationService.Get(nameof(LibraryEmptyText));
    public string LibraryAdd => LocalizationService.Get(nameof(LibraryAdd));
    public string Cancel => LocalizationService.Get(nameof(Cancel));
    public string TvSamsungAttempts => LocalizationService.Get(nameof(TvSamsungAttempts));
    public string TvSamsungWait => LocalizationService.Get(nameof(TvSamsungWait));
    public string TvSamsungOverride => LocalizationService.Get(nameof(TvSamsungOverride));
    public string TvSamsungStandby => LocalizationService.Get(nameof(TvSamsungStandby));
    public string TvSamsungStandbyHelp => LocalizationService.Get(nameof(TvSamsungStandbyHelp));
    public string PlayHistoryTitle => LocalizationService.Get(nameof(PlayHistoryTitle));
    public string StartPageTitle => LocalizationService.Get(nameof(StartPageTitle));
    public string StartPageHelp => LocalizationService.Get(nameof(StartPageHelp));
    public string ControllerMouseBlocked => LocalizationService.Get(nameof(ControllerMouseBlocked));
    public string GameWorkingDirectory => LocalizationService.Get(nameof(GameWorkingDirectory));
    public string GameLauncherMouse => LocalizationService.Get(nameof(GameLauncherMouse));
    public string GameShortcutImport => LocalizationService.Get(nameof(GameShortcutImport));
    public string GameShortcutImportHelp => LocalizationService.Get(nameof(GameShortcutImportHelp));
    public string GameShortcutImportFailed => LocalizationService.Get(nameof(GameShortcutImportFailed));
    public string FindSetting => LocalizationService.Get(nameof(FindSetting));
    public string PowerPlanTitle => LocalizationService.Get(nameof(PowerPlanTitle));
    public string PowerPlanHelp => LocalizationService.Get(nameof(PowerPlanHelp));
    public string RestoreSetup => LocalizationService.Get(nameof(RestoreSetup));
    public string SettingsLoading => LocalizationService.Get(nameof(SettingsLoading));
    public string RefreshSettingsCard => LocalizationService.Get(nameof(RefreshSettingsCard));
    public string ConsoleTourShortcutsTitle => LocalizationService.Get(nameof(ConsoleTourShortcutsTitle));
    public string ShortcutMenu => LocalizationService.Get(nameof(ShortcutMenu));
    public string ShortcutTaskView => LocalizationService.Get(nameof(ShortcutTaskView));
    public string ShortcutExit => LocalizationService.Get(nameof(ShortcutExit));
    public string LaunchConsoleMenu => LocalizationService.Get(nameof(LaunchConsoleMenu));
    public string ConsoleMenuLaunch => LocalizationService.Get(nameof(ConsoleMenuLaunch));
    public string HomeShortcutActionCard => LocalizationService.Get(nameof(HomeShortcutActionCard));
    public string GuideButtonGestures => LocalizationService.Get(nameof(GuideButtonGestures));
    public string GuideButtonGesturesHelp => LocalizationService.Get(nameof(GuideButtonGesturesHelp));
    public string HomeShortcutActionDescription => LocalizationService.Get(nameof(HomeShortcutActionDescription));
    public string HomeShortcutActionShow => LocalizationService.Get(nameof(HomeShortcutActionShow));
    public string HomeShortcutActionStart => LocalizationService.Get(nameof(HomeShortcutActionStart));
    public string SetupTitle => LocalizationService.Get(nameof(SetupTitle));
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void NotifyAll()
    {
        if (PropertyChanged is null) return;
        foreach (var property in typeof(LocalizedStrings).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property.Name));
    }

    public string Brand => LocalizationService.Get(nameof(Brand));
    public string Back => LocalizationService.Get(nameof(Back));
    public string IgnoreUpdate => LocalizationService.Get(nameof(IgnoreUpdate));
    public string RolePlayHere => LocalizationService.Get(nameof(RolePlayHere));
    public string RoleTurnOff => LocalizationService.Get(nameof(RoleTurnOff));
    public string RoleKeepOn => LocalizationService.Get(nameof(RoleKeepOn));
    public string Settings => LocalizationService.Get(nameof(Settings));
    public string Next => LocalizationService.Get(nameof(Next));
    public string SkipTour => LocalizationService.Get(nameof(SkipTour));
    public string CreateDesktopShortcut => LocalizationService.Get(nameof(CreateDesktopShortcut));
    public string SendFeedback => LocalizationService.Get(nameof(SendFeedback));
    public string ActiveTitle => LocalizationService.Get(nameof(ActiveTitle));
    public string GameScreenSection => LocalizationService.Get(nameof(GameScreenSection));
    public string ResolutionRefreshCard => LocalizationService.Get(nameof(ResolutionRefreshCard));
    public string HideOtherScreensCard => LocalizationService.Get(nameof(HideOtherScreensCard));
    public string HideOtherScreensDescription => LocalizationService.Get(nameof(HideOtherScreensDescription));
    public string EnteringConsoleSection => LocalizationService.Get(nameof(EnteringConsoleSection));
    public string LaunchCard => LocalizationService.Get(nameof(LaunchCard));
    public string PlaynitePathCard => LocalizationService.Get(nameof(PlaynitePathCard));
    public string PlaynitePathClear => LocalizationService.Get(nameof(PlaynitePathClear));
    public string CustomAppPathCard => LocalizationService.Get(nameof(CustomAppPathCard));
    public string CustomAppArgumentsCard => LocalizationService.Get(nameof(CustomAppArgumentsCard));
    public string CustomAppArgumentsDescription => LocalizationService.Get(nameof(CustomAppArgumentsDescription));
    public string CustomAppWatchCard => LocalizationService.Get(nameof(CustomAppWatchCard));
    public string CustomAppWatchDescription => LocalizationService.Get(nameof(CustomAppWatchDescription));
    public string AddCustomAppCard => LocalizationService.Get(nameof(AddCustomAppCard));
    public string AddCustomAppDescription => LocalizationService.Get(nameof(AddCustomAppDescription));
    public string RemoveCustomAppCard => LocalizationService.Get(nameof(RemoveCustomAppCard));
    public string RemoveCustomAppDescription => LocalizationService.Get(nameof(RemoveCustomAppDescription));
    public string AudioOutputCard => LocalizationService.Get(nameof(AudioOutputCard));
    public string OptionalExtrasSection => LocalizationService.Get(nameof(OptionalExtrasSection));
    public string HdrCard => LocalizationService.Get(nameof(HdrCard));
    public string HdrDescription => LocalizationService.Get(nameof(HdrDescription));
    public string VrrCard => LocalizationService.Get(nameof(VrrCard));
    public string VrrDescription => LocalizationService.Get(nameof(VrrDescription));
    public string RtssTitle => LocalizationService.Get(nameof(RtssTitle));
    public string RtssRefresh => LocalizationService.Get(nameof(RtssRefresh));
    public string RtssPick => LocalizationService.Get(nameof(RtssPick));
    public string RtssClear => LocalizationService.Get(nameof(RtssClear));
    public string FpsCard => LocalizationService.Get(nameof(FpsCard));
    public string LowResourceLabel => LocalizationService.Get(nameof(LowResourceLabel));
    public string LowResourceDescription => LocalizationService.Get(nameof(LowResourceDescription));
    public string FpsOverlayCard => LocalizationService.Get(nameof(FpsOverlayCard));
    public string FpsOverlayItems => LocalizationService.Get(nameof(FpsOverlayItems));
    public string FpsOverlayShowApi => LocalizationService.Get(nameof(FpsOverlayShowApi));
    public string FpsOverlayShowFps => LocalizationService.Get(nameof(FpsOverlayShowFps));
    public string FpsOverlayShowFrameTime => LocalizationService.Get(nameof(FpsOverlayShowFrameTime));
    public string FpsOverlaySingleLine => LocalizationService.Get(nameof(FpsOverlaySingleLine));
    public string FpsOverlayColor => LocalizationService.Get(nameof(FpsOverlayColor));
    public string FpsOverlayPcItems => LocalizationService.Get(nameof(FpsOverlayPcItems));
    public string FpsOverlayPcItemsDescription => LocalizationService.Get(nameof(FpsOverlayPcItemsDescription));
    public string FpsOverlayShowCpu => LocalizationService.Get(nameof(FpsOverlayShowCpu));
    public string FpsOverlayShowCpuClock => LocalizationService.Get(nameof(FpsOverlayShowCpuClock));
    public string FpsOverlayShowGpu => LocalizationService.Get(nameof(FpsOverlayShowGpu));
    public string FpsOverlayShowGpuClock => LocalizationService.Get(nameof(FpsOverlayShowGpuClock));
    public string FpsOverlayShowGpuTemp => LocalizationService.Get(nameof(FpsOverlayShowGpuTemp));
    public string FpsOverlayShowVram => LocalizationService.Get(nameof(FpsOverlayShowVram));
    public string FpsOverlayShowRam => LocalizationService.Get(nameof(FpsOverlayShowRam));
    public string FpsOverlaySize => LocalizationService.Get(nameof(FpsOverlaySize));
    public string FpsOverlayPosition => LocalizationService.Get(nameof(FpsOverlayPosition));
    public string FpsOverlayCardBackground => LocalizationService.Get(nameof(FpsOverlayCardBackground));
    public string FpsOverlayCardBackgroundDescription => LocalizationService.Get(nameof(FpsOverlayCardBackgroundDescription));
    public string FpsPlaceholder => LocalizationService.Get(nameof(FpsPlaceholder));
    public string AppSection => LocalizationService.Get(nameof(AppSection));
    public string StartupCard => LocalizationService.Get(nameof(StartupCard));
    public string StartupDescription => LocalizationService.Get(nameof(StartupDescription));
    public string MinimizeToTrayCard => LocalizationService.Get(nameof(MinimizeToTrayCard));
    public string MinimizeToTrayDescription => LocalizationService.Get(nameof(MinimizeToTrayDescription));
    public string MenuOutsideSessionCard => LocalizationService.Get(nameof(MenuOutsideSessionCard));
    public string MenuOutsideSessionDescription => LocalizationService.Get(nameof(MenuOutsideSessionDescription));
    public string CheckNow => LocalizationService.Get(nameof(CheckNow));
    public string SessionMenuTitle => LocalizationService.Get(nameof(SessionMenuTitle));
    public string BackToGame => LocalizationService.Get(nameof(BackToGame));
    public string VolumeRow => LocalizationService.Get(nameof(VolumeRow));
    public string ExitConsoleMode => LocalizationService.Get(nameof(ExitConsoleMode));
    public string HintVolume => LocalizationService.Get(nameof(HintVolume));
    public string SessionMenuCard => LocalizationService.Get(nameof(SessionMenuCard));
    public string ControllerSection => LocalizationService.Get(nameof(ControllerSection));
    public string ControllerLayoutCard => LocalizationService.Get(nameof(ControllerLayoutCard));
    public string ControllerLayoutDescription => LocalizationService.Get(nameof(ControllerLayoutDescription));
    public string ControllerTestCard => LocalizationService.Get(nameof(ControllerTestCard));
    public string ControllerTestDescription => LocalizationService.Get(nameof(ControllerTestDescription));
    public string ControllerTestSteamHint => LocalizationService.Get(nameof(ControllerTestSteamHint));
    public string CopyDiagnostics => LocalizationService.Get(nameof(CopyDiagnostics));
    public string ControllerDevicesHeading => LocalizationService.Get(nameof(ControllerDevicesHeading));
    public string ControllerSampleHeading => LocalizationService.Get(nameof(ControllerSampleHeading));
    public string DiagnosticsCard => LocalizationService.Get(nameof(DiagnosticsCard));
    public string DiagnosticsDescription => LocalizationService.Get(nameof(DiagnosticsDescription));
    public string CopyReport => LocalizationService.Get(nameof(CopyReport));
    public string SessionMenuDescription => LocalizationService.Get(nameof(SessionMenuDescription));
    public string ConsoleScreensHeading => LocalizationService.Get(nameof(ConsoleScreensHeading));
    public string ConsoleQuickHeading => LocalizationService.Get(nameof(ConsoleQuickHeading));
    public string FullSettings => LocalizationService.Get(nameof(FullSettings));
    public string HintSelect => LocalizationService.Get(nameof(HintSelect));
    public string HintChange => LocalizationService.Get(nameof(HintChange));
    public string ConsoleSettingsHint => LocalizationService.Get(nameof(ConsoleSettingsHint));
    public string BackToPc => LocalizationService.Get(nameof(BackToPc));
    public string ConsoleActiveHint => LocalizationService.Get(nameof(ConsoleActiveHint));
    public string HomeButtonCard => LocalizationService.Get(nameof(HomeButtonCard));
    public string ExitShortcutCard => LocalizationService.Get(nameof(ExitShortcutCard));
    public string TaskViewShortcutCard => LocalizationService.Get(nameof(TaskViewShortcutCard));
    public string TaskViewShortcutDescription => LocalizationService.Get(nameof(TaskViewShortcutDescription));
    public string TaskViewPlayStationCard => LocalizationService.Get(nameof(TaskViewPlayStationCard));
    public string TaskViewPlayStationDescription => LocalizationService.Get(nameof(TaskViewPlayStationDescription));
    public string SoundsCard => LocalizationService.Get(nameof(SoundsCard));
    public string IntroSoundCard => LocalizationService.Get(nameof(IntroSoundCard));
    public string IntroSoundDescription => LocalizationService.Get(nameof(IntroSoundDescription));
    public string IntroStyleCard => LocalizationService.Get(nameof(IntroStyleCard));
    public string IntroStyleDescription => LocalizationService.Get(nameof(IntroStyleDescription));
    public string IntroPreviewCard => LocalizationService.Get(nameof(IntroPreviewCard));
    public string IntroPreviewDescription => LocalizationService.Get(nameof(IntroPreviewDescription));
    public string SessionPreviewBadge => LocalizationService.Get(nameof(SessionPreviewBadge));
    public string CloseMenu => LocalizationService.Get(nameof(CloseMenu));
    public string ControlFsCard => LocalizationService.Get(nameof(ControlFsCard));
    public string ControlFsOpen => LocalizationService.Get(nameof(ControlFsOpen));
    public string ControlFsMissing => LocalizationService.Get(nameof(ControlFsMissing));
    public string ControlFsInstalling => LocalizationService.Get(nameof(ControlFsInstalling));
    public string ControlFsInstallFailed => LocalizationService.Get(nameof(ControlFsInstallFailed));
    public string ControlFsInstalled => LocalizationService.Get(nameof(ControlFsInstalled));
    public string JoyChromiumCard => LocalizationService.Get(nameof(JoyChromiumCard));
    public string JoyChromiumOpen => LocalizationService.Get(nameof(JoyChromiumOpen));
    public string SessionWindowsCard => LocalizationService.Get(nameof(SessionWindowsCard));
    public string SwitcherEmpty => LocalizationService.Get(nameof(SwitcherEmpty));
    public string SwitcherOpen => LocalizationService.Get(nameof(SwitcherOpen));
    public string SwitcherCloseWindow => LocalizationService.Get(nameof(SwitcherCloseWindow));
    public string SwitcherCloseConfirmTitle => LocalizationService.Get(nameof(SwitcherCloseConfirmTitle));
    public string SwitcherCloseConfirmBody => LocalizationService.Get(nameof(SwitcherCloseConfirmBody));
    public string SwitcherCloseConfirmAction => LocalizationService.Get(nameof(SwitcherCloseConfirmAction));
    public string ShortcutCancel => LocalizationService.Get(nameof(ShortcutCancel));
    public string BackgroundCard => LocalizationService.Get(nameof(BackgroundCard));
    public string BackgroundDescription => LocalizationService.Get(nameof(BackgroundDescription));
    public string BackgroundImageCard => LocalizationService.Get(nameof(BackgroundImageCard));
    public string HomeSetupHeading => LocalizationService.Get(nameof(HomeSetupHeading));
    public string TabHome => LocalizationService.Get(nameof(TabHome));
    public string TabSession => LocalizationService.Get(nameof(TabSession));
    public string TabSystem => LocalizationService.Get(nameof(TabSystem));
    public string HintTabs => LocalizationService.Get(nameof(HintTabs));
    public string SoundsDescription => LocalizationService.Get(nameof(SoundsDescription));
    public string ExitShortcutDescription => LocalizationService.Get(nameof(ExitShortcutDescription));
    public string HomeButtonDescription => LocalizationService.Get(nameof(HomeButtonDescription));
    public string HomeButtonShortPressCard => LocalizationService.Get(nameof(HomeButtonShortPressCard));
    public string CloseSteamCard => LocalizationService.Get(nameof(CloseSteamCard));
    public string CloseSteamDescription => LocalizationService.Get(nameof(CloseSteamDescription));
    public string RestoreIconsCard => LocalizationService.Get(nameof(RestoreIconsCard));
    public string RestoreIconsDescription => LocalizationService.Get(nameof(RestoreIconsDescription));
    public string HideIconsCard => LocalizationService.Get(nameof(HideIconsCard));
    public string HideIconsDescription => LocalizationService.Get(nameof(HideIconsDescription));
    public string ParkPointerCard => LocalizationService.Get(nameof(ParkPointerCard));
    public string ParkPointerDescription => LocalizationService.Get(nameof(ParkPointerDescription));
    public string GameProfilesCard => LocalizationService.Get(nameof(GameProfilesCard));
    public string GameProfilesDescription => LocalizationService.Get(nameof(GameProfilesDescription));
    public string GameProfileRow => LocalizationService.Get(nameof(GameProfileRow));
    public string HideCursorCard => LocalizationService.Get(nameof(HideCursorCard));
    public string HideCursorDescription => LocalizationService.Get(nameof(HideCursorDescription));
    public string ControllerMouseRow => LocalizationService.Get(nameof(ControllerMouseRow));
    public string AutoStartControllerCard => LocalizationService.Get(nameof(AutoStartControllerCard));
    public string AutoStartControllerDescription => LocalizationService.Get(nameof(AutoStartControllerDescription));
    public string ControllerWakeCard => LocalizationService.Get(nameof(ControllerWakeCard));
    public string ControllerWakeDescription => LocalizationService.Get(nameof(ControllerWakeDescription));
    public string ControllerWakeButton => LocalizationService.Get(nameof(ControllerWakeButton));
    public string NotifyUpdatesCard => LocalizationService.Get(nameof(NotifyUpdatesCard));
    public string NotifyUpdatesDescription => LocalizationService.Get(nameof(NotifyUpdatesDescription));
    public string BetaUpdatesCard => LocalizationService.Get(nameof(BetaUpdatesCard));
    public string BetaUpdatesDescription => LocalizationService.Get(nameof(BetaUpdatesDescription));
    public string HelpDataSection => LocalizationService.Get(nameof(HelpDataSection));
    public string OtherAppsSection => LocalizationService.Get(nameof(OtherAppsSection));
    public string OtherAppsControlFsDescription => LocalizationService.Get(nameof(OtherAppsControlFsDescription));
    public string OtherAppsTakoDescription => LocalizationService.Get(nameof(OtherAppsTakoDescription));
    public string OtherAppsJoyChromiumDescription => LocalizationService.Get(nameof(OtherAppsJoyChromiumDescription));
    public string OtherAppsStageAlpha => LocalizationService.Get(nameof(OtherAppsStageAlpha));
    public string OtherAppsStageClosedAlpha => LocalizationService.Get(nameof(OtherAppsStageClosedAlpha));
    public string OtherAppsStageBeta => LocalizationService.Get(nameof(OtherAppsStageBeta));
    public string TvConfirmationCard => LocalizationService.Get(nameof(TvConfirmationCard));
    public string TvConfirmationDescription => LocalizationService.Get(nameof(TvConfirmationDescription));
    public string TvSection => LocalizationService.Get(nameof(TvSection));
    public string TvControlCard => LocalizationService.Get(nameof(TvControlCard));
    public string TvSamsungDiscoveryFind => LocalizationService.Get(nameof(TvSamsungDiscoveryFind));
    public string TvSamsungDiscoveryChoose => LocalizationService.Get(nameof(TvSamsungDiscoveryChoose));
    public string TvHostCard => LocalizationService.Get(nameof(TvHostCard));
    public string TvHostDescription => LocalizationService.Get(nameof(TvHostDescription));
    public string TvMacCard => LocalizationService.Get(nameof(TvMacCard));
    public string TvMacDescription => LocalizationService.Get(nameof(TvMacDescription));
    public string TvHdmiCard => LocalizationService.Get(nameof(TvHdmiCard));
    public string TvHdmiDescription => LocalizationService.Get(nameof(TvHdmiDescription));
    public string TvInputCommandCard => LocalizationService.Get(nameof(TvInputCommandCard));
    public string TvInputCommandDescription => LocalizationService.Get(nameof(TvInputCommandDescription));
    public string TvRestoreCommandCard => LocalizationService.Get(nameof(TvRestoreCommandCard));
    public string TvTurnOffCard => LocalizationService.Get(nameof(TvTurnOffCard));
    public string TvTurnOffDescription => LocalizationService.Get(nameof(TvTurnOffDescription));
    public string TvTestCard => LocalizationService.Get(nameof(TvTestCard));
    public string TvTestDescription => LocalizationService.Get(nameof(TvTestDescription));
    public string TutorialCard => LocalizationService.Get(nameof(TutorialCard));
    public string TutorialDescription => LocalizationService.Get(nameof(TutorialDescription));
    public string SessionTourCard => LocalizationService.Get(nameof(SessionTourCard));
    public string SessionTourDescription => LocalizationService.Get(nameof(SessionTourDescription));
    public string SessionTourHint => LocalizationService.Get(nameof(SessionTourHint));
    public string ShowTour => LocalizationService.Get(nameof(ShowTour));
    public string OneClickCard => LocalizationService.Get(nameof(OneClickCard));
    public string OneClickDescription => LocalizationService.Get(nameof(OneClickDescription));
    public string CreateShortcut => LocalizationService.Get(nameof(CreateShortcut));
    public string DataFolderCard => LocalizationService.Get(nameof(DataFolderCard));
    public string DataFolderDescription => LocalizationService.Get(nameof(DataFolderDescription));
    public string LanguageCard => LocalizationService.Get(nameof(LanguageCard));
    public string LanguageDescription => LocalizationService.Get(nameof(LanguageDescription));
    public string Rdr2RestorePending => LocalizationService.Get(nameof(Rdr2RestorePending));
    public string ResumeGame => LocalizationService.Get(nameof(ResumeGame));
    public string ResumeGameUnavailable => LocalizationService.Get(nameof(ResumeGameUnavailable));
    public string FocusModeLabel => LocalizationService.Get(nameof(FocusModeLabel));
    public string FocusModeDescription => LocalizationService.Get(nameof(FocusModeDescription));
    public string FocusModeUnavailable => LocalizationService.Get(nameof(FocusModeUnavailable));
    public string FocusModeRestoreFailed => LocalizationService.Get(nameof(FocusModeRestoreFailed));
    public string ConfirmTitle => LocalizationService.Get(nameof(ConfirmTitle));
    public string ConfirmDescription => LocalizationService.Get(nameof(ConfirmDescription));
    public string Revert => LocalizationService.Get(nameof(Revert));
    public string Continue => LocalizationService.Get(nameof(Continue));
    public string Countdown => LocalizationService.Get(nameof(Countdown));
    // ToggleSwitch defaults follow the Windows display language, not the app language.
    public string StartNow => LocalizationService.Get(nameof(StartNow));
    public string ToggleOn => LocalizationService.Get(nameof(ToggleOn));
    public string ToggleOff => LocalizationService.Get(nameof(ToggleOff));
    public string SteamLauncherMouse => LocalizationService.Get(nameof(SteamLauncherMouse));
    public string SteamLauncherMouseHelp => LocalizationService.Get(nameof(SteamLauncherMouseHelp));
}
