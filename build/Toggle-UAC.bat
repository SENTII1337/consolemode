@echo off
setlocal EnableExtensions DisableDelayedExpansion
title Toggle User Account Control

rem Standalone, interactive utility. Console Mode never runs this script.
rem Only EnableLUA is changed; all other UAC policies are preserved.
set "CM_UAC_SCRIPT=%~f0"
set "CM_UAC_KEY=HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System"
set "CM_UAC_REG=%SystemRoot%\System32\reg.exe"
set "CM_UAC_PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
set "CM_UAC_ELEVATED_APPLY="

if /i "%~1"=="/check" goto CheckOnly
if /i "%~1"=="--check" goto CheckOnly
if /i "%~1"=="/apply" goto ElevatedApply
if not "%~1"=="" goto Usage

echo User Account Control - system-wide setting
echo.
echo Disabling UAC reduces Windows security for the entire computer.
echo A Windows restart is required after changing this setting.
echo This script never restarts Windows automatically.
echo.
call :ReadConfiguredValue
if errorlevel 1 goto ReadFailed
call :PrintConfiguredValue
echo.
echo 1 - Disable UAC
echo 2 - Enable UAC
echo 0 - Exit without changes
echo.
choice /c 120 /n /m "Choose [1,2,0]: "
if errorlevel 3 exit /b 0
if errorlevel 2 (
    set "CM_UAC_TARGET=1"
) else (
    set "CM_UAC_TARGET=0"
)
goto Apply

:ElevatedApply
if not "%~3"=="" goto Usage
set "CM_UAC_ELEVATED_APPLY=1"
if "%~2"=="0" (
    set "CM_UAC_TARGET=0"
) else if "%~2"=="1" (
    set "CM_UAC_TARGET=1"
) else (
    goto Usage
)

:Apply
call :IsAdministrator
if errorlevel 1 (
    if defined CM_UAC_ELEVATED_APPLY goto ElevationFailed
    goto Elevate
)
call :ReadConfiguredValue
if errorlevel 1 goto ReadFailed
set "CM_UAC_EXPECTED=0x%CM_UAC_TARGET%"
if /i "%CM_UAC_CURRENT%"=="%CM_UAC_EXPECTED%" (
    echo.
    echo The configured value already matches your selection. Nothing was changed.
    echo Restart Windows manually if you changed this setting earlier.
    goto Success
)
"%CM_UAC_REG%" add "%CM_UAC_KEY%" /v EnableLUA /t REG_DWORD /d %CM_UAC_TARGET% /f /reg:64 >nul 2>&1
if errorlevel 1 goto WriteFailed
call :ReadConfiguredValue
if errorlevel 1 goto VerifyFailed
if /i not "%CM_UAC_CURRENT%"=="%CM_UAC_EXPECTED%" goto VerifyFailed
echo.
echo The registry change was saved and verified.
call :PrintConfiguredValue
echo Restart Windows manually for the change to take effect.
goto Success

:Elevate
echo.
echo Administrator approval is required. Accept the Windows UAC prompt to continue.
"%CM_UAC_PS%" -NoLogo -NoProfile -NonInteractive -Command "try { $p = Start-Process -FilePath $env:CM_UAC_SCRIPT -ArgumentList @('/apply', $env:CM_UAC_TARGET) -Verb RunAs -Wait -PassThru -ErrorAction Stop; exit $p.ExitCode } catch { Write-Host 'Elevation was cancelled or failed. No settings were changed by this process.'; exit 1 }"
if errorlevel 1 goto ElevationFailed
exit /b 0

:CheckOnly
if not "%~2"=="" goto Usage
call :ReadConfiguredValue
if errorlevel 1 (
    echo ERROR: Cannot read the 64-bit EnableLUA registry value.
    exit /b 1
)
call :PrintConfiguredValue
echo Read-only check completed. No settings were changed.
exit /b 0

:ReadConfiguredValue
set "CM_UAC_CURRENT="
for /f "tokens=3" %%V in ('""%CM_UAC_REG%" query "%CM_UAC_KEY%" /v EnableLUA /reg:64"') do set "CM_UAC_CURRENT=%%V"
if /i "%CM_UAC_CURRENT%"=="0x0" exit /b 0
if /i "%CM_UAC_CURRENT%"=="0x1" exit /b 0
exit /b 1

:PrintConfiguredValue
if /i "%CM_UAC_CURRENT%"=="0x0" (
    echo Configured UAC value: disabled ^(EnableLUA=0^).
) else (
    echo Configured UAC value: enabled ^(EnableLUA=1^).
)
exit /b 0

:IsAdministrator
"%CM_UAC_PS%" -NoLogo -NoProfile -NonInteractive -Command "$p = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()); if ($p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { exit 0 } else { exit 1 }" >nul 2>&1
exit /b %errorlevel%

:ReadFailed
echo.
echo ERROR: Cannot read a supported 64-bit EnableLUA registry value.
echo No settings were changed.
goto Failure

:WriteFailed
echo.
echo ERROR: Windows denied the registry change. Check administrator rights or policy restrictions.
goto Failure

:VerifyFailed
echo.
echo ERROR: The requested registry value could not be verified.
echo Check the configured value before restarting Windows.
goto Failure

:ElevationFailed
echo.
echo ERROR: The elevated operation did not complete successfully.
goto Failure

:Usage
echo Usage: Toggle-UAC.bat
echo        Toggle-UAC.bat /check
echo Run without arguments for the interactive menu.
exit /b 2

:Success
echo.
pause
exit /b 0

:Failure
echo.
pause
exit /b 1
