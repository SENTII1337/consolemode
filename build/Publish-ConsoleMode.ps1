#Requires -Version 5.1
# Publica o Console Mode (WinUI 3, unpackaged, self-contained):
#   dist\ConsoleMode-Portable-<arch>.exe  um unico .exe portatil (dados ao lado do exe)
#   dist\ConsoleMode-Portable-<arch>.zip  pasta portatil com as bibliotecas ao lado do exe
#   dist\ConsoleMode-Setup-<arch>.exe     instalador por usuario (Inno Setup; dados em %LOCALAPPDATA%)
# A atualizacao do ZIP e manual. O atualizador troca apenas os pacotes EXE.

param(
    [ValidateSet("x64", "x86", "ARM64")]
    [string]$Runtime = "x64",
    [ValidateSet("All", "Portable", "PortableZip", "Installer")]
    [string]$Target = "All",
    # Ex.: 1.3.0 ou 1.3.0-beta.2 (sem o "v"). Vazio = versao do .csproj.
    [string]$Version = "",
    [switch]$SkipTools,
    # Caminhos opcionais para SDK/compilador locais (sem instalacao global).
    [string]$DotnetPath = "dotnet",
    [string]$InnoSetupCompiler = $env:ISCC_PATH
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path -LiteralPath (Split-Path -Parent $PSScriptRoot)).ProviderPath
$project = Join-Path $root "src\ConsoleMode\ConsoleMode.csproj"
$arch = $Runtime.ToLowerInvariant()
$rid = "win-$arch"
$embedDir = Join-Path $root "artifacts\tools"
$singleDir = Join-Path $root "artifacts\publish\$rid-single"
$appDir = Join-Path $root "artifacts\publish\$rid-app"
$distDir = Join-Path $root "dist"

