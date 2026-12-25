param([string]$Binary='Pond-Test19.exe')
# Run with Windows PowerShell 5.1 for the same WinRT projection as the app.
# No desktop capture or user input. The image contains a known pixel pattern.
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) $Binary))
$copy=$asm.GetType('Pond.WindowFrames').GetMethod('CopyRegion',40)
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null=[Windows.Graphics.Imaging.SoftwareBitmap,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
$null=[Windows.Graphics.Imaging.BitmapPixelFormat,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
$null=[Windows.Graphics.Imaging.BitmapAlphaMode,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
$w=1920; $h=1032
$pixels=New-Object 'Byte[]' (4*$w*$h)
([Random]::new(71)).NextBytes($pixels)
$buffer=[System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions]::AsBuffer($pixels)
$bitmap=[Windows.Graphics.Imaging.SoftwareBitmap]::CreateCopyFromBuffer($buffer,[Windows.Graphics.Imaging.BitmapPixelFormat]::Bgra8,$w,$h,[Windows.Graphics.Imaging.BitmapAlphaMode]::Ignore)
try {
    $dest=[Activator]::CreateInstance($asm.GetType('Pond.Vision'),@(104,606))
    foreach($p in @(@(0,0),@(774,180),@(1816,426))) {
        if(!$copy.Invoke($null,@($bitmap,$p[0],$p[1],$dest))) {throw 'Direct read unavailable'}
        for($i=0;$i -lt 606;$i++) {
            foreach($col in 0,47,103) {
                $expected=[BitConverter]::ToInt32($pixels,4*(($p[1]+$i)*$w+$p[0]+$col))
                if($dest.Pixels[$i*104+$col] -ne $expected){throw "Row $i column $col mismatch"}
            }
        }
    }
    foreach($p in @(@(-1,0),@(1817,0),@(0,427))) {
        if($copy.Invoke($null,@($bitmap,$p[0],$p[1],$dest))) {throw 'Out-of-bounds read'}
    }
    'BGRA region matches source at all tested offsets and rejects out-of-bounds requests'
    $params=@($bitmap,774,180,$dest)
    $sw=[Diagnostics.Stopwatch]::StartNew()
    for($i=0;$i -lt 100;$i++) {
        if(!$copy.Invoke($null,$params)){throw 'Region read failed'}
    }
    $sw.Stop()
    'SoftwareBitmap to 104x606 ROI, including reflection, mean {0:F3} ms (no GPU or capture)' -f ($sw.Elapsed.TotalMilliseconds/100)
} finally { $bitmap.Dispose() }
