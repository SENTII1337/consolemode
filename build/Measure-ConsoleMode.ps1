#Requires -Version 5.1
<# Read-only process measurements. CPU percentage is relative to one logical core.
# Run each scenario with the same controller, display layout and app settings.
# Let the app settle before sampling; do not compare a cold start with a warm process.
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$TargetProcessId,
    [ValidateSet('Tray', 'Menu', 'Game', 'ControllerMouse')]
    [string]$Scenario = 'Tray',
    [ValidateRange(1, 100)]
    [int]$Samples = 3,
    [ValidateRange(1, 60)]
    [int]$Seconds = 10,
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'
$target = Get-Process -Id $TargetProcessId -ErrorAction Stop
$version = $target.MainModule.FileVersionInfo.ProductVersion
$measurements = @(for ($sample = 1; $sample -le $Samples; $sample++) {
    $target.Refresh()
    $cpuBefore = $target.TotalProcessorTime.TotalMilliseconds
    $clock = [Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds $Seconds
    $target.Refresh()
    if ($target.HasExited) { throw 'Target process exited during measurement.' }
    [pscustomobject]@{
        Sample = $sample
        CPUOneCorePct = [math]::Round(($target.TotalProcessorTime.TotalMilliseconds - $cpuBefore) / $clock.Elapsed.TotalMilliseconds * 100, 2)
        WorkingSetMB = [math]::Round($target.WorkingSet64 / 1MB, 1)
        PrivateMB = [math]::Round($target.PrivateMemorySize64 / 1MB, 1)
        Handles = $target.HandleCount
        Threads = $target.Threads.Count
    }
})
$result = [pscustomobject]@{
    Scenario = $Scenario
    Version = $version
    SecondsPerSample = $Seconds
    Samples = $measurements
}
$json = $result | ConvertTo-Json -Depth 4
if ($OutputPath) { [IO.File]::WriteAllText($OutputPath, $json, [Text.UTF8Encoding]::new($false)) }
$json
