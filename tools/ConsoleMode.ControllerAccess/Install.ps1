param(
    [ValidateSet('Install','Remove')][string]$Action='Install',
    [string]$SourceDirectory=''
)
$ErrorActionPreference='Stop'
$identity=[Security.Principal.WindowsIdentity]::GetCurrent()
if(-not ([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    throw 'Administrator rights are required for the optional sign-in component'
}
$name='ConsoleModeControllerAccess'
$installRoot=Join-Path $env:ProgramFiles 'Console Mode Controller Access'
$target=$installRoot
$exe=Join-Path $target 'ConsoleMode.ControllerAccess.exe'
$at='HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Accessibility\ATs\ConsoleModeControllerAccess'
$run='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'

function Set-Configuration([string]$path,[bool]$enabled){
    if(-not (Test-Path -LiteralPath $path)){if(-not $enabled){return};New-Item -Path $path -Force | Out-Null}
    $old=(Get-Item -LiteralPath $path).GetValue('Configuration','')
    $entries=@(($old -split ',') | ForEach-Object {$_.Trim()} | Where-Object {$_ -and $_ -ine $name})
    if($enabled){$entries+=$name}
    New-ItemProperty -LiteralPath $path -Name 'Configuration' -Value ($entries -join ',') -PropertyType String -Force | Out-Null
}
$settings=@('HKCU:\Software\Microsoft\Windows NT\CurrentVersion\Accessibility',
    'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Accessibility')
if($Action -eq 'Remove'){
    foreach($path in $settings){Set-Configuration $path $false}
    Remove-ItemProperty -LiteralPath $run -Name $name -ErrorAction SilentlyContinue
    if(Test-Path -LiteralPath $at){Remove-Item -LiteralPath $at}
    # Keep program files until a reboot ends the AT jobs. No forced process termination or credential changes.
    Write-Output 'Controller sign-in registration removed. Restart Windows to finish unloading the component.'
    return
}
$source=(Resolve-Path -LiteralPath $SourceDirectory).ProviderPath
foreach($file in @('ConsoleMode.ControllerAccess.exe','ConsoleMode.ControllerAccess.dll')){
    $signature=Get-AuthenticodeSignature -LiteralPath (Join-Path $source $file)
    if($signature.Status -ne 'Valid'){throw "A trusted Authenticode signature is required: $file"}
}
$sourceInfo=Get-Item -LiteralPath $source -Force
if($sourceInfo.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Source directory may not be redirected'}
foreach($item in Get-ChildItem -LiteralPath $source -Recurse -Force){
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Package contains a redirected path'}
}
New-Item -ItemType Directory -Force -Path $installRoot | Out-Null
$security=New-Object System.Security.AccessControl.DirectorySecurity
$security.SetAccessRuleProtection($true,$false)
$security.SetOwner([Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
foreach($sid in @('S-1-5-18','S-1-5-32-544')){
    $rule=New-Object System.Security.AccessControl.FileSystemAccessRule([Security.Principal.SecurityIdentifier]::new($sid),'FullControl','ContainerInherit,ObjectInherit','None','Allow')
    $security.AddAccessRule($rule)
}
$read=New-Object System.Security.AccessControl.FileSystemAccessRule([Security.Principal.SecurityIdentifier]::new('S-1-5-32-545'),'ReadAndExecute','ContainerInherit,ObjectInherit','None','Allow')
$security.AddAccessRule($read)
Set-Acl -LiteralPath $installRoot -AclObject $security
$manifest=@(Get-ChildItem -LiteralPath $source -File -Recurse | Sort-Object FullName | ForEach-Object {
    [pscustomobject]@{File=$_.FullName.Substring($source.Length).TrimStart('\');Hash=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}
})
$manifestText=$manifest|ConvertTo-Json -Compress
$sha=[Security.Cryptography.SHA256]::Create()
try{$version=([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($manifestText)))).Replace('-','').Substring(0,20)}finally{$sha.Dispose()}
$target=Join-Path $installRoot $version
$exe=Join-Path $target 'ConsoleMode.ControllerAccess.exe'
if(-not (Test-Path -LiteralPath (Join-Path $target 'payload-manifest.json'))){
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $target -Recurse -Force
    [IO.File]::WriteAllText((Join-Path $target 'payload-manifest.json'),$manifestText)
}
foreach($entry in $manifest){
    if((Get-FileHash -LiteralPath (Join-Path $target $entry.File) -Algorithm SHA256).Hash -ne $entry.Hash){throw 'Installed payload differs from the verified package'}
}
foreach($file in @('ConsoleMode.ControllerAccess.exe','ConsoleMode.ControllerAccess.dll')){
    if((Get-AuthenticodeSignature -LiteralPath (Join-Path $target $file)).Status -ne 'Valid'){throw 'Installed signature verification failed'}
}
New-Item -Path $at -Force | Out-Null
$values=@{ApplicationName="@$exe,-100";Description="@$exe,-101";SimpleProfile='osk';ATExe='ConsoleMode.ControllerAccess.exe';StartExe=$exe;StartParams='--accessibility';Profile='<HCIModel><Accommodation type="severe dexterity" /><Accommodation type="mild dexterity" /></HCIModel>'}
foreach($key in $values.Keys){New-ItemProperty -LiteralPath $at -Name $key -Value $values[$key] -PropertyType String -Force | Out-Null}
New-ItemProperty -LiteralPath $at -Name 'TerminateOnDesktopSwitch' -Value 1 -PropertyType DWord -Force | Out-Null
foreach($path in $settings){Set-Configuration $path $true}
# Other accounts opt in at their next normal sign-in. HKLM configuration covers initial account selection.
New-ItemProperty -LiteralPath $run -Name $name -Value "`"$exe`" --configure-user" -PropertyType String -Force | Out-Null
Write-Output 'Controller sign-in component installed. Existing Windows authentication methods remain available.'
