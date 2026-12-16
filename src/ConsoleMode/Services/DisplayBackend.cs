using ConsoleMode.Models;
using ConsoleMode.Native;
using Microsoft.Win32;

namespace ConsoleMode.Services;

/// <summary>
/// Single display commands through Windows' own APIs: CCD, ChangeDisplaySettingsEx and DDC/CI
/// (issue #91). <see cref="MonitorService"/> keeps the orchestration (retries, waits, fallbacks).
/// </summary>
internal sealed class DisplayBackend
{
    public List<MonitorInfo> ListMonitors(Func<string, NativeWindows.DisplayModeInfo[]>? readModes = null)
    {
        var result = new List<MonitorInfo>();
        foreach (var m in NativeDisplays.ListMonitors())
        {
            DisplayIdentity.TryParseDevicePath(m.DevicePath, out var hardwareId, out var instanceId);
            var (driverKey, edid) = ReadRegistry(instanceId);

            var current = m.IsActive ? NativeWindows.GetCurrentDisplayMode(m.GdiName) : null;
            int maxW = edid.PreferredWidth, maxH = edid.PreferredHeight;
            // Only the settings picker needs every supported mode. Session checks use the current one.
            if (m.IsActive && readModes is not null)
            {
                foreach (var mode in readModes(m.GdiName))
                {
                    if ((long)mode.Width * mode.Height <= (long)maxW * maxH) continue;
                    maxW = mode.Width;
                    maxH = mode.Height;
                }
            }
            var width = current?.Width ?? maxW;
            var height = current?.Height ?? maxH;
            var maxText = maxW > 0 ? $"{maxW} X {maxH}" : "";
            var monitorId = DisplayIdentity.MonitorId(hardwareId, driverKey);

            result.Add(new MonitorInfo
            {
                ActiveLayout = current is null ? null : new LayoutEntry(m.GdiName, monitorId, edid.Serial,
                    current.BitsPerPel, current.Width, current.Height, current.Frequency, m.PositionX, m.PositionY, current.Orientation)
                    { ExactRate = m.Rate is { } rate && Math.Abs(rate.Hertz - current.Frequency) < 1 ? rate : null },
                DevicePath = m.DevicePath,
                Name = m.GdiName,
                Resolution = current is not null ? $"{current.Width} X {current.Height}" : maxText.Length > 0 ? maxText : "N/A",
                MaximumResolution = maxText,
                MaxWidth = maxW,
                MaxHeight = maxH,
                Width = width,
                Height = height,
                Frequency = current?.Frequency > 0 ? current.Frequency.ToString() : "",
                Colors = current?.BitsPerPel > 0 ? current.BitsPerPel.ToString() : "",
                IsPrimary = m.IsActive && NativeDisplays.IsPrimary(m.GdiName),
                IsActive = m.IsActive,
                IsDisconnected = !m.IsActive,
                MonitorName = !string.IsNullOrWhiteSpace(m.FriendlyName) ? m.FriendlyName : edid.Name,
                ShortId = hardwareId,
                MonitorId = monitorId,
                SerialNumber = edid.Serial,
                HdmiInput = edid.HdmiInput,
                LeftTop = m.IsActive ? $"{m.PositionX}, {m.PositionY}" : ""
            });
        }
        return result;
    }

    private static (string? DriverKey, EdidInfo Edid) ReadRegistry(string instanceId)
    {
        var empty = new EdidInfo("", "", 0, 0);
        if (string.IsNullOrWhiteSpace(instanceId)) return (null, empty);
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{instanceId}");
            if (key is null) return (null, empty);
            using var parameters = key.OpenSubKey("Device Parameters");
            return (key.GetValue("Driver") as string, DisplayIdentity.ParseEdid(parameters?.GetValue("EDID") as byte[]));
        }
        catch (Exception ex)
        {
            AppLog.Write($"Telas: registro de {instanceId}: {ex.Message}");
            return (null, empty);
        }
    }

    public void LoadLayout(IReadOnlyDictionary<string, Dictionary<string, string>> specs)
    {
        var queued = false;
        foreach (var (name, spec) in specs)
        {
            int.TryParse(spec.GetValueOrDefault("Width"), out var w);
            int.TryParse(spec.GetValueOrDefault("Height"), out var h);
            if (w <= 0 || h <= 0) continue;
            int.TryParse(spec.GetValueOrDefault("DisplayFrequency"), out var f);
            int.TryParse(spec.GetValueOrDefault("BitsPerPixel"), out var bits);
            int? x = int.TryParse(spec.GetValueOrDefault("PositionX"), out var px) ? px : null;
            int? y = int.TryParse(spec.GetValueOrDefault("PositionY"), out var py) ? py : null;
            // Missing (older backup) means: leave the rotation alone.
            var orientation = int.TryParse(spec.GetValueOrDefault("DisplayOrientation"), out var o) ? o : -1;
            if (NativeDisplays.QueueMode(name, w, h, f, bits, x, y, orientation) == 0) queued = true;
        }
        if (!queued) return;
        var code = NativeDisplays.ApplyPending();
        AppLog.Write($"Telas: layout restaurado => {code}");
    }

    public void Enable(IReadOnlyList<string> names) => NativeDisplays.Enable(names);
    public void Disable(IReadOnlyList<string> names) => NativeDisplays.Disable(names);
    public void SetPrimary(string name) => CcdHelper.SetPrimary(name);
    public int SetPositions(IReadOnlyDictionary<string, (int X, int Y)> positions) => CcdHelper.SetPositions(positions);
    public void PowerOn(string name) => NativeDisplays.SetPower(name, on: true);
    public void PowerOff(string name) => NativeDisplays.SetPower(name, on: false);

    public int ChangeGameMode(string name, SavedDisplayMode mode, bool testOnly, bool persist, string? devicePath)
    {
        var code = NativeDisplays.ChangeGameMode(name, mode, testOnly, persist, devicePath);
        if (code != 0) AppLog.Write($"Telas: modo {mode.Key} em {name}, teste={testOnly}, código {code}");
        return code;
    }
}
