#Requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$DisableFirewallNotifications,
    [switch]$DisableUac,
    [switch]$ValidateOnly
)

# Only Setup's explicitly selected, interactive tasks invoke this helper. It is not installed,
# registered at startup or called by the app. Dot-sourcing defines functions for mocked tests.
Set-StrictMode -Version 2

function Get-OptionalWindowsSettingsPlan {
    param([bool]$Firewall, [bool]$Uac)
    [pscustomobject]@{
        DisableFirewallNotifications = $Firewall
        DisableUac = $Uac
        RequiresAdministrator = $Firewall -or $Uac
        FirewallProfiles = @('Private', 'Public')
        FirewallProperty = 'NotifyOnListen'
        FirewallValue = 'False'
        UacRegistryView = 'Registry64'
        UacValueName = 'EnableLUA'
        UacValue = 0
        AutomaticRestart = $false
    }
}

function Read-OptionalWindowsState {
    $profiles = @(Get-NetFirewallProfile -PolicyStore ActiveStore -ErrorAction Stop | ForEach-Object {
        [pscustomobject]@{
            Name = [string]$_.Name
            Enabled = [string]$_.Enabled
            NotifyOnListen = [string]$_.NotifyOnListen
            DefaultInboundAction = [string]$_.DefaultInboundAction
            DefaultOutboundAction = [string]$_.DefaultOutboundAction
        }
    })
    $machine = [Microsoft.Win32.RegistryKey]::OpenBaseKey(
        [Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64)
    try {
        $key = $machine.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System', $false)
        if ($null -eq $key) { throw 'The Windows UAC policy key is missing.' }
        try {
            $uac = @{}
            foreach ($name in $key.GetValueNames()) {
                $uac[$name] = [pscustomobject]@{
                    Kind = [string]$key.GetValueKind($name)
                    Value = ($key.GetValue($name) | ConvertTo-Json -Compress -Depth 8)
                }
            }
            $enabled = $key.GetValue('EnableLUA', $null)
            if ($null -eq $enabled -or ([int]$enabled -ne 0 -and [int]$enabled -ne 1)) {
                throw 'The current EnableLUA value is not supported.'
            }
            [pscustomobject]@{ Profiles = $profiles; EnableLUA = [int]$enabled; UacValues = $uac }
        }
        finally { $key.Dispose() }
    }
    finally { $machine.Dispose() }
}

function Disable-OptionalFirewallNotifications {
    Set-NetFirewallProfile -PolicyStore PersistentStore -Name Private,Public -NotifyOnListen False -ErrorAction Stop
}

function Disable-OptionalUac {
    $machine = [Microsoft.Win32.RegistryKey]::OpenBaseKey(
        [Microsoft.Win32.RegistryHive]::LocalMachine, [Microsoft.Win32.RegistryView]::Registry64)
    try {
        $key = $machine.OpenSubKey('SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System', $true)
        if ($null -eq $key) { throw 'The Windows UAC policy key is missing.' }
        try {
            $current = $key.GetValue('EnableLUA', $null)
            if ($null -eq $current -or ([int]$current -ne 0 -and [int]$current -ne 1)) {
                throw 'The current EnableLUA value is not supported.'
            }
            if ([int]$current -eq 0) { return $false }
            $key.SetValue('EnableLUA', 0, [Microsoft.Win32.RegistryValueKind]::DWord)
            $key.Flush()
            return $true
        }
        finally { $key.Dispose() }
    }
    finally { $machine.Dispose() }
}

function New-OptionalWindowsSettingsResult {
    param([bool]$Firewall, [bool]$Uac)
    [pscustomobject]@{
        Completed = $false
        ExitCode = 0
        RestartNeeded = $false
        Firewall = $(if ($Firewall) { 'Pending' } else { 'NotRequested' })
        Uac = $(if ($Uac) { 'Pending' } else { 'NotRequested' })
        Error = ''
    }
}

function Write-OptionalWindowsSettingsResult {
    param([Parameter(Mandatory=$true)][string]$Path, [Parameter(Mandatory=$true)]$Result)
    $errorText = ([string]$Result.Error).Replace("`r", ' ').Replace("`n", ' ')
    $content = @(
        '[Result]',
        ('Completed=' + [int][bool]$Result.Completed),
        ('ExitCode=' + [int]$Result.ExitCode),
        ('RestartNeeded=' + [int][bool]$Result.RestartNeeded),
        ('Firewall=' + $Result.Firewall),
        ('Uac=' + $Result.Uac),
        ('Error=' + $errorText)
    ) -join "`r`n"
    $temporary = $Path + '.tmp'
    try {
        # A BOM makes this INI readable by Windows' Unicode GetPrivateProfile* APIs in Setup.
        $encoding = [Text.Encoding]::Unicode
        $bytes = $encoding.GetPreamble() + $encoding.GetBytes($content + "`r`n")
        $stream = [IO.File]::Open($temporary, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) }
        finally { $stream.Dispose() }
        # Windows PowerShell 5.1 otherwise binds $null to an empty backup filename.
        if ([IO.File]::Exists($Path)) { [IO.File]::Replace($temporary, $Path, [NullString]::Value) }
        else { [IO.File]::Move($temporary, $Path) }
    }
    finally { if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) } }
}

