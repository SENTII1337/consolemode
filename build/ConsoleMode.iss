; Console Mode — per-user installer; selected Windows tasks elevate only their helper.
; Built by build\Publish-ConsoleMode.ps1:
;   ISCC /DAppVersion=1.3.0 /DSourceDir=<publish folder> /DOutputDir=<dist> /DArch=x64 ConsoleMode.iss

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef AppNumericVersion
  #define AppNumericVersion "0.0.0.0"
#endif
#ifndef SourceDir
  #error SourceDir (the dotnet publish folder) is required
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif
#ifndef Arch
  #define Arch "x64"
#endif

#define AppName "Console Mode"
#define AppExe "ConsoleMode.exe"
#define OptionalWindowsSettingsSha256 GetSHA256OfFile(AddBackslash(SourcePath) + "Apply-OptionalWindowsSettings.ps1")

[Setup]
; Keep this AppId forever: it is how updates find the existing install.
AppId={{6C1C3E8B-4F0E-4E0B-9C62-3A7E1D0C5B21}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppNumericVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=SENTII1337
AppPublisherURL=https://github.com/SENTII1337/consolemode
AppSupportURL=https://github.com/SENTII1337/consolemode/issues
AppUpdatesURL=https://github.com/SENTII1337/consolemode/releases
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
#if Arch == "arm64"
ArchitecturesAllowed=arm64
ArchitecturesInstallIn64BitMode=arm64
#elif Arch == "x86"
ArchitecturesAllowed=x86compatible
#else
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
OutputDir={#OutputDir}
OutputBaseFilename=ConsoleMode-Setup-{#Arch}
SetupIconFile=..\assets\icon.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
; Always ask for the installer language, preselecting the Windows display language.
; Silent in-app updates skip the dialog and reuse the language of the previous install.
ShowLanguageDialog=yes
LanguageDetectionMethod=uilanguage
UsePreviousLanguage=yes
; Updates run silently from inside the app; close it through Restart Manager if it is still up.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"

[CustomMessages]
ptbr.OneClickShortcut=Atalho "Console Mode 1 Click" na Área de Trabalho (entra no modo console com 1 clique)
en.OneClickShortcut="Console Mode 1 Click" desktop shortcut (enters console mode in one click)
ptbr.StartWithWindows=Iniciar com o Windows (fica na bandeja)
en.StartWithWindows=Start with Windows (stays in the tray)
ptbr.LaunchApp=Abrir o Console Mode
en.LaunchApp=Open Console Mode
es.OneClickShortcut=Acceso directo "Console Mode 1 Click" en el escritorio (entra en modo consola con 1 clic)
es.StartWithWindows=Iniciar con Windows (queda en la bandeja)
es.LaunchApp=Abrir Console Mode
de.OneClickShortcut=Desktop-Verknüpfung "Console Mode 1 Click" (startet den Konsolenmodus mit einem Klick)
de.StartWithWindows=Mit Windows starten (läuft im Infobereich weiter)
de.LaunchApp=Console Mode öffnen
fr.OneClickShortcut=Raccourci « Console Mode 1 Click » sur le Bureau (passe en mode console en un clic)
fr.StartWithWindows=Démarrer avec Windows (reste dans la zone de notification)
fr.LaunchApp=Ouvrir Console Mode
ru.OneClickShortcut=Ярлык «Console Mode 1 Click» на рабочем столе (режим консоли в один клик)
ru.StartWithWindows=Запускать вместе с Windows (в области уведомлений)
ru.LaunchApp=Открыть Console Mode
pl.OneClickShortcut=Utwórz skrót „Console Mode 1 Click” na pulpicie
pl.StartWithWindows=Uruchamiaj Console Mode wraz z systemem Windows
pl.LaunchApp=Uruchom Console Mode

#include "WindowsSettingsMessages.iss"

[Tasks]
Name: "oneclick"; Description: "{cm:OneClickShortcut}"; Flags: unchecked
Name: "startup"; Description: "{cm:StartWithWindows}"; Flags: unchecked
Name: "disablefirewallnotifications"; Description: "{cm:TaskDisableFirewallNotifications}"; GroupDescription: "{cm:TaskWindowsSettingsGroup}"; Flags: unchecked checkedonce; Check: InteractiveWindowsSettings
Name: "disableuac"; Description: "{cm:TaskDisableUac}"; GroupDescription: "{cm:TaskWindowsSettingsGroup}"; Flags: unchecked checkedonce; Check: InteractiveWindowsSettings

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Tells the app it is installed: data goes to %LOCALAPPDATA%\ConsoleMode instead of next to the exe.
Source: "ConsoleMode.installed"; DestDir: "{app}"; Flags: ignoreversion
; Extracted only for selected interactive tasks; never installed or invoked by the application.
Source: "Apply-OptionalWindowsSettings.ps1"; Flags: dontcopy

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\Console Mode 1 Click"; Filename: "{app}\{#AppExe}"; Parameters: "--start"; \
    Comment: "Entra no modo console com 1 clique"; Tasks: oneclick

[Registry]
; Same value the app's "Iniciar com o Windows" toggle writes (StartupService).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; \
    ValueName: "ConsoleMode"; ValueData: """{app}\{#AppExe}"" --tray"; Tasks: startup; Flags: uninsdeletevalue
; The language chosen in the installer dialog; the app reads it on first run (StartupService.ReadInstallerLanguage).
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "pt-BR"; Languages: ptbr; Flags: uninsdeletekeyifempty uninsdeletevalue
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "en-US"; Languages: en; Flags: uninsdeletekeyifempty uninsdeletevalue
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "es-ES"; Languages: es; Flags: uninsdeletekeyifempty uninsdeletevalue
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "de-DE"; Languages: de; Flags: uninsdeletekeyifempty uninsdeletevalue
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "fr-FR"; Languages: fr; Flags: uninsdeletekeyifempty uninsdeletevalue
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "ru-RU"; Languages: ru; Flags: uninsdeletekeyifempty uninsdeletevalue
Root: HKCU; Subkey: "Software\ConsoleMode"; ValueType: string; ValueName: "Language"; ValueData: "pl-PL"; Languages: pl; Flags: uninsdeletekeyifempty uninsdeletevalue
; consolemode://start|stop|show links (ProtocolService registers the same keys at startup).
Root: HKCU; Subkey: "Software\Classes\consolemode"; ValueType: string; ValueData: "URL:Console Mode"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\consolemode"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\consolemode\DefaultIcon"; ValueType: string; ValueData: """{app}\{#AppExe}"",0"
Root: HKCU; Subkey: "Software\Classes\consolemode\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent
; In-app updates install with /SILENT: bring the app back afterwards.
Filename: "{app}\{#AppExe}"; Flags: nowait; Check: WizardSilent

[UninstallDelete]
Type: files; Name: "{app}\ConsoleMode.installed"
; User data in %LOCALAPPDATA%\ConsoleMode (config, screen backup) is kept on purpose.

[Code]
function InteractiveWindowsSettings: Boolean;
begin
  Result := not WizardSilent;
end;

procedure ApplyOptionalWindowsSettings;
var
  FirewallSelected, UacSelected, Completed, RestartNeeded, BeforeUacKnown: Boolean;
  HelperPath, ResultPath, Parameters, PowerShellPath, ResultError: String;
  ErrorCode, Iteration, HelperExitCode: Integer;
  BeforeUac, AfterUac: Cardinal;
  HelperLock: TFileStream;
begin
  { Selection from a previous install or /TASKS must never affect silent updates. }
  if WizardSilent then Exit;
  FirewallSelected := WizardIsTaskSelected('disablefirewallnotifications');
  UacSelected := WizardIsTaskSelected('disableuac');
  if not (FirewallSelected or UacSelected) then Exit;

  BeforeUacKnown := False;
  if UacSelected then
    BeforeUacKnown := RegQueryDWordValue(HKLM64,
      'SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System', 'EnableLUA', BeforeUac);
  RestartNeeded := False;
  HelperLock := nil;
  ResultPath := ExpandConstant('{tmp}\OptionalWindowsSettings.result.ini');
  try
    try
      ExtractTemporaryFile('Apply-OptionalWindowsSettings.ps1');
      HelperPath := ExpandConstant('{tmp}\Apply-OptionalWindowsSettings.ps1');
      { Hold the verified helper read-only until it finishes, preventing replacement after consent. }
      HelperLock := TFileStream.Create(HelperPath, fmOpenRead or fmShareDenyWrite);
      if CompareText(GetSHA256OfFile(HelperPath), '{#OptionalWindowsSettingsSha256}') <> 0 then
        RaiseException('Optional Windows settings helper integrity check failed');
      if FileExists(ResultPath) and not DeleteFile(ResultPath) then
        RaiseException('Cannot clear the previous optional settings result');

      Parameters := '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + HelperPath + '"';
      if FirewallSelected then Parameters := Parameters + ' -DisableFirewallNotifications';
      if UacSelected then Parameters := Parameters + ' -DisableUac';
      PowerShellPath := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
      if not ShellExec('runas', PowerShellPath, Parameters, ExpandConstant('{tmp}'),
        SW_HIDE, ewNoWait, ErrorCode) then
      begin
        Log(Format('Optional Windows settings: elevation failed (%d): %s', [ErrorCode, SysErrorMessage(ErrorCode)]));
        MsgBox(CustomMessage('WindowsSettingsCancelled'), mbInformation, MB_OK);
        Exit;
      end;

      Completed := False;
      { UAC consent has completed when ShellExec returns. Bound the settings operation to two minutes. }
      for Iteration := 1 to 1200 do
      begin
        if GetIniInt('Result', 'Completed', 0, 0, 1, ResultPath) = 1 then
        begin
          Completed := True;
          Break;
        end;
        Sleep(100);
      end;
      RestartNeeded := GetIniInt('Result', 'RestartNeeded', 0, 0, 1, ResultPath) = 1;
      HelperExitCode := GetIniInt('Result', 'ExitCode', 2, 0, 65535, ResultPath);
      ResultError := GetIniString('Result', 'Error', '', ResultPath);
      Log(Format('Optional Windows settings: completed=%d, code=%d, firewall=%s, uac=%s, details=%s', [Ord(Completed),
        HelperExitCode, GetIniString('Result', 'Firewall', 'Unknown', ResultPath),
        GetIniString('Result', 'Uac', 'Unknown', ResultPath), ResultError]));
      if not Completed then Log('Optional Windows settings: two-minute result timeout; completion is unknown');
      if not Completed or ((HelperExitCode <> 0) and (HelperExitCode <> 3010)) then
        MsgBox(CustomMessage('WindowsSettingsFailure'), mbError, MB_OK);
    except
      Log('Optional Windows settings: ' + GetExceptionMessage);
      MsgBox(CustomMessage('WindowsSettingsFailure'), mbError, MB_OK);
    end;
  finally
    if HelperLock <> nil then HelperLock.Free;
    { Confirm the actual registry change even if writing the result failed after the change. }
    if UacSelected and BeforeUacKnown and (BeforeUac = 1) and
      RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System', 'EnableLUA', AfterUac) then
      if AfterUac = 0 then RestartNeeded := True;
    if RestartNeeded then
      MsgBox(CustomMessage('WindowsSettingsRestartNeeded'), mbInformation, MB_OK);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then ApplyOptionalWindowsSettings;
end;
