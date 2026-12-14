using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    /// <summary>Reads a fresh display snapshot and game settings without preparing a session.</summary>
    public async Task<string> CheckSetupAsync()
    {
        var monitorId = FocusRow?.Monitor.StableId;
        var mode = FocusRow?.SelectedMode.Text ?? "";
        var checkRdr2 = Rdr2DisplaySyncEnabled;
        var samsung = IsTvSamsung;
        return await Task.Run(() =>
        {
            var lines = new List<string> { LocalizationService.Get("SetupCheckDescription") };
            var monitor = new MonitorService().GetMonitors(true).FirstOrDefault(m => m.Matches(monitorId ?? ""));
            lines.Add(monitor is null
                ? LocalizationService.Get("SetupCheckDisplayMissing")
                : LocalizationService.Get("SetupCheckDisplay", monitor.FriendlyName,
                    monitor.IsActive ? monitor.ResolutionText : LocalizationService.Get("MonitorOff")));
            if (mode.Length > 0) lines.Add(LocalizationService.Get("SetupCheckMode", mode));
            if (samsung) lines.Add(LocalizationService.Get(monitor?.HdmiInput is int
                && monitor.ShortId.StartsWith("SAM", StringComparison.OrdinalIgnoreCase) ? "TvSamsungInputDetected" : "TvSamsungInputUnknown",
                monitor?.HdmiInput ?? 0));
            if (checkRdr2)
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Rockstar Games", "Red Dead Redemption 2", "Settings", "system.xml");
                try
                {
                    _ = Rdr2VideoSettings.CaptureVideo(Rdr2DisplaySync.ReadVideoFile(path));
                    lines.Add(LocalizationService.Get("SetupCheckRdr2Ready"));
                }
                catch (FileNotFoundException) { lines.Add(LocalizationService.Get("Rdr2SettingsMissing")); }
                catch (DirectoryNotFoundException) { lines.Add(LocalizationService.Get("Rdr2SettingsMissing")); }
                catch (Rdr2SettingsException) { lines.Add(LocalizationService.Get("Rdr2SettingsInvalid")); }
                catch (IOException) { lines.Add(LocalizationService.Get("SetupCheckFailed")); }
                catch (UnauthorizedAccessException) { lines.Add(LocalizationService.Get("SetupCheckFailed")); }
            }
            return string.Join(Environment.NewLine + Environment.NewLine, lines);
        });
    }
}