function Assert-OptionalWindowsInvariants {
    param($Before, $After, [bool]$FirewallRequested, [bool]$UacRequested)
    foreach ($old in $Before.Profiles) {
        $new = @($After.Profiles | Where-Object { $_.Name -eq $old.Name })
        if ($new.Count -ne 1 -or $new[0].Enabled -ne $old.Enabled -or
            $new[0].DefaultInboundAction -ne $old.DefaultInboundAction -or
            $new[0].DefaultOutboundAction -ne $old.DefaultOutboundAction) {
            throw 'Firewall enabled state or default rules changed unexpectedly.'
        }
        if ((!$FirewallRequested -or $old.Name -notin @('Private', 'Public')) -and
            $new[0].NotifyOnListen -ne $old.NotifyOnListen) {
            throw 'A notification setting outside the requested profiles changed.'
        }
    }
    foreach ($name in @($Before.UacValues.Keys) + @($After.UacValues.Keys) | Select-Object -Unique) {
        if ($UacRequested -and $name -eq 'EnableLUA') { continue }
        if (!$Before.UacValues.ContainsKey($name) -or !$After.UacValues.ContainsKey($name) -or
            $Before.UacValues[$name].Kind -ne $After.UacValues[$name].Kind -or
            $Before.UacValues[$name].Value -ne $After.UacValues[$name].Value) {
            throw 'A UAC policy outside EnableLUA changed unexpectedly.'
        }
    }
}

function Invoke-OptionalWindowsSettings {
    param(
        [bool]$Firewall,
        [bool]$Uac,
        [scriptblock]$ReadState = { Read-OptionalWindowsState },
        [scriptblock]$SetFirewall = { Disable-OptionalFirewallNotifications },
        [scriptblock]$SetUac = { Disable-OptionalUac },
        [scriptblock]$Progress = { param($Result) }
    )
    $result = New-OptionalWindowsSettingsResult $Firewall $Uac
    if (!$Firewall -and !$Uac) { $result.Completed = $true; return $result }
    & $Progress $result
    try { $before = & $ReadState }
    catch {
        $result.Error = 'No changes were attempted: ' + $_.Exception.Message
        if ($Firewall) { $result.Firewall = 'Failed' }
        if ($Uac) { $result.Uac = 'Failed' }
        $result.ExitCode = 2
        $result.Completed = $true
        & $Progress $result
        return $result
    }

    if ($Firewall) {
        try { $null = & $SetFirewall; $result.Firewall = 'Applied' }
        catch { $result.Firewall = 'Failed'; $result.Error += 'Firewall: ' + $_.Exception.Message + '; ' }
        & $Progress $result
    }
    if ($Uac) {
        try {
            $result.RestartNeeded = [bool](& $SetUac)
            $result.Uac = $(if ($result.RestartNeeded) { 'Applied' } else { 'AlreadyApplied' })
        }
        catch { $result.Uac = 'Failed'; $result.Error += 'UAC: ' + $_.Exception.Message + '; ' }
        & $Progress $result
    }

    try {
        $after = & $ReadState
        if ($Uac -and $before.EnableLUA -eq 1 -and $after.EnableLUA -eq 0) { $result.RestartNeeded = $true }
        Assert-OptionalWindowsInvariants $before $after $Firewall $Uac
        if ($Firewall -and @($after.Profiles | Where-Object { $_.Name -in @('Private', 'Public') -and $_.NotifyOnListen -eq 'False' }).Count -ne 2) {
            $result.Firewall = 'Failed'
            throw 'The firewall notification setting is not effective; a Windows policy may override it.'
        }
        if ($Uac -and $after.EnableLUA -ne 0) {
            $result.Uac = 'Failed'
            throw 'The EnableLUA setting could not be verified.'
        }
    }
    catch { $result.Error += 'Verification: ' + $_.Exception.Message + '; ' }

    $result.Completed = $true
    if ($result.Error) { $result.ExitCode = 2 }
    elseif ($result.RestartNeeded) { $result.ExitCode = 3010 }
    & $Progress $result
    return $result
}

if ($MyInvocation.InvocationName -ne '.') {
    $plan = Get-OptionalWindowsSettingsPlan ([bool]$DisableFirewallNotifications) ([bool]$DisableUac)
    if ($ValidateOnly) { $plan | ConvertTo-Json -Depth 4; exit 0 }
    if (!$plan.RequiresAdministrator) { exit 0 }
    $resultPath = Join-Path $PSScriptRoot 'OptionalWindowsSettings.result.ini'
    try {
        $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
        if (!$principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Administrator permission is required.' }
        $progress = { param($value) Write-OptionalWindowsSettingsResult $resultPath $value }.GetNewClosure()
        $result = Invoke-OptionalWindowsSettings -Firewall ([bool]$DisableFirewallNotifications) -Uac ([bool]$DisableUac) -Progress $progress
        exit $result.ExitCode
    }
    catch {
        $result = New-OptionalWindowsSettingsResult ([bool]$DisableFirewallNotifications) ([bool]$DisableUac)
        $result.ExitCode = 2
        $result.Completed = $true
        $result.Error = $_.Exception.Message
        try { Write-OptionalWindowsSettingsResult $resultPath $result } catch { }
        exit 2
    }
}
