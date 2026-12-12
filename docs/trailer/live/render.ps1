$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$ff = (Resolve-Path './node_modules/@ffmpeg-installer/win32-x64/ffmpeg.exe').Path
$env:FFMPEG = $ff
node film.cjs
if ($LASTEXITCODE) {throw 'Preview failed'}
node score.cjs
if ($LASTEXITCODE) {throw 'Score failed'}
node film.cjs render
if ($LASTEXITCODE) {throw 'Video failed'}
& $ff -hide_banner -y -i silent.mp4 -f s16le -ar 48000 -ac 2 -i score.pcm -c:v copy -af volume=-1.3dB -c:a aac -b:a 256k -metadata title="Console Mode - Official Trailer" -metadata:s:a:0 language=eng -movflags +faststart ConsoleMode-Official-Trailer.mp4
if ($LASTEXITCODE) {throw 'Mux failed'}
