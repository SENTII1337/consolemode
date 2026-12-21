namespace ConsoleMode.Services;

internal enum ConsoleLayer
{
    Page, Settings, Role, Picker, Tour, Shortcut, ControllerTest, Session, Transition, Intro, Dialog
}

/// <summary>Mirror the stacking order in ConsoleHomeView. The update notice is a banner on
/// the page, so it remains reachable from System but never takes focus over a dialog.</summary>
internal readonly record struct ConsoleNavigation(
    bool Dialog = false, bool Intro = false, bool Session = false, bool ControllerTest = false,
    bool Shortcut = false, bool Tour = false, bool Picker = false, bool Role = false,
    bool Settings = false, bool Update = false, bool Transition = false)
{
    internal ConsoleLayer Layer =>
        Dialog ? ConsoleLayer.Dialog :
        Intro ? ConsoleLayer.Intro :
        Transition ? ConsoleLayer.Transition :
        Session ? ConsoleLayer.Session :
        ControllerTest ? ConsoleLayer.ControllerTest :
        Shortcut ? ConsoleLayer.Shortcut :
        Tour ? ConsoleLayer.Tour :
        Picker ? ConsoleLayer.Picker :
        Role ? ConsoleLayer.Role :
        Settings && !Update ? ConsoleLayer.Settings :
        ConsoleLayer.Page;

    internal bool CanSwitchTabs => Layer is ConsoleLayer.Page or ConsoleLayer.Settings;
    internal bool CanUseMenuShortcut => Layer == ConsoleLayer.Page && !Update && !Settings;
    internal bool CanShowActionHint(bool canStart) => Layer == ConsoleLayer.Settings || canStart && CanUseMenuShortcut;
    internal bool CanToggleSettings => CanSwitchTabs && !Update;
}
