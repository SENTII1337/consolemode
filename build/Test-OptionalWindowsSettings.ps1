#Requires -Version 5.1
[CmdletBinding()]
param()

# Exercises the real operation coordinator with in-memory Windows backends only.
# No registry, firewall, elevation or restart operation is invoked by these tests.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Apply-OptionalWindowsSettings.ps1')
# Fail closed if a test accidentally omits its injected backend.
function Read-OptionalWindowsState { throw 'Real Windows state reads are forbidden in mock tests.' }
function Disable-OptionalFirewallNotifications { throw 'Real firewall writes are forbidden in mock tests.' }
function Disable-OptionalUac { throw 'Real UAC writes are forbidden in mock tests.' }
$script:Passed = 0

function Assert-Equal($Expected, $Actual, [string]$Because) {
    if ($Expected -ne $Actual) { throw "$Because (expected '$Expected', got '$Actual')" }
}

function Reset-MockWindows {
    $script:MockEnableLUA = 1
    $script:MockConsent = 5
    $script:MockSecureDesktop = 1
    $script:MockProfiles = @(
        [pscustomobject]@{Name='Domain'; Enabled='True'; NotifyOnListen='True'; DefaultInboundAction='Block'; DefaultOutboundAction='Allow'},
        [pscustomobject]@{Name='Private'; Enabled='True'; NotifyOnListen='True'; DefaultInboundAction='Block'; DefaultOutboundAction='Allow'},
        [pscustomobject]@{Name='Public'; Enabled='True'; NotifyOnListen='True'; DefaultInboundAction='Block'; DefaultOutboundAction='Allow'}
    )
    $script:ReadCalls = 0
    $script:FirewallCalls = 0
    $script:UacCalls = 0
    $script:Progress = @()
}

function Read-MockWindows {
    $script:ReadCalls++
    [pscustomobject]@{
        Profiles = @($script:MockProfiles | Select-Object Name,Enabled,NotifyOnListen,DefaultInboundAction,DefaultOutboundAction)
        EnableLUA = $script:MockEnableLUA
        UacValues = @{
            EnableLUA = [pscustomobject]@{Kind='DWord'; Value=[string]$script:MockEnableLUA}
            ConsentPromptBehaviorAdmin = [pscustomobject]@{Kind='DWord'; Value=[string]$script:MockConsent}
            PromptOnSecureDesktop = [pscustomobject]@{Kind='DWord'; Value=[string]$script:MockSecureDesktop}
        }
    }
}

function Set-MockFirewall {
    $script:FirewallCalls++
    foreach ($profile in $script:MockProfiles) {
        if ($profile.Name -in @('Private','Public')) { $profile.NotifyOnListen = 'False' }
    }
}

function Set-MockUac {
    $script:UacCalls++
    if ($script:MockEnableLUA -eq 0) { return $false }
    $script:MockEnableLUA = 0
    return $true
}

function Save-MockProgress($Result) {
    $script:Progress += [pscustomobject]@{
        Completed = $Result.Completed; Firewall = $Result.Firewall
        Uac = $Result.Uac; RestartNeeded = $Result.RestartNeeded
    }
}

function Test-Case([string]$Name, [scriptblock]$Test) {
    Reset-MockWindows
    & $Test
    $script:Passed++
    Write-Output "PASS: $Name"
}

$backend = @{
    ReadState = { Read-MockWindows }
    SetFirewall = { Set-MockFirewall }
    SetUac = { Set-MockUac }
    Progress = { param($value) Save-MockProgress $value }
}

Test-Case 'No selected tasks do not read or write Windows settings' {
    $result = Invoke-OptionalWindowsSettings -Firewall $false -Uac $false @backend
    Assert-Equal 0 $result.ExitCode 'No-op succeeds'
    Assert-Equal $true $result.Completed 'No-op completes'
    Assert-Equal 0 $script:ReadCalls 'No Windows read is needed'
    Assert-Equal 0 $script:FirewallCalls 'No firewall write'
    Assert-Equal 0 $script:UacCalls 'No UAC write'
    Assert-Equal $false (Get-OptionalWindowsSettingsPlan $false $false).RequiresAdministrator 'No elevation needed'
}

Test-Case 'Firewall-only selection changes notifications and preserves all UAC policies' {
    $result = Invoke-OptionalWindowsSettings -Firewall $true -Uac $false @backend
    Assert-Equal 0 $result.ExitCode 'Firewall-only succeeds'
    Assert-Equal 1 $script:FirewallCalls 'One notification update'
    Assert-Equal 0 $script:UacCalls 'UAC is not touched'
    Assert-Equal 'True' $script:MockProfiles[0].NotifyOnListen 'Domain notification preference is preserved'
    Assert-Equal 'False' $script:MockProfiles[1].NotifyOnListen 'Private notification is disabled'
    Assert-Equal 'False' $script:MockProfiles[2].NotifyOnListen 'Public notification is disabled'
    Assert-Equal 1 $script:MockEnableLUA 'UAC remains enabled'
    Assert-Equal $false $result.RestartNeeded 'No firewall restart'
}

Test-Case 'UAC-only selection requests a manual restart only after the actual change' {
    $result = Invoke-OptionalWindowsSettings -Firewall $false -Uac $true @backend
    Assert-Equal 3010 $result.ExitCode 'Actual UAC change reports restart'
    Assert-Equal $true $result.RestartNeeded 'Restart is needed'
    Assert-Equal 0 $script:FirewallCalls 'Firewall is not touched'
    Assert-Equal 0 $script:MockEnableLUA 'Requested UAC value is applied'
    Assert-Equal 5 $script:MockConsent 'Consent behavior remains unchanged'
    Assert-Equal 1 $script:MockSecureDesktop 'Secure desktop preference remains unchanged'
}

