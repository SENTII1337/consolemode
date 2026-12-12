using System.Text.Json;
using System.Text.RegularExpressions;
using ConsoleMode.Models;
using ConsoleMode.Native;

namespace ConsoleMode.Services;

public sealed class MonitorService
{
    private readonly DisplayBackend _backend = new();
    private readonly object _gate = new();
    private List<MonitorInfo>? _cache;
    private readonly Dictionary<string, NativeWindows.DisplayModeInfo[]> _rawModes = new(StringComparer.OrdinalIgnoreCase);
    private readonly DisplayModeCacheStore _modeStore = new(AppPaths.MonitorModesCacheFile,
        path => File.Exists(path) ? File.ReadAllText(path) : null,
        (path, text) => AtomicFile.WriteText(path, text, flushToDisk: false),
        ex => AppLog.Write($"Modos: cache indisponível ({ex.GetType().Name})"));
    private readonly Dictionary<string, List<DisplayModeOption>> _modesCache = new(StringComparer.OrdinalIgnoreCase);

    public void ClearCache()
    {
        lock (_gate)
        {
            _modeStore.Invalidate();
            _cache = null;
            _modesCache.Clear();
            _rawModes.Clear();
        }
    }

    public IReadOnlyList<MonitorInfo> GetMonitors(bool forceRefresh = false)
    {
        // Called from the UI load task and the console loop at the same time.
        lock (_gate) return ReadMonitors(forceRefresh);
    }

    /// <summary>Finds a monitor by <see cref="MonitorInfo.StableId"/> or GDI name.</summary>
    public MonitorInfo? Find(string idOrName, bool forceRefresh = false) =>
        GetMonitors(forceRefresh).FirstOrDefault(m => m.Matches(idOrName));

    internal IReadOnlyList<MonitorInfo> CurrentLayout() => _backend.ListMonitors();

    private IReadOnlyList<MonitorInfo> ReadMonitors(bool forceRefresh)
    {
        if (!forceRefresh && _cache is not null) return _cache;

        _modeStore.Invalidate();
        _rawModes.Clear();
        _modesCache.Clear();

        var monitors = _backend.ListMonitors(ReadRawModes);
        // Windows' "Display n": active monitors first, in the order they were listed.
        var n = 1;
        var numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in monitors.OrderBy(m => m.IsActive ? 0 : 1))
            if (!numbers.ContainsKey(m.Name)) numbers[m.Name] = n++;
        foreach (var m in monitors) m.WindowsDisplayNumber = numbers[m.Name];

