using ConsoleMode.Models;

namespace ConsoleMode.Services;

/// <summary>First-run setup waits for a visible, idle window; background starts never open dialogs.</summary>
public static class SetupWizard
{
    public static bool SuggestSamsung(string provider, bool firstRun, bool detected) =>
        provider == TvControlConfig.Samsung || firstRun && provider == TvControlConfig.None && detected;

    public static string TvProvider(string previous, bool controlSamsung) => controlSamsung
        ? TvControlConfig.Samsung : previous == TvControlConfig.AndroidTv ? previous : TvControlConfig.None;

    public static bool ShouldOffer(bool completed, bool interactive, bool active, bool busy) =>
        !completed && interactive && !active && !busy;

    /// <summary>Apply a completed draft to a fresh config copy, without changing live UI selections.</summary>
    public static AppConfig Configure(AppConfig config, string monitorId, DisplayModeOption mode,
        string launcher, bool hideOthers, IEnumerable<string> monitorIds, TvControlConfig tv)
    {
        config.FocusMonitor = monitorId;
        config.FocusMonitorCleared = false;
        config.HideMonitors = hideOthers ? monitorIds.Where(id => id != monitorId).ToList() : [];
        if (mode.UseCurrent) config.MonitorModes.Remove(monitorId);
        else config.MonitorModes[monitorId] = new() { Width = mode.Width, Height = mode.Height, Frequency = mode.Frequency, ExactRate = mode.ExactRate };
        config.FullscreenMode = CustomApp.IsEntryMode(launcher) ? CustomApp.Mode : launcher;
        if (CustomApp.EntryId(launcher) is { } appId)
        {
            var app = config.CustomApps.First(a => a.Id == appId);
            config.CustomAppId = app.Id;
            config.CustomAppPath = app.Path;
            config.CustomAppWorkingDirectory = app.WorkingDirectory;
            config.CustomAppLauncherMouse = app.LauncherMouse;
            config.CustomAppArguments = app.Arguments;
            config.CustomAppWatchProcess = app.WatchProcess;
        }
        config.Tv = tv;
        config.SetupWizardDone = true;
        return config;
    }
}
