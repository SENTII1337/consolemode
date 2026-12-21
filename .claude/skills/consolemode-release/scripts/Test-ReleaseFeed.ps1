#Requires -Version 7.4
# Exercise the real pure .NET selector using a trusted local test assembly. Do not start the app.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$AssemblyPath,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][string[]]$From,
    [string]$FeedPath,
    [string]$NotesRoot
)
$ErrorActionPreference = 'Stop'
$repository = 'SENTII1337/consolemode'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).ProviderPath)
$packageType = $assembly.GetType('ConsoleMode.Services.AppPackage', $true)
$select = $assembly.GetType('ConsoleMode.Services.UpdateService', $true).GetMethod('SelectRelease', [Reflection.BindingFlags]'Static,NonPublic')
$firstLine = $assembly.GetType('ConsoleMode.Services.ReleaseNotes', $true).GetMethod('FirstLine')
$feedUrl = $assembly.GetType('ConsoleMode.Services.ReleaseAsset', $true).GetField('AppFeed', [Reflection.BindingFlags]'Static,NonPublic').GetRawConstantValue()
if ($feedUrl -cne "https://api.github.com/repos/$repository/releases?per_page=15") { throw 'Unexpected app feed URL' }
if ($FeedPath) {
    $payload = Get-Content -LiteralPath $FeedPath -Raw -Encoding utf8
    Write-Output 'Testing local feed data'
} else {
    $web = Invoke-WebRequest -Uri $feedUrl -MaximumRedirection 0 -TimeoutSec 30 -Headers @{
        'User-Agent' = 'ConsoleMode-ReleaseVerifier'
        'Accept' = 'application/vnd.github+json'
        'Cache-Control' = 'no-cache'
    }
    $payload = $web.Content
    if ($payload -is [byte[]]) { $payload = [Text.Encoding]::UTF8.GetString($payload) }
    Write-Output "Testing public $feedUrl"
}
if ([Text.Encoding]::UTF8.GetByteCount($payload) -gt 4MB) { throw 'Feed too large for app' }
$doc = [System.Text.Json.JsonDocument]::Parse([string]$payload)
try {
    $tag = "v$Version"
    $base = "https://github.com/$repository/releases"
    $rows = ConvertFrom-Json -InputObject $payload -Depth 50
    $matchesForTag = @($rows | Where-Object tag_name -CEQ $tag)
    if ($matchesForTag.Count -ne 1 -or $matchesForTag[0].draft -or $matchesForTag[0].prerelease) {
        throw "$tag not uniquely published as stable"
    }
    $release = $matchesForTag[0]
    $kinds = [ordered]@{
        Installed = 'ConsoleMode-Setup-x64.exe'
        Portable = 'ConsoleMode-Portable-x64.exe'
        PortableFolder = $null
    }
    $count = 0
    foreach ($kind in $kinds.Keys) {
        $package = [Enum]::Parse($packageType, $kind)
        $expected = $kinds[$kind]
        foreach ($current in @($From) + @($Version)) {
            foreach ($optIn in $false, $true) {
                $values = [object[]]@($doc.RootElement, [string]$current, [bool]$optIn, $package, [Runtime.InteropServices.Architecture]::X64)
                $update = $select.Invoke($null, $values)
                if ($current -ceq $Version) {
                    if ($null -ne $update) { throw "Unexpected update from $current on $kind (opt-in $optIn)" }
                } else {
                    if ($null -eq $update -or $update.Version -cne $Version -or $update.IsPrerelease -or
                        $update.PageUrl -cne "$base/tag/$tag" -or $update.AssetName -cne $expected) {
                        throw "Wrong selection for $current on $kind (opt-in $optIn)"
                    }
                    if ($expected) {
                        $assets = @($release.assets | Where-Object name -CEQ $expected)
                        if ($assets.Count -ne 1 -or $update.AssetUrl -cne "$base/download/$tag/$expected" -or
                            $update.AssetDigest -cnotmatch '^sha256:[a-f0-9]{64}$' -or
                            $update.AssetDigest -cne $assets[0].digest -or $update.AssetSize -le 0 -or
                            $update.AssetSize -ne $assets[0].size) { throw "Incorrect asset for $kind" }
                    } elseif ($update.AssetUrl -or $update.AssetDigest -or $update.AssetSize) {
                        throw 'ZIP must use manual update via release page'
                    }
                }
                $count++
            }
        }
        Write-Output "PASS $kind"
    }
    Write-Output "PASS $count release selection checks"
    if ($NotesRoot) {
        foreach ($locale in 'en-US','pt-BR','pl-PL','de-DE','es-ES','fr-FR','ru-RU') {
            $name = if ($locale -ceq 'pt-BR') { 'CHANGELOG.md' } else { "CHANGELOG.$locale.md" }
            $log = Get-Content -LiteralPath (Join-Path $NotesRoot $name) -Raw -Encoding utf8
            $match = [regex]::Match($log, "(?m)^## \[$([regex]::Escape($Version))\]\r?\n\s*[-*] ([^\r\n]+)")
            if (!$match.Success) { throw "Missing $Version release summary in $name" }
            $expected = $match.Groups[1].Value.Trim().Replace('**','')
            $actual = $firstLine.Invoke($null, [object[]]@([string]$release.body, $locale))
            if ($actual -cne $expected -or $actual.Length -gt 140) { throw "Mismatched or truncated summary for $locale" }
            Write-Output "PASS $locale ($($actual.Length) characters)"
        }
    }
} finally {
    $doc.Dispose()
}
