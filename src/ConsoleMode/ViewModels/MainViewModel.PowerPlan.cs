using ConsoleMode.Native;
using ConsoleMode.Services;

namespace ConsoleMode.ViewModels;

public partial class MainViewModel
{
    private PowerPlan[] _powerPlans = [];
    private bool _readingPlans;

    public bool CanChoosePowerPlan => _powerPlans.Length > 1 || _loadedConfig.SessionPowerPlan is not null;
    public string PowerPlanText => _loadedConfig.SessionPowerPlan is { } id
        ? _powerPlans.FirstOrDefault(plan => plan.Id.ToString("D") == id)?.Name
            ?? LocalizationService.Get("ControllerWakeUnavailable")
        : LocalizationService.Get("DisplayNoChange");

    private void NotifyPowerPlan()
    {
        OnPropertyChanged(nameof(PowerPlanText));
        OnPropertyChanged(nameof(CanChoosePowerPlan));
    }

    private void RefreshPerformanceSettings()
    {
        _ = RefreshRtssAsync();
        if (!_readingPlans && !IsConsoleActive) _ = ReadPowerPlansAsync();
    }

    private async Task ReadPowerPlansAsync()
    {
        _readingPlans = true;
        try { _powerPlans = (await Task.Run(PowerSchemes.Read))?.Plans ?? []; }
        catch (Exception ex)
        {
            _powerPlans = [];
            AppLog.Write($"evento=energia consulta={ex.GetType().Name}");
        }
        finally { _readingPlans = false; }
        NotifyPowerPlan();
    }

    private void SavePowerPlan(string selection)
    {
        if (SessionInProgress || !CanChoosePowerPlan) return;
        if (selection.Length > 0 && !_powerPlans.Any(plan => plan.Id.ToString("D") == selection)) return;
        var config = BuildConfig();
        config.SessionPowerPlan = PowerPlanSession.Normalize(selection);
        if (TrySave(config)) NotifyPowerPlan();
    }
}