$dotnet = (Get-Command $DotnetPath -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { throw "dotnet SDK nao encontrado. Use -DotnetPath <dotnet.exe> ou instale o .NET 8 SDK no Windows." }

function Find-InnoSetupCompiler {
    if (-not [string]::IsNullOrWhiteSpace($InnoSetupCompiler)) {
        if (-not (Test-Path -LiteralPath $InnoSetupCompiler -PathType Leaf)) {
            throw "ISCC.exe nao encontrado em '$InnoSetupCompiler'."
        }
        return (Resolve-Path -LiteralPath $InnoSetupCompiler).ProviderPath
    }
    $commands = @(Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source)
    $locations = @(
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    $uninstallKeys = @(
        "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall",
        "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall",
        "HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
    )
    foreach ($key in $uninstallKeys) {
        if (-not (Test-Path -LiteralPath $key)) { continue }
        foreach ($entry in @(Get-ChildItem -LiteralPath $key -ErrorAction SilentlyContinue)) {
            $app = Get-ItemProperty -LiteralPath $entry.PSPath -ErrorAction SilentlyContinue
            if ($app.DisplayName -like 'Inno Setup*' -and $app.InstallLocation) {
                $locations += Join-Path $app.InstallLocation 'ISCC.exe'
            }
        }
    }
    $found = @($commands) + @($locations) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
    if ($found) { return (Resolve-Path -LiteralPath $found).ProviderPath }
    throw "ISCC.exe nao encontrado; nenhum instalador seria gerado. Use -InnoSetupCompiler <ISCC.exe> ou instale o Inno Setup."
}

# All realmente exige os dois artefatos; falhar antes do publish se o compilador nao existir.
$iscc = if ($Target -in "All", "Installer") { Find-InnoSetupCompiler } else { $null }

function Assert-PublishOutput([string]$OutDir) {
    $full = [System.IO.Path]::GetFullPath($OutDir).TrimEnd('\', '/')
    $allowed = @($singleDir, $appDir) | ForEach-Object { [System.IO.Path]::GetFullPath($_).TrimEnd('\', '/') }
    $publishRoot = [System.IO.Path]::GetFullPath((Join-Path $root 'artifacts\publish')).TrimEnd('\', '/')
    if ($full -notin $allowed -or -not $full.StartsWith($publishRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Pasta de publish fora da area permitida: $full"
    }
    # Junctions/symlinks em qualquer ancestral poderiam redirecionar um delete para fora do projeto.
    $current = $full
    while ($current -and -not $current.Equals($root, [StringComparison]::OrdinalIgnoreCase)) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "A pasta de publish passa por um link/reparse point: $current"
            }
        }
        $current = Split-Path -Parent $current
    }
    if (Test-Path -LiteralPath $full) {
        $resolved = (Resolve-Path -LiteralPath $full).ProviderPath.TrimEnd('\', '/')
        if (-not $resolved.Equals($full, [StringComparison]::OrdinalIgnoreCase)) {
            throw "O caminho resolvido nao corresponde a pasta de publish: $resolved"
        }
    }
    return $full
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
}
$Version = $Version.TrimStart("v")
if ($Version -notmatch '^(\d+)\.(\d+)\.(\d+)(-[0-9A-Za-z.\-]+)?$') {
    throw "Versao invalida: '$Version' (use 1.2.3 ou 1.2.3-beta.1)"
}
$numericVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3]).0"
Write-Host "Versao: $Version"

New-Item -ItemType Directory -Path $embedDir, $distDir -Force | Out-Null

& (Join-Path $PSScriptRoot "Get-RtssCli.ps1") -TargetDir $embedDir -Offline:$SkipTools

function Invoke-Publish([string]$OutDir, [bool]$SingleFile) {
    $OutDir = Assert-PublishOutput $OutDir
    if (Test-Path -LiteralPath $OutDir) { Remove-Item -LiteralPath $OutDir -Recurse -Force }
    # O SDK gera manifests diferentes para single-file e pasta, mas nao inclui essa
    # propriedade nos inputs incrementais. Separar caches impede reutilizar o manifest errado.
    $buildFlavor = if ($SingleFile) { "single" } else { "app" }
    $pubArgs = @(
        "publish", $project,
        "-c", "Release",
        "-r", $rid,
        "--self-contained", "true",
        "-p:Platform=$Runtime",
        "-p:PublishSingleFile=$($SingleFile.ToString().ToLowerInvariant())",
        "-p:IntermediateOutputPath=obj\publish\$rid-$buildFlavor\",
        "-p:OutputPath=bin\publish\$rid-$buildFlavor\",
        "-p:WindowsPackageType=None",
        "-p:WindowsAppSDKSelfContained=true",
        "-p:PublishTrimmed=false",
        "-p:Version=$Version",
        "-p:InformationalVersion=$Version",
        "-p:AssemblyVersion=$numericVersion",
        "-p:FileVersion=$numericVersion",
        "-o", $OutDir
    )
    if ($SingleFile) {
        $pubArgs += "-p:IncludeAllContentForSelfExtract=true", "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:EnableCompressionInSingleFile=true", "-p:DebugType=embedded"
    }
    else {
        # Codigo pre-compilado: a pasta abre mais rapido. O EXE unico fica de fora para nao crescer.
        $pubArgs += "-p:PublishReadyToRun=true"
    }
    & $dotnet @pubArgs
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($OutDir)" }
    if (-not (Test-Path -LiteralPath (Join-Path $OutDir "ConsoleMode.exe"))) {
        throw "Publish nao gerou ConsoleMode.exe em $OutDir"
    }
    # Conferir o manifest embutido no EXE, nao apenas o XML intermediario.
    $sdkTools = & $dotnet msbuild $project "-p:Platform=$Runtime" "-getProperty:WindowsSDKBuildToolsBinVersionedArchFolder" -nologo
    if ($LASTEXITCODE -ne 0) { throw "Nao foi possivel localizar mt.exe para verificar o manifest." }
    $manifestTool = Join-Path (($sdkTools -join "").Trim()) "mt.exe"
    if (-not (Test-Path -LiteralPath $manifestTool -PathType Leaf)) { throw "mt.exe nao encontrado: $manifestTool" }
    $manifestCheck = Join-Path $OutDir "manifest-check.xml"
    try {
        & $manifestTool -nologo ("-inputresource:" + (Join-Path $OutDir "ConsoleMode.exe") + ";#1") ("-out:" + $manifestCheck)
        if ($LASTEXITCODE -ne 0) { throw "Nao foi possivel ler o manifest do EXE publicado." }
        [xml]$manifest = Get-Content -LiteralPath $manifestCheck -Raw
        $xaml = $manifest.SelectNodes("//*[@name='Microsoft.UI.Xaml.dll']")
        $expected = if ($SingleFile) { "%MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY%Microsoft.UI.Xaml.dll" } else { "" }
        if ($xaml.Count -ne 1 -or $xaml[0].GetAttribute("loadFrom") -ne $expected) {
            throw "Manifest WinUI incorreto para $buildFlavor; o pacote nao sera distribuido."
        }
        Write-Host "OK: manifest WinUI verificado ($buildFlavor)"
    }
    finally {
        if (Test-Path -LiteralPath $manifestCheck) { Remove-Item -LiteralPath $manifestCheck -Force }
    }
}

if ($Target -in "All", "Portable") {
    Write-Host "Publicando versao portatil (um unico .exe)..."
    Invoke-Publish $singleDir $true
    $portable = Join-Path $distDir "ConsoleMode-Portable-$arch.exe"
    Copy-Item -LiteralPath (Join-Path $singleDir "ConsoleMode.exe") -Destination $portable -Force
    Write-Host "OK: $portable"
}

if ($Target -in "All", "Installer", "PortableZip") {
    Write-Host "Publicando versao em pasta..."
    Invoke-Publish $appDir $false
}

if ($Target -in "All", "PortableZip") {
    if (-not (Test-Path -LiteralPath "$appDir\ConsoleMode.dll" -PathType Leaf) -or
        (Test-Path -LiteralPath "$appDir\ConsoleMode.installed") -or
        (Test-Path -LiteralPath "$appDir\ConsoleMode_Data")) {
        throw "Pasta inadequada para o ZIP portatil: $appDir"
    }

    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $portableZip = Join-Path $distDir "ConsoleMode-Portable-$arch.zip"
    $tempZip = Join-Path $distDir ([IO.Path]::GetRandomFileName())
    try {
        $zip = [IO.Compression.ZipFile]::Open($tempZip, [IO.Compression.ZipArchiveMode]::Create)
        try {
            # Uma pasta por versao evita misturar bibliotecas ao extrair uma atualizacao.
            foreach ($file in Get-ChildItem -LiteralPath $appDir -Recurse -File -Force) {
                $relative = $file.FullName.Substring($appDir.Length + 1).Replace('\', '/')
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $zip, $file.FullName, "ConsoleMode-$Version/$relative", [IO.Compression.CompressionLevel]::Optimal)
            }
        }
        finally { $zip.Dispose() }
        Move-Item -LiteralPath $tempZip -Destination $portableZip -Force
        Write-Host "OK: $portableZip"
    }
    finally {
        if (Test-Path -LiteralPath $tempZip) { Remove-Item -LiteralPath $tempZip -Force }
    }
}

if ($Target -in "All", "Installer") {
    & $iscc "/Q" "/DAppVersion=$Version" "/DAppNumericVersion=$numericVersion" "/DSourceDir=$appDir" "/DOutputDir=$distDir" "/DArch=$arch" (Join-Path $PSScriptRoot "ConsoleMode.iss")
    if ($LASTEXITCODE -ne 0) { throw "ISCC falhou" }
    $installer = Join-Path $distDir "ConsoleMode-Setup-$arch.exe"
    if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) { throw "ISCC nao gerou $installer" }
    Write-Host "OK: $installer"
}
