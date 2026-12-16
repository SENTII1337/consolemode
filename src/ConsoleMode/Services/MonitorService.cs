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
        path => File.Exists(path) ? RecoveryFile.ReadText(path, RecoveryFile.JournalBytes) : null,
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


    internal DesktopSnapshot SaveBackup()
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (attempt > 0) Thread.Sleep(250);
            if (DesktopSnapshot.Capture(CurrentLayout()) is not { } desktop) continue;
            RecoveryFile.WriteText(AppPaths.BackupMonitorConfig, desktop.Layout, RecoveryFile.LayoutBytes);
            return desktop;
        }
        throw new InvalidOperationException(LocalizationService.Get("DesktopSnapshotUnavailable"));
    }

    public void SaveBackupMeta(MonitorRestoreContext meta)
    {
        RecoveryFile.WriteText(AppPaths.BackupMonitorMeta, JsonSerializer.Serialize(meta, JsonUtil.Options));
    }

    public MonitorRestoreContext GetRestoreContext(ConsoleRuntimeState state)
    {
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
            var meta = JsonSerializer.Deserialize<MonitorBackupMeta>(RecoveryFile.ReadText(AppPaths.BackupMonitorMeta), JsonUtil.Options);
            if (meta is null) return ctx;
            if (!string.IsNullOrWhiteSpace(meta.OriginalPrimary)) ctx.OriginalPrimary = meta.OriginalPrimary;
            ctx.FocusWasInactive = meta.FocusWasInactive;
            if (!string.IsNullOrWhiteSpace(meta.FocusMonitor)) ctx.FocusMonitor = meta.FocusMonitor;
            if (meta.HideMonitors is { Count: > 0 }) ctx.HideMonitors = [.. meta.HideMonitors];
            if (!string.IsNullOrWhiteSpace(meta.HideStrategy)) ctx.HideStrategy = meta.HideStrategy;
        }
        catch { /* keep in-memory context */ }

        return ctx;
    }

    internal RestoreResult RestoreBackup(ConsoleRuntimeState state, SessionDisplays? displays)
    {
        var result = new RestoreResult();
        if (displays is null && !File.Exists(AppPaths.BackupMonitorConfig))
        {
            result.Success = false;
            result.Issues.Add($"Backup de monitores não encontrado: {AppPaths.BackupMonitorConfig}");
            return result;
        }

        var saved = displays?.ReadLayout() ?? GetBackupMonitorSpecs(AppPaths.BackupMonitorConfig);
        if (!DesktopSnapshot.CanRestore(saved))
        {
            result.Success = false;
            result.Issues.Add("Backup de telas incompleto ou sem nenhuma tela ativa. Mantendo a imagem atual.");
            return result;
        }

        var context = displays?.Context ?? GetRestoreContext(state);
        DisplayRestorePlan Read() => DisplayRestorePlan.Create(saved, context, CurrentLayout());
        var plan = Read();
        if (plan.PowerOn.Count > 0)
        {
            foreach (var name in plan.PowerOn) _backend.PowerOn(name);
            Thread.Sleep(300);
            plan = Read();
        }

        // Re-read identities after each change. An unplugged screen must never be
        // replaced by the one that happens to have inherited its old display number.
        for (var attempt = 0; !plan.Ready && attempt < 3; attempt++)
        {
            if (attempt == 0)
            {
                if (plan.Enable.Count > 0) _backend.Enable(plan.Enable);
            }
            else if (attempt == 1)
            {
                foreach (var name in plan.Enable)
                    if (Read().Enable.Contains(name)) _backend.Enable([name]);
            }
            else if (plan.CanExtendAll) CcdHelper.ExtendAll();
            else break;
            plan = WaitForPlan(Read, p => p.Ready || (p.Enable.Count > 0 && plan.Enable.Count == 0),
                attempt == 1 ? 3000 : 6000);
        }

        if (plan.Ready)
        {
            plan = RestorePrimary(Read, plan);
            plan = DetachExtras(Read, plan);
        }
        // Positions and modes go back together. The driver can round a video rate
        // down by one Hz, or bring a detached screen back when it applies the layout.
        for (var attempt = 1; plan.Ready && attempt <= 3; attempt++)
        {
            if (plan.Misplaced.Count == 0 && plan.WrongModes.Count == 0) break;
            _backend.LoadLayout(plan.Active);
            plan = DisplayRestorePlan.AfterChange(Read, Thread.Sleep);
            if (plan.WrongModes.Count > 0 || plan.Misplaced.Count > 0)
                AppLog.Write($"Restore: modo ou posição fora do backup (tentativa {attempt}/3)");
        }

        if (plan.Ready && plan.Disable.Count > 0)
            plan = DetachExtras(Read, RestorePrimary(Read, plan));
        if (plan.Ready && plan.Misplaced.Count > 0)
        {
            var code = _backend.SetPositions(SavedPositions(plan.Active));
            AppLog.Write($"Restore: posições acertadas por CCD => {code}");
            plan = DisplayRestorePlan.AfterChange(Read, Thread.Sleep, positionsOnly: true);
        }
        plan = RestorePrimary(Read, plan);
        // GDI restores the whole layout together but rounds the refresh rate.
        // Correct only the remaining differences, after re-reading each device.
        foreach (var id in plan.WrongRates.Keys.ToArray())
        {
            plan = Read();
            if (!plan.Ready || !plan.WrongRates.TryGetValue(id, out var timing)) continue;
            try { ApplyFocusMode(id, timing, persist: true); }
            catch (InvalidOperationException) { AppLog.Write($"Restore: frequência não confirmada em {timing.Key}"); }
            plan = Read();
        }
        if (!plan.Ready)
            result.Issues.Add($"Nem todos os monitores voltaram. Mantendo a tela de jogo ligada. Pendentes: {string.Join(", ", plan.Missing.Concat(plan.Enable))}");
        else
        {
            if (!plan.PrimaryRestored) result.Issues.Add($"Primário não confirmado em {plan.Primary}");
            if (plan.Disable.Count > 0) result.Issues.Add($"Não foi possível desconectar {string.Join(", ", plan.Disable)}");
            if (plan.Misplaced.Count > 0) result.Issues.Add($"Posição diferente do backup: {string.Join(", ", plan.Misplaced)}");
            if (plan.WrongModes.Count > 0) result.Issues.Add($"Modo ou rotação diferente do backup: {string.Join(", ", plan.WrongModes)}");
            if (plan.WrongRates.Count > 0) result.Issues.Add($"Frequência diferente do backup em {plan.WrongRates.Count} tela(s).");
        }
        ClearCache();
        result.Success = plan.Complete;
        AppLog.Write(result.Success ? "Restore: concluído com sucesso" : $"Restore: problemas: {string.Join(" | ", result.Issues)}");
        return result;
    }

    private static DisplayRestorePlan WaitForPlan(Func<DisplayRestorePlan> read, Func<DisplayRestorePlan, bool> done, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (true)
        {
            var plan = read();
            if (done(plan) || Environment.TickCount64 >= deadline) return plan;
            Thread.Sleep(400);
        }
    }

    private DisplayRestorePlan RestorePrimary(Func<DisplayRestorePlan> read, DisplayRestorePlan plan)
    {
        for (var attempt = 1; plan.Ready && !plan.PrimaryRestored && attempt <= 3; attempt++)
        {
            if (plan.Primary is not { } name) break;
            if (attempt == 2)
            {
                RestorePrimaryMode(name, plan.Active[name]);
                plan = read();
                if (!plan.Ready || plan.PrimaryRestored || plan.Primary is null) break;
                name = plan.Primary;
            }
            _backend.SetPrimary(name);
            plan = WaitForPlan(read, p => p.Ready && p.PrimaryRestored, 4000);
        }
        return plan;
    }

    private DisplayRestorePlan DetachExtras(Func<DisplayRestorePlan> read, DisplayRestorePlan plan)
    {
        for (var attempt = 1; plan.CanDetach && attempt <= 3; attempt++)
        {
            if (attempt == 1) _backend.Disable(plan.Disable);
            else
            {
                // Check the remaining desktop and target identity even for the fallback.
                foreach (var name in plan.Disable)
                {
                    var current = read();
                    if (!current.CanDetach || !current.Disable.Contains(name)) break;
                    AppLog.Write($"Restore: desconectar {name} por CCD => {CcdHelper.DetachDisplay(name)}");
                }
            }
            plan = WaitForPlan(read, p => p.Ready && p.Disable.Count == 0, 4000);
        }
        return plan;
    }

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



    internal static void WaitForDisplay(int milliseconds, CancellationToken token)
    {
        if (!token.CanBeCanceled) Thread.Sleep(milliseconds);
        else if (token.WaitHandle.WaitOne(milliseconds)) token.ThrowIfCancellationRequested();
    }

    public bool EnsureActive(string id, CancellationToken token = default) =>
        GameScreenReadiness.EnsureActive(id, CurrentLayout, name => _backend.Enable([name]), () =>
        {
            AppLog.Write($"Ativar {id}: a ativação direta não confirmou; usando ExtendAll");
            CcdHelper.ExtendAll();
        }, ms => WaitForDisplay(ms, token));

    /// <summary>Requires a real desktop surface, never EDID dimensions or a cached active flag.</summary>
    internal ReadyGameScreen? WaitForGameScreen(string stableId, bool makePrimary, IReadOnlyList<string>? disconnecting,
        CancellationToken token = default) =>
        GameScreenReadiness.Wait(stableId, CurrentLayout, DisplayScreens.GetBounds,
            makePrimary ? _backend.SetPrimary : null, ms => WaitForDisplay(ms, token), disconnecting);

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

    public MonitorInfo ApplyFocusMode(string id, SavedDisplayMode mode, bool persist = false,
        CancellationToken token = default, string? expectedPath = null)
    {
        token.ThrowIfCancellationRequested();
        if (mode.ExactRate.HasValue) expectedPath ??= GameScreenReadiness.Unique(CurrentLayout(), id)?.DevicePath;
        var result = GameDisplayMode.Apply(id, mode, CurrentLayout,
            (name, test) =>
            {
                token.ThrowIfCancellationRequested();
                return _backend.ChangeGameMode(name, mode, test, persist, expectedPath);
            }, ms => WaitForDisplay(ms, token), expectedPath);
        if (result?.ActiveLayout is not { } current)
        {
            AppLog.Write($"Telas: o Windows não confirmou o modo {mode.Key} em {id}");
            throw ModeUnavailable(mode);
        }
        AppLog.Write($"Telas: {result.Name} em {current.Width}x{current.Height}@{current.Frequency} (pedido {mode.Key})");
        return result;
    }

    internal bool CanRestoreMode(string id, string path, SavedDisplayMode mode)
    {
        var target = GameScreenReadiness.Unique(CurrentLayout(), id);
        return target is { IsActive: true } && target.DevicePath.Equals(path, StringComparison.OrdinalIgnoreCase)
            && GameDisplayMode.Matches(target, mode)
            && _backend.ChangeGameMode(target.Name, mode, testOnly: true, persist: false, path) == 0;
    }

    // A standalone menu applies a temporary mode first. Persist only the
    // confirmed device and mode, even if Windows changed the GDI number.
    internal void PersistVerifiedMode(string id, string path, SavedDisplayMode mode)
    {
        foreach (var test in new[] { true, false })
        {
            var target = GameScreenReadiness.Unique(CurrentLayout(), id);
            if (target is null || !target.StableId.Equals(id, StringComparison.OrdinalIgnoreCase)
                || !target.DevicePath.Equals(path, StringComparison.OrdinalIgnoreCase)
                || !GameDisplayMode.Matches(target, mode)
                || _backend.ChangeGameMode(target.Name, mode, test, persist: true, path) != 0)
                throw ModeUnavailable(mode);
        }
    }

    internal static InvalidOperationException ModeUnavailable(SavedDisplayMode mode) =>
        new(LocalizationService.Get("RequestedModeUnavailable", mode.Label));

    public List<DisplayModeOption> GetDisplayModes(MonitorInfo monitor)
    {
        lock (_gate)
        {
            var unique = _cache is not null && ReferenceEquals(GameScreenReadiness.Unique(_cache, monitor.StableId), monitor);
            var key = DisplayModeOptions.CacheKey(monitor) ?? monitor.Name;
            if (unique && _modesCache.TryGetValue(key, out var cached)) return cached;
            CachedDisplayMode[] live = [];
            try
            {
                if (unique) live = ConvertModes(ReadRawModes(monitor.Name));
            }
            catch { /* the display can disconnect during enumeration */ }
            var options = DisplayModeOptions.Build(monitor, live, _modeStore, unique);
            if (unique)
            {
                _modesCache[key] = options;
                _rawModes.Remove(monitor.Name);
            }
            return options;
        }
    }

    /// <summary>After HDMI wake there is no picker to draw. Retain the numeric modes only.</summary>
    internal void RememberDisplayModes(MonitorInfo monitor)
    {
        if (!monitor.IsActive || DisplayModeOptions.CacheKey(monitor) is not { } key) return;
        try
        {
            var live = NativeWindows.EnumerateDisplayModes(monitor.Name);
            if (live.Length > 0) _modeStore.Update(key, ConvertModes(live));
        }
        catch (Exception ex) { AppLog.Write($"Modos: não foi possível guardar a lista ({ex.GetType().Name})"); }
    }

    private static CachedDisplayMode[] ConvertModes(NativeWindows.DisplayModeInfo[] modes) =>
        Array.ConvertAll(modes, static m => new CachedDisplayMode(m.Width, m.Height, m.Frequency));

    internal static void UpdateFocusRect(string monitorName, ConsoleRuntimeState state) =>
        state.FocusMonitorRect = DisplayScreens.GetBounds(monitorName);

    private void RestorePrimaryMode(string name, Dictionary<string, string> spec)
    {
        if (!int.TryParse(spec.GetValueOrDefault("Width"), out var width) || width <= 0 ||
            !int.TryParse(spec.GetValueOrDefault("Height"), out var height) || height <= 0) return;
        int.TryParse(spec.GetValueOrDefault("DisplayFrequency") ?? spec.GetValueOrDefault("Frequency"), out var frequency);
        int.TryParse(spec.GetValueOrDefault("BitsPerPixel"), out var bits);
        if (NativeDisplays.QueueMode(name, width, height, frequency, bits, null, null) == 0)
        {
            var code = NativeDisplays.ApplyPending();
            if (code != 0) AppLog.Write($"Telas: restaurar modo do primário {name} => {code}");
        }
    }



    private static Dictionary<string, Dictionary<string, string>> GetBackupMonitorSpecs(string path) =>
        DisplayIdentity.ParseLayout(RecoveryFile.ReadText(path, RecoveryFile.LayoutBytes).Split(
            ['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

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

    private NativeWindows.DisplayModeInfo[] ReadRawModes(string name)
    {
        if (_rawModes.TryGetValue(name, out var cached)) return cached;
        return _rawModes[name] = NativeWindows.EnumerateDisplayModes(name);
    }

    public IDisposable BeginModeCacheBatch() => _modeStore.BeginBatch();
}
