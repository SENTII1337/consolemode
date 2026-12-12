param(
    [switch]$PreviewOnly,
    [string]$NodePath = 'node'
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
$oldFFmpeg = $env:FFMPEG
try {
    if (-not (Test-Path -LiteralPath 'plates/lounge.png') -or -not (Test-Path -LiteralPath 'shots/opening.json')) {
        throw 'Extract the V3 source ZIP with the plates, shots, fonts and sound folders before rendering.'
    }
    if (-not $env:FFMPEG) {
        $env:FFMPEG = (Resolve-Path 'node_modules/@ffmpeg-installer/win32-x64/ffmpeg.exe').Path
    }
    & $NodePath film.cjs
    if ($LASTEXITCODE) { throw 'Preview failed' }
    if ($PreviewOnly) { return }
    & $NodePath score.cjs
    if ($LASTEXITCODE) { throw 'Score failed' }
    & $NodePath film.cjs render
    if ($LASTEXITCODE) { throw 'Video export failed' }
    & $env:FFMPEG -v error -xerror -i 'out/ConsoleMode-Cinematic-Trailer-V3.mp4' -f null -
    if ($LASTEXITCODE) { throw 'Video or audio decoding failed' }
}
finally {
    $env:FFMPEG = $oldFFmpeg
    Pop-Location
}
