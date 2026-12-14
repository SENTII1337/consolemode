#Requires -Version 5.1
# Baixa rtss-cli para ConsoleMode_Data/tools (dev) ou pasta tools informada

param(
    [string]$TargetDir = $null,
    [switch]$Offline
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($TargetDir)) {
    $TargetDir = Join-Path $root "ConsoleMode_Data\tools"
}

$expected = (Get-Content -LiteralPath (Join-Path $root "src\ConsoleMode\Assets\rtss-cli.sha256") -Raw).Trim()
if ($expected -notmatch '^[a-fA-F0-9]{64}$') { throw "SHA-256 de rtss-cli invalido." }
$TargetDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($TargetDir)
[void][System.IO.Directory]::CreateDirectory($TargetDir)
$dest = Join-Path $TargetDir "rtss-cli.exe"
if (Test-Path -LiteralPath $dest) {
    if ((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash -ne $expected) {
        throw "SHA-256 inesperado no cache de rtss-cli. Mova o arquivo antes de baixar novamente: $dest"
    }
    Write-Host "OK: rtss-cli.exe verificado em $dest"
    return
}
if ($Offline) { return }

$url = "https://github.com/xanderfrangos/rtss-cli/releases/download/v1.0.0/rtss-cli.exe"
$tempFile = Join-Path $TargetDir ("rtss-cli." + [Guid]::NewGuid().ToString("N") + ".tmp")

Write-Host "Baixando rtss-cli..."
try {
    Invoke-WebRequest -Uri $url -OutFile $tempFile -UseBasicParsing -TimeoutSec 60
    if ((Get-FileHash -LiteralPath $tempFile -Algorithm SHA256).Hash -ne $expected) {
        throw "SHA-256 inesperado no download de rtss-cli."
    }
    [System.IO.File]::Move($tempFile, $dest)
}
finally {
    if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile -Force }
}
Write-Host "OK: rtss-cli.exe -> $dest"
