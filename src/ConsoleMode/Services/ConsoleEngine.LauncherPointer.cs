namespace ConsoleMode.Services;

public sealed partial class ConsoleEngine
{
    private readonly Native.SteamLauncherPointerReader _steamPointerReader = new();
    private readonly LauncherPointerSession _launcherPointer = new();

    internal LauncherPointerProfile? LauncherPointer => _launcherPointer.Profile;
    internal bool LauncherMouseEnabled => _launcherPointer.Enabled;
    internal string LauncherExecutable => LauncherPointer?.Executable ?? "";
    internal string LauncherDirectory => LauncherPointer?.Directory ?? "";

    internal void SetSteamLauncherMouse(bool enabled)
    {
        _launcherPointer.SetEnabled(enabled);
    }

    private void ResetLauncherPointer()
    {
        _launcherPointer.Direct(null);
    }

    private void RefreshSteamLauncherPointer()
    {
        _launcherPointer.Refresh(() => State.IsActive && State.ModeLaunched ? _steamPointerReader.Read() : null);
    }
}