Test-Case 'Already-disabled UAC does not report a new restart requirement' {
    $script:MockEnableLUA = 0
    $result = Invoke-OptionalWindowsSettings -Firewall $false -Uac $true @backend
    Assert-Equal 0 $result.ExitCode 'Already applied succeeds'
    Assert-Equal 'AlreadyApplied' $result.Uac 'No new UAC change'
    Assert-Equal $false $result.RestartNeeded 'No new restart requirement'
}

Test-Case 'Both selected tasks are applied and stage results are recorded' {
    $result = Invoke-OptionalWindowsSettings -Firewall $true -Uac $true @backend
    Assert-Equal 3010 $result.ExitCode 'Both succeeded with UAC restart needed'
    Assert-Equal 'Applied' $result.Firewall 'Firewall applied'
    Assert-Equal 'Applied' $result.Uac 'UAC applied'
    Assert-Equal $false $script:Progress[0].Completed 'Initial progress is not final'
    Assert-Equal $true $script:Progress[-1].Completed 'Final progress is complete'
}

Test-Case 'A failed notification update still reports an actual UAC change and restart' {
    $result = Invoke-OptionalWindowsSettings -Firewall $true -Uac $true -ReadState $backend.ReadState `
        -SetFirewall { throw 'Mock notification failure' } -SetUac $backend.SetUac -Progress $backend.Progress
    Assert-Equal 2 $result.ExitCode 'Partial result is a failure'
    Assert-Equal 'Failed' $result.Firewall 'Failed stage is visible'
    Assert-Equal 'Applied' $result.Uac 'Successful stage is visible'
    Assert-Equal $true $result.RestartNeeded 'Partial failure still needs restart after UAC change'
}

Test-Case 'A backend exception after writing UAC is detected by final state readback' {
    $result = Invoke-OptionalWindowsSettings -Firewall $false -Uac $true -ReadState $backend.ReadState `
        -SetUac { $script:MockEnableLUA=0; throw 'Mock failure after registry write' } -Progress $backend.Progress
    Assert-Equal 2 $result.ExitCode 'Write-stage failure remains visible'
    Assert-Equal $true $result.RestartNeeded 'Readback proves the UAC change despite the exception'
}

Test-Case 'Initial state read failure prevents every setting write' {
    $result = Invoke-OptionalWindowsSettings -Firewall $true -Uac $true -ReadState { throw 'Mock read failure' } `
        -SetFirewall $backend.SetFirewall -SetUac $backend.SetUac
    Assert-Equal 2 $result.ExitCode 'Cannot verify initial settings'
    Assert-Equal 0 $script:FirewallCalls 'No firewall mutation after failed preflight'
    Assert-Equal 0 $script:UacCalls 'No UAC mutation after failed preflight'
}

Test-Case 'Policy override is a failure instead of claiming notifications are disabled' {
    $result = Invoke-OptionalWindowsSettings -Firewall $true -Uac $false -ReadState $backend.ReadState `
        -SetFirewall { } -Progress $backend.Progress
    Assert-Equal 2 $result.ExitCode 'Unchanged effective policy is a failure'
    Assert-Equal 'Failed' $result.Firewall 'Failed readback is visible'
}

Test-Case 'Changes to other UAC policies are rejected by invariant verification' {
    $result = Invoke-OptionalWindowsSettings -Firewall $false -Uac $true -ReadState $backend.ReadState `
        -SetUac { $script:MockEnableLUA=0; $script:MockSecureDesktop=0; return $true }
    Assert-Equal 2 $result.ExitCode 'An unrelated policy change is rejected'
    Assert-Equal $true $result.RestartNeeded 'Actual UAC change is still reported'
}

Test-Case 'Changes to firewall protection are rejected by invariant verification' {
    $result = Invoke-OptionalWindowsSettings -Firewall $true -Uac $false -ReadState $backend.ReadState `
        -SetFirewall { Set-MockFirewall; $script:MockProfiles[1].Enabled='False' }
    Assert-Equal 2 $result.ExitCode 'Disabling firewall protection is rejected'
}

$testRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) ('cm-optional-settings-' + [guid]::NewGuid().ToString('N'))))
[IO.Directory]::CreateDirectory($testRoot) | Out-Null
try {
    $path = Join-Path $testRoot 'result.ini'
    $result = New-OptionalWindowsSettingsResult $true $true
    Write-OptionalWindowsSettingsResult $path $result
    $result.Completed=$true; $result.ExitCode=3010; $result.RestartNeeded=$true; $result.Error="line one`r`nline two"
    Write-OptionalWindowsSettingsResult $path $result
    $bytes=[IO.File]::ReadAllBytes($path)
    Assert-Equal 255 $bytes[0] 'INI has a UTF-16 BOM'
    Assert-Equal 254 $bytes[1] 'INI has a UTF-16 BOM'
    $text=[IO.File]::ReadAllText($path)
    if (!$text.Contains('Completed=1') -or !$text.Contains('RestartNeeded=1') -or !$text.Contains('Error=line one  line two')) {
        throw 'Final result INI did not preserve the stage state or flatten error newlines.'
    }
    Assert-Equal $false ([IO.File]::Exists($path+'.tmp')) 'Atomic result write leaves no partial file'
    $script:Passed++
    Write-Output 'PASS: Atomic result INI preserves completion, restart and safe error text'
}
finally {
    $expectedRoot=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\cm-optional-settings-'
    if (!$testRoot.StartsWith($expectedRoot,[StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected test cleanup path' }
    [IO.Directory]::Delete($testRoot,$true)
}

Write-Output "$script:Passed optional Windows settings tests passed; all setting writes were mocked."
