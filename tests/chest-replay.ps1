param(
    [Parameter(Mandatory)][string]$Log,
    [string]$Binary='Pond-Test19.exe'
)
$ErrorActionPreference='Stop'
# Replay each track as active treasure mode. Frame times approximate the
# decision times. Stop on the first trip: the observed bar would then diverge.
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot) $Binary))
$guideType=$assembly.GetType('Pond.Guide',$true)
$readingType=$assembly.GetType('Pond.Reading',$true)
$guide=$null
$pending=$null
foreach($line in [IO.File]::ReadLines((Resolve-Path -LiteralPath $Log).Path)) {
    $a=$line.Split(',')
    if($a[1] -eq 'track') {
        if($pending){$pending; $pending=$null}
        $track=[double]$a[0]
        $guide=[Activator]::CreateInstance($guideType)
        $guide.AllowChest=$guide.SeekChest=$true
        $guide.UseKalman=$a[5] -eq '1'
        $r=[Activator]::CreateInstance($readingType)
        continue
    }
    if(!$guide){continue}
    switch($a[1]) {
        'progress' {
            if([double]$a[2] -ge 0){$r.FishProgress=[double]$a[2]/100}
        }
        'chest' {
            $r.Chest=[double]$a[2]
            if(!$pending) {
                $pending=[pscustomobject]@{
                    Binary=$Binary; Track=$track; FirstChest=[double]$a[0]
                    Seek=$null; FishPercent=$null
                }
            }
        }
        'frame' {
            $r.Fish=[double]$a[2]
            $r.Center=[double]$a[3]
            $r.Height=[double]$a[4]
            $null=$guide.Step($r,[double]$a[0])
            if($guide.Seeking) {
                $pending.Seek=[double]$a[0]
                if($null -ne $r.FishProgress){$pending.FishPercent=$r.FishProgress*100}
                $pending
                $pending=$guide=$null
            }
            $r=[Activator]::CreateInstance($readingType)
        }
    }
}
if($pending){$pending}
