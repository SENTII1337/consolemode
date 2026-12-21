param(
    [Parameter(Mandatory=$true)][string]$OutputDirectory,
    [string]$DotnetPath='dotnet',
    [string]$ResourceCompiler='',
    [string]$CertificateThumbprint='',
    [switch]$Lab
)
$ErrorActionPreference='Stop'
if(-not $ResourceCompiler){
    $app=Join-Path $PSScriptRoot '../../src/ConsoleMode/ConsoleMode.csproj'
    $sdk=(& $DotnetPath msbuild $app -p:Platform=x64 -getProperty:WindowsSDKBuildToolsBinVersionedArchFolder -nologo | Out-String).Trim()
    if($LASTEXITCODE -ne 0){throw 'Windows SDK location query failed'}
    $ResourceCompiler=Join-Path $sdk 'rc.exe'
}
if(-not (Test-Path -LiteralPath $ResourceCompiler -PathType Leaf)){throw 'Windows resource compiler is required'}
$native=Join-Path $PSScriptRoot 'obj/native'
New-Item -ItemType Directory -Force -Path $native | Out-Null
Push-Location $PSScriptRoot
try {
    & $ResourceCompiler /nologo /fo (Join-Path $native 'ControllerAccess.res') 'access.rc'
    if($LASTEXITCODE -ne 0){throw 'Native resource compilation failed'}
} finally {Pop-Location}
& $DotnetPath publish (Join-Path $PSScriptRoot 'ConsoleMode.ControllerAccess.csproj') -c Release -r win-x64 --self-contained true -o $OutputDirectory -p:DebugType=embedded "-p:ControllerAccessLab=$($Lab.IsPresent)"
if($LASTEXITCODE -ne 0){throw 'Controller Access publish failed'}
if($CertificateThumbprint){
    $certificate=Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"
    foreach($name in @('ConsoleMode.ControllerAccess.exe','ConsoleMode.ControllerAccess.dll')){
        $result=Set-AuthenticodeSignature -LiteralPath (Join-Path $OutputDirectory $name) -Certificate $certificate -HashAlgorithm SHA256
        if(-not $result.SignerCertificate -or $result.SignerCertificate.Thumbprint -ne $certificate.Thumbprint){throw "Signing failed: $($result.Status)"}
    }
}
