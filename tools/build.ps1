$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$options=@('/nologo','/target:winexe','/optimize+','/platform:x64','/codepage:65001','/warnaserror+','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll')
$options+='/reference:System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll'
foreach($part in 'Graphics','Foundation','Storage','System') { $options+="/reference:$env:WINDIR\System32\WinMetadata\Windows.$part.winmd" }
if($args -contains '-TestOnly'){
    & $csc @options /define:AUTOMATIC,PONDTEST /out:Pond-Test19.exe .\src\*.cs
    if($LASTEXITCODE) { throw 'Test build failed' }
    return
}
[void][IO.Directory]::CreateDirectory((Join-Path $PWD 'bin'))
& $csc @options /define:AUTOMATIC /out:bin\Pond-Auto.exe .\src\*.cs
if($LASTEXITCODE) { throw 'Automatic build failed' }
& $csc @options /out:bin\Pond-Guide.exe .\src\*.cs
if($LASTEXITCODE) { throw 'Guide build failed' }
Get-ChildItem -LiteralPath bin -Filter 'Pond-*.exe' | Select-Object Name,Length