        _cache = [.. monitors.OrderBy(m => m.WindowsDisplayNumber > 0 ? m.WindowsDisplayNumber : 999).ThenBy(m => m.Name)];
        return _cache;
    }

    public string? GetPrimaryName()
    {
        var monitors = CurrentLayout();
        return monitors.FirstOrDefault(m => m.IsPrimary && m.IsActive)?.Name
               ?? monitors.FirstOrDefault(m => m.IsPrimary)?.Name;
    }

    internal DesktopSnapshot SaveBackup()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0) Thread.Sleep(250);
            if (DesktopSnapshot.Capture(CurrentLayout()) is not { } desktop) continue;
            AtomicFile.WriteText(AppPaths.BackupMonitorConfig, DisplayIdentity.FormatLayout(desktop.Entries));
            return desktop;
        }
        throw new InvalidOperationException(LocalizationService.Get("DesktopSnapshotUnavailable"));
    }

    public void SaveBackupMeta(MonitorBackupMeta meta)
    {
        AtomicFile.WriteText(AppPaths.BackupMonitorMeta, JsonSerializer.Serialize(meta, JsonUtil.Options));
    }

    /// <param name="rename">
    /// Saved name → current name (<see cref="DisplayIdentity.CurrentNames"/>), applied to what the backup's meta file
    /// says only: those names are from the moment of the backup, while the session's own may already be current.
    /// </param>
    public MonitorRestoreContext GetRestoreContext(ConsoleRuntimeState state, IReadOnlyDictionary<string, string>? rename = null)
    {
        string Now(string name) => rename is not null && rename.TryGetValue(name, out var current) ? current : name;
        var ctx = new MonitorRestoreContext
        {
            OriginalPrimary = state.OriginalPrimary,
            FocusWasInactive = state.FocusWasInactive,
            FocusMonitor = state.FocusMonitor,
            HideMonitors = [.. state.HideMonitors],
            HideStrategy = state.HideStrategy
        };

        if (!File.Exists(AppPaths.BackupMonitorMeta)) return ctx;
        try
        {
            var meta = JsonSerializer.Deserialize<MonitorBackupMeta>(File.ReadAllText(AppPaths.BackupMonitorMeta), JsonUtil.Options);
            if (meta is null) return ctx;
            if (!string.IsNullOrWhiteSpace(meta.OriginalPrimary)) ctx.OriginalPrimary = Now(meta.OriginalPrimary);
            ctx.FocusWasInactive = meta.FocusWasInactive;
            if (!string.IsNullOrWhiteSpace(meta.FocusMonitor)) ctx.FocusMonitor = Now(meta.FocusMonitor);
            if (meta.HideMonitors.Count > 0) ctx.HideMonitors = [.. meta.HideMonitors.Select(Now)];
            if (!string.IsNullOrWhiteSpace(meta.HideStrategy)) ctx.HideStrategy = meta.HideStrategy;
        }
        catch { /* keep in-memory context */ }

        return ctx;
    }

    public RestoreResult RestoreBackup(ConsoleRuntimeState state)
    {
        var result = new RestoreResult();
        if (!File.Exists(AppPaths.BackupMonitorConfig))
        {
            result.Success = false;
            result.Issues.Add($"Backup de monitores não encontrado: {AppPaths.BackupMonitorConfig}");
            return result;
        }

        var savedSpecs = GetBackupMonitorSpecs(AppPaths.BackupMonitorConfig);
        var inventory = CurrentLayout().Select(m => (m.MonitorId, m.Name)).ToList();
        var backupSpecs = DisplayIdentity.RemapLayoutNames(savedSpecs, inventory);
        if (!DesktopSnapshot.CanRestore(savedSpecs) || !DesktopSnapshot.CanRestore(backupSpecs))
        {
            result.Success = false;
            result.Issues.Add("Backup de telas incompleto ou sem nenhuma tela ativa. Mantendo a imagem atual.");
            return result;
        }
        var rename = DisplayIdentity.CurrentNames(savedSpecs, inventory);
        var ctx = GetRestoreContext(state, rename);
        var moved = rename.Where(kv => !string.Equals(kv.Key, kv.Value, StringComparison.OrdinalIgnoreCase)).ToList();
        if (moved.Count > 0)
            AppLog.Write($"Restore: telas com outro nome desde o backup: {string.Join(", ", moved.Select(kv => $"{kv.Key} → {kv.Value}"))}");
        AppLog.Write($"Restore: iniciando (primário={ctx.OriginalPrimary}, foco={ctx.FocusMonitor}, focoInativo={ctx.FocusWasInactive}, esconder={string.Join('+', ctx.HideMonitors)})");

        if (ctx.HideStrategy == "turnOff" && ctx.HideMonitors.Count > 0)
        {
            foreach (var name in ctx.HideMonitors.Distinct())
                _backend.PowerOn(name);
            Thread.Sleep(300);
        }

        // Screens that were on before the session come back; the ones that were off (the TV, usually) stay off.
        var monitorsToVerify = backupSpecs
            .Where(kv => IsBackupSpecActive(kv.Value))
            .Select(kv => kv.Key)
            .ToList();
        var monitorsToDisable = backupSpecs
            .Where(kv => !IsBackupSpecActive(kv.Value))
            .Select(kv => kv.Key)
            .ToList();
        if (ctx.FocusWasInactive && !string.IsNullOrWhiteSpace(ctx.FocusMonitor) &&
            !monitorsToVerify.Contains(ctx.FocusMonitor, StringComparer.OrdinalIgnoreCase) &&
            !monitorsToDisable.Contains(ctx.FocusMonitor, StringComparer.OrdinalIgnoreCase))
        {
            monitorsToDisable.Add(ctx.FocusMonitor);
        }

        // 1. Re-attach only the screens that were on. Enabling the ones that were off too (as 1.5's tool did)
        //    made Windows lay them out and then re-flow everything when they were detached again.
        var restored = true;
        if (monitorsToVerify.Count > 0)
        {
            _backend.Enable(monitorsToVerify);

            if (!WaitMonitorsActive(monitorsToVerify))
            {
                foreach (var name in monitorsToVerify)
                    _backend.Enable([name]);
                if (!WaitMonitorsActive(monitorsToVerify, 3000))
                {
                    AppLog.Write($"Restore: /enable não confirmou todos ({string.Join('+', monitorsToVerify)}); usando ExtendAll");
                    CcdHelper.ExtendAll();
                    if (!WaitMonitorsActive(monitorsToVerify))
                    {
                        restored = false;
                        result.Issues.Add($"Nem todos os monitores foram reativados: {string.Join(", ", monitorsToVerify)}");
                    }
                }
            }
        }

        // 2. Detach the screens that were off BEFORE placing the others: while the TV is still part of the
        //    desktop, Windows keeps the positions around it and moves the other screens when it goes. If the
        //    originals didn't come back, the TV is the only picture left: leave it on.
        //    The primary goes back first: Windows refuses to detach the primary screen (the TV, during the session).
        if (!string.IsNullOrWhiteSpace(ctx.OriginalPrimary))
        {
            backupSpecs.TryGetValue(ctx.OriginalPrimary, out var primarySpec);
            if (!RestorePrimaryWithRetry(ctx.OriginalPrimary, primarySpec))
                result.Issues.Add($"Não foi possível restaurar o primário para {ctx.OriginalPrimary}");
        }

        if (restored)
        {
            AppLog.Write($"Restore: telas que voltam a ficar desligadas: {(monitorsToDisable.Count == 0 ? "nenhuma" : string.Join('+', monitorsToDisable))}");
            // A refusal here is tried again below; only a screen still on at the end is a problem.
            foreach (var name in monitorsToDisable)
            {
                if (string.Equals(name, ctx.OriginalPrimary, StringComparison.OrdinalIgnoreCase)) continue;
                DisableWithRetry(name);
            }
        }
        else
        {
            AppLog.Write("Restore: telas originais não voltaram; a tela de jogo fica ligada para não ficar sem imagem");
        }

        // 3. Every position and mode of the backup in one go, and check that it stuck.

        const int layoutAttempts = 3;
        for (var attempt = 1; attempt <= layoutAttempts; attempt++)
        {
            _backend.LoadLayout(AppPaths.BackupMonitorConfig);
            Thread.Sleep(800);
            var wrong = LayoutMismatches(backupSpecs);
            if (wrong.Count == 0) break;
            AppLog.Write($"Restore: posições fora do backup em {string.Join('+', wrong)} (tentativa {attempt}/{layoutAttempts})");
        }

        // LoadLayout applies the registry's display settings, and a screen that was just detached (the TV) can
        // come back with them: detach it again. Doing that can move the others, so the positions are put back
        // by CCD, which only touches the screens that are on and never brings a detached one back.
        if (restored)
        {
            for (var round = 1; round <= 2; round++)
            {
                var back = monitorsToDisable
                    .Where(n => !string.Equals(n, ctx.OriginalPrimary, StringComparison.OrdinalIgnoreCase) && IsActiveNow(n))
                    .ToList();
                if (back.Count == 0) break;
                AppLog.Write($"Restore: {string.Join('+', back)} voltou a ligar ao aplicar o layout; desconectando de novo ({round}/2)");
                foreach (var name in back)
                    DisableWithRetry(name);
            }
            foreach (var name in monitorsToDisable)
            {
                if (string.Equals(name, ctx.OriginalPrimary, StringComparison.OrdinalIgnoreCase) || !IsActiveNow(name)) continue;
                result.Issues.Add($"Não foi possível desconectar {name}");
            }
        }

        var misplaced = LayoutMismatches(backupSpecs);
        if (misplaced.Count > 0)
        {
            var code = _backend.SetPositions(SavedPositions(backupSpecs));
            AppLog.Write($"Restore: posições acertadas por CCD => {code}");
            Thread.Sleep(600);
            misplaced = LayoutMismatches(backupSpecs);
            if (misplaced.Count > 0) result.Issues.Add($"Posição das telas diferente do backup: {string.Join(", ", misplaced)}");
        }

        if (!string.IsNullOrWhiteSpace(ctx.OriginalPrimary))
        {
            backupSpecs.TryGetValue(ctx.OriginalPrimary, out var primarySpec);
            if (!RestorePrimaryWithRetry(ctx.OriginalPrimary, primarySpec))
                result.Issues.Add($"Primário não confirmado em {ctx.OriginalPrimary} após restaurar o layout");
        }

        ClearCache();
        result.Success = result.Issues.Count == 0;
        AppLog.Write(result.Success ? "Restore: concluído com sucesso" : $"Restore: problemas: {string.Join(" | ", result.Issues)}");
        return result;
    }

    private bool IsActiveNow(string name) =>
        CurrentLayout().Any(m => m.IsActive && string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Saved desktop position of every screen that was on.</summary>
    private static Dictionary<string, (int X, int Y)> SavedPositions(Dictionary<string, Dictionary<string, string>> backupSpecs)
    {
        var positions = new Dictionary<string, (int X, int Y)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, spec) in backupSpecs)
        {
            if (!IsBackupSpecActive(spec)) continue;
            if (int.TryParse(spec.GetValueOrDefault("PositionX"), out var x) && int.TryParse(spec.GetValueOrDefault("PositionY"), out var y))
                positions[name] = (x, y);
        }
        return positions;
    }

    /// <summary>Screens that were on in the backup whose position (or state) is not the saved one right now.</summary>
    private List<string> LayoutMismatches(Dictionary<string, Dictionary<string, string>> backupSpecs)
    {
        var now = CurrentLayout().Select(m =>
        {
            ParseLeftTop(m.LeftTop, out var x, out var y);
            return (m.Name, m.IsActive, x ?? 0, y ?? 0);
        });
        return DisplayIdentity.LayoutMismatches(backupSpecs, now);
    }

    public void SetPrimary(string monitorName)
    {
        _backend.SetPrimary(monitorName);
        if (WaitPrimary(monitorName, 2000)) return;
        CcdHelper.SetPrimary(monitorName);
        WaitPrimary(monitorName, 3000);
    }

    public void EnableMonitors(IReadOnlyList<string> names, bool windowsEnable)
    {
        if (names.Count == 0) return;
        if (windowsEnable)
        {
            _backend.Enable(names);
            MarkActive(names);
            return;
        }

        foreach (var name in names)
        {
            _backend.PowerOn(name);
            _backend.Enable([name]);
        }
        MarkActive(names);
    }

    /// <summary>
    /// Waits for a screen that was just enabled to show up as active (a TV waking from
    /// standby can take seconds), retrying /enable and then CCD "extend all".
    /// </summary>
    public bool EnsureActive(string name)
    {
        if (WaitMonitorsActive([name], 3000)) return true;
        AppLog.Write($"Ativar {name}: ainda inativo; repetindo /enable");
        var screen = CurrentLayout().FirstOrDefault(m => m.Matches(name));
        if (screen is not null) _backend.Enable([screen.Name]);
        if (WaitMonitorsActive([name], 3000)) return true;
        AppLog.Write($"Ativar {name}: /enable não confirmou; usando ExtendAll");
        CcdHelper.ExtendAll();
        return WaitMonitorsActive([name], 5000);
    }

    /// <summary>Requires a real desktop surface, never EDID dimensions or a cached active flag.</summary>
    public bool WaitForGameScreen(string stableId)
    {
        var deadline = Environment.TickCount64 + 5000;
        do
        {
            var monitor = CurrentLayout().FirstOrDefault(m => m.Matches(stableId));
            var mode = monitor?.ActiveLayout;
            var bounds = monitor is null ? null : DisplayScreens.GetBounds(monitor.Name);
            if (GameScreenReadiness.IsReady(monitor, mode?.Width, mode?.Height, bounds)) return true;
            Thread.Sleep(250);
        } while (Environment.TickCount64 < deadline);
        return false;
    }

    public void DisableWindows(IReadOnlyList<string> names)
    {
        if (names.Count == 0) return;
        _backend.Disable(names);
    }

    public void DisableDdc(IReadOnlyList<string> names)
    {
        foreach (var name in names)
            _backend.PowerOff(name);
    }

    public void ApplyFocusMode(string focusMonitor, SavedDisplayMode mode)
    {
        var monitors = CurrentLayout();
        var focusInfo = monitors.FirstOrDefault(m => m.Name == focusMonitor);
        if (DesktopSnapshot.AlreadyApplied(focusInfo, mode)) return;
        ParseLeftTop(focusInfo?.LeftTop, out var posX, out var posY);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            SetMonitorMode(focusMonitor, mode.Width, mode.Height, mode.Frequency, focusInfo?.Colors, posX, posY, primary: true);
            Thread.Sleep(400);
            if (IsCurrentMode(focusMonitor, mode.Width, mode.Height, mode.Frequency)) break;
            Thread.Sleep(400);
        }

        // What it really is in: the "@59" of a TV asked for "@60" is said, and a real failure says where it stayed.
        var now = NativeWindows.GetCurrentDisplayMode(focusMonitor);
        var shown = now is null ? "sem modo atual" : $"{now.Width}x{now.Height}@{now.Frequency}";
        if (!IsCurrentMode(focusMonitor, mode.Width, mode.Height, mode.Frequency))
            AppLog.Write($"Não foi possível aplicar {mode.Width}x{mode.Height}@{mode.Frequency} em {focusMonitor} (ficou em {shown})");
        else
            AppLog.Write($"Telas: {focusMonitor} em {shown} (pedido {mode.Width}x{mode.Height}@{mode.Frequency})");

        SetPrimary(focusMonitor);
        Thread.Sleep(300);
    }

    public List<DisplayModeOption> GetDisplayModes(string monitorName, MonitorInfo? monitor, bool forceRefresh = false)
    {
        lock (_gate) return ReadDisplayModes(monitorName, monitor, forceRefresh);
    }

    private List<DisplayModeOption> ReadDisplayModes(string monitorName, MonitorInfo? monitor, bool forceRefresh)
    {
        if (!forceRefresh && _modesCache.TryGetValue(monitorName, out var cached)) return cached;

        var live = new List<DisplayModeOption>();
        try
        {
            foreach (var mode in ReadRawModes(monitorName, forceRefresh))
                live.Add(ToOption(mode.Width, mode.Height, mode.Frequency));
        }
        catch { /* native enum can fail for disconnected displays */ }

        if (live.Count > 0) PersistModes(monitorName, live);

        var persisted = _modeStore.Get(monitorName).Select(m => ToOption(m.Width, m.Height, m.Frequency)).ToList();
        var modes = MergeModes(live, persisted, "CachedModeSuffix");
        if (modes.Count == 0)
        {
            modes = FallbackModes(monitor);
        }
        else if (live.Count == 0 && monitor is { IsActive: false })
        {
            modes = MergeModes(modes, FallbackModes(monitor), "EstimatedModeSuffix");
        }

        _modesCache[monitorName] = modes;
        return modes;
    }

    public ScreenRect? GetMonitorRect(string monitorName, ConsoleRuntimeState state)
    {
        var screen = DisplayScreens.GetBounds(monitorName);
        if (screen is not null) return screen;
        if (state.FocusMonitorRect is not null && state.FocusMonitor == monitorName) return state.FocusMonitorRect;

        var info = GetMonitors().FirstOrDefault(m => m.Name == monitorName)
                   ?? GetMonitors(true).FirstOrDefault(m => m.Name == monitorName);
        return RectFromInfo(info);
    }

    public bool UpdateFocusRect(string monitorName, ConsoleRuntimeState state, bool allowListFallback)
    {
        var screen = DisplayScreens.GetBounds(monitorName);
        if (screen is not null)
        {
            state.FocusMonitorRect = screen;
            return true;
        }

        if (!allowListFallback) return false;
        var rect = RectFromInfo(GetMonitors().FirstOrDefault(m => m.Name == monitorName));
        if (rect is null) return false;
        state.FocusMonitorRect = rect;
        return true;
    }

    public void MoveProcessWindows(string monitorName, ScreenRect rect, string processName) =>
        _backend.MoveProcessWindows(monitorName, processName, rect);

    private void SetMonitorMode(string name, int width, int height, int frequency, string? colors, int? x, int? y, bool primary) =>
        _backend.SetMode(name, width, height, frequency, colors, x, y, primary);

    private bool IsCurrentMode(string name, int width, int height, int frequency)
    {
        var current = NativeWindows.GetCurrentDisplayMode(name);
        return current is not null
               && DisplayModeMatch.IsSame(width, height, frequency, current.Width, current.Height, current.Frequency);
    }

    private bool RestorePrimaryWithRetry(string monitorName, Dictionary<string, string>? spec, int maxAttempts = 3)
    {
        if (GetPrimaryName() == monitorName) return true;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (attempt == 1)
            {
                CcdHelper.SetPrimary(monitorName);
            }
            else if (attempt == 2 && spec is not null)
            {
                SetPrimaryFromSpec(monitorName, spec);
            }
            else
            {
                _backend.SetPrimary(monitorName);
            }

            if (WaitPrimary(monitorName)) return true;
        }
        return false;
    }

    private void SetPrimaryFromSpec(string monitorName, Dictionary<string, string> spec)
    {
        if (int.TryParse(spec.GetValueOrDefault("Width"), out var w) &&
            int.TryParse(spec.GetValueOrDefault("Height"), out var h) &&
            w > 0 && h > 0)
        {
            var freq = spec.GetValueOrDefault("DisplayFrequency") ?? spec.GetValueOrDefault("Frequency") ?? "";
            int.TryParse(freq, out var frequency);
            SetMonitorMode(monitorName, w, h, frequency, spec.GetValueOrDefault("BitsPerPixel"), null, null, true);
            return;
        }
        _backend.SetPrimary(monitorName);
    }

    private bool DisableWithRetry(string monitorName, int maxAttempts = 3)
    {
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (attempt == 1) _backend.Disable([monitorName]);
            else
            {
                var code = CcdHelper.DetachDisplay(monitorName);
                AppLog.Write($"Disable: fallback CCD DetachDisplay({monitorName}) => {code}");
            }
            if (WaitInactive(monitorName)) return true;
        }
        return false;
    }

    private bool WaitMonitorsActive(IReadOnlyList<string> names, int timeoutMs = 6000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        do
        {
            var monitors = CurrentLayout();
            if (names.All(n => monitors.Any(m => m.Matches(n) && m.IsActive && m.ActiveLayout is { Width: > 0, Height: > 0 }))) return true;
            Thread.Sleep(400);
        } while (Environment.TickCount64 < deadline);
        return false;
    }

    private bool WaitPrimary(string name, int timeoutMs = 4000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        do
        {
            if (GetPrimaryName() == name) return true;
            Thread.Sleep(400);
        } while (Environment.TickCount64 < deadline);
        return false;
    }

    private bool WaitInactive(string name, int timeoutMs = 4000)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        do
        {
            var screens = CurrentLayout();
            if (screens.Count > 0 && !screens.Any(m => m.Name == name && m.IsActive)) return true;
            Thread.Sleep(400);
        } while (Environment.TickCount64 < deadline);
        return false;
    }

    private void MarkActive(IReadOnlyList<string> names)
    {
        lock (_gate)
        {
            if (_cache is null) return;
            foreach (var m in _cache)
            {
                if (!names.Contains(m.Name, StringComparer.OrdinalIgnoreCase)) continue;
                m.IsActive = true;
                m.IsDisconnected = false;
            }
        }
    }

    private static Dictionary<string, Dictionary<string, string>> GetBackupMonitorSpecs(string path) =>
        DisplayIdentity.ParseLayout(File.ReadAllLines(path));

    private static bool IsBackupSpecActive(Dictionary<string, string> spec)
    {
        int.TryParse(spec.GetValueOrDefault("Width"), out var w);
        int.TryParse(spec.GetValueOrDefault("Height"), out var h);
        return w > 0 && h > 0;
    }

    internal static void ParseRes(string? text, out int w, out int h)
    {
        w = 0; h = 0;
        if (string.IsNullOrWhiteSpace(text)) return;
        var m = Regex.Match(text, @"(\d+)\s*[Xx]\s*(\d+)");
        if (!m.Success) return;
        int.TryParse(m.Groups[1].Value, out w);
        int.TryParse(m.Groups[2].Value, out h);
    }

    private static ScreenRect? RectFromInfo(MonitorInfo? monitor)
    {
        if (monitor is null || string.IsNullOrWhiteSpace(monitor.LeftTop)) return null;
        var m = Regex.Match(monitor.LeftTop, @"(-?\d+)\s*,\s*(-?\d+)");
        if (!m.Success || monitor.Width <= 0 || monitor.Height <= 0) return null;
        return new ScreenRect
        {
            X = int.Parse(m.Groups[1].Value),
            Y = int.Parse(m.Groups[2].Value),
            Width = monitor.Width,
            Height = monitor.Height
        };
    }

    internal static void ParseLeftTop(string? leftTop, out int? x, out int? y)
    {
        x = y = null;
        if (string.IsNullOrWhiteSpace(leftTop)) return;
        var m = Regex.Match(leftTop, @"(-?\d+)\s*,\s*(-?\d+)");
        if (!m.Success) return;
        x = int.Parse(m.Groups[1].Value);
        y = int.Parse(m.Groups[2].Value);
    }

    /// <param name="suffixKey">Catalog key of a suffix such as " (cache)"; resolved in the current language.</param>
    private static DisplayModeOption ToOption(int width, int height, int frequency, string? suffixKey = null) =>
        new DisplayModeOption
        {
            Width = width,
            Height = height,
            Frequency = frequency,
            Key = $"{width}x{height}@{frequency}",
            TextKey = suffixKey
        }.RefreshText();

    private static List<DisplayModeOption> MergeModes(List<DisplayModeOption> primary, List<DisplayModeOption> secondary, string secondarySuffixKey)
    {
        var merged = new List<DisplayModeOption>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var list in new[] { primary, secondary })
        {
            foreach (var mode in list)
            {
                if (!seen.Add(mode.Key)) continue;
                // Primary entries keep their own suffix, e.g. "(cache)" survives a merge with estimates.
                var suffixKey = list == secondary ? secondarySuffixKey : mode.TextKey;
                merged.Add(ToOption(mode.Width, mode.Height, mode.Frequency, suffixKey));
            }
        }
        return [.. merged.OrderByDescending(m => m.Width).ThenByDescending(m => m.Height).ThenByDescending(m => m.Frequency)];
    }

    private static List<DisplayModeOption> FallbackModes(MonitorInfo? monitor)
    {
        var resolutions = new List<(int W, int H)>();
        var maxW = monitor?.MaxWidth ?? 0;
        var maxH = monitor?.MaxHeight ?? 0;
        if (maxW <= 0) maxW = monitor?.Width ?? 0;
        if (maxH <= 0) maxH = monitor?.Height ?? 0;
        if (maxW > 0 && maxH > 0)
        {
            resolutions.Add((maxW, maxH));
            if (maxW >= 3840 && maxH >= 2160)
            {
                resolutions.Add((2560, 1440));
                resolutions.Add((1920, 1080));
            }
            else if (maxW >= 2560 && maxH >= 1440)
            {
                resolutions.Add((1920, 1080));
            }
        }
        else
        {
            resolutions.Add((3840, 2160));
            resolutions.Add((2560, 1440));
            resolutions.Add((1920, 1080));
        }

        int[] hz = [24, 30, 50, 59, 60, 75, 100, 120, 144, 165, 240, 300];
        var modes = new List<DisplayModeOption>();
        var seen = new HashSet<string>();
        foreach (var (w, h) in resolutions)
        {
            foreach (var rate in hz)
            {
                if (w >= 3840 && rate > 120) continue;
                if (w >= 2560 && rate > 165) continue;
                var key = $"{w}x{h}@{rate}";
                if (!seen.Add(key)) continue;
                modes.Add(ToOption(w, h, rate, "EstimatedModeSuffix"));
            }
        }
        return modes;
    }

    private NativeWindows.DisplayModeInfo[] ReadRawModes(string name) => ReadRawModes(name, false);

    private NativeWindows.DisplayModeInfo[] ReadRawModes(string name, bool refresh)
    {
        if (!refresh && _rawModes.TryGetValue(name, out var cached)) return cached;
        return _rawModes[name] = NativeWindows.EnumerateDisplayModes(name);
    }

    public IDisposable BeginModeCacheBatch() => _modeStore.BeginBatch();

    private void PersistModes(string monitorName, List<DisplayModeOption> modes) =>
        _modeStore.Update(monitorName, modes.Select(m => new CachedDisplayMode(m.Width, m.Height, m.Frequency)));
}
