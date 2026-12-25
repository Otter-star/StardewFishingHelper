param([Parameter(Mandatory)][string]$Log)
$ErrorActionPreference='Stop'
# Compare visible motion onsets at similar starting positions. Use time
# windows, not frame counts, because sampling cadence can change by version.
function Get-MedianMs($values) {
    $sorted=@($values | Sort-Object)
    $n=$sorted.Count
    if($n) { [Math]::Round(($sorted[[int][Math]::Floor(($n-1)/2)]+$sorted[[int][Math]::Floor($n/2)])/2,2) }
}
$samples=[Collections.Generic.List[object]]::new()
$intervals=[Collections.Generic.List[double]]::new()
$timings=[Collections.Generic.List[object]]::new()
$last=-1
foreach($row in [IO.File]::ReadLines((Resolve-Path -LiteralPath $Log).Path)){
    $a=$row.Split(',')
    if($a.Length -ne 6){continue}
    if($a[1] -eq 'timing'){
        $timings.Add([pscustomobject]@{grab=[double]$a[2];decision=[double]$a[3];direct=[int]$a[5]})
    }
    if($a[1] -ne 'frame'){continue}
    $t=[double]$a[0]
    if($last -gt 0 -and $t-$last -lt 0.12){$intervals.Add(($t-$last)*1000)}
    $last=$t
    $samples.Add([pscustomobject]@{t=$t;fish=[double]$a[2];bar=[double]$a[3];h=[double]$a[4];up=[int]$a[5]})
}
$last=-1
$observations=@(for($i=1;$i -lt $samples.Count-1;$i++){
    $s=$samples[$i]; $p=$samples[$i-1]; $dir=[Math]::Sign($s.fish-$p.fish)
    if(!$dir -or $s.t-$last -lt 0.35 -or $s.t-$p.t -gt 0.06){continue}
    $a=$i-1
    while($a -gt 0 -and $p.t-$samples[$a].t -lt 0.075){$a--}
    $b=$i
    while($b -lt $samples.Count-1 -and $samples[$b].t-$s.t -lt 0.085){$b++}
    $old=$samples[$a]
    if($p.t-$old.t -gt 0.13 -or $p.t-$old.t -lt 0.075 -or $samples[$b].t-$s.t -gt 0.14){continue}
    if([Math]::Abs($p.bar-$old.bar) -gt 3 -or [Math]::Abs($p.fish-$old.fish) -gt 5 -or
        [Math]::Abs($p.fish+6-$p.bar) -gt 18 -or $dir*($samples[$b].fish-$p.fish) -lt 16){continue}
    if(($dir -lt 0 -and $p.bar -le $s.h/2+8) -or ($dir -gt 0 -and $p.bar -ge 560-$s.h/2)){continue}
    $last=$s.t; $key=$null; $move=$null
    for($j=$i;$j -lt $samples.Count-1;$j++){
        $q=$samples[$j]; $next=$samples[$j+1]
        if($q.t-$s.t -gt 0.5 -or $q.t-$samples[$j-1].t -gt 0.08){break}
        if($null -eq $key -and $q.up -eq [int]($dir -lt 0)){$key=($q.t-$s.t)*1000}
        if($null -eq $move -and $next.t-$q.t -lt 0.08 -and
           $dir*($q.bar-$p.bar) -ge 2 -and $dir*($next.bar-$p.bar) -ge 2){$move=($q.t-$s.t)*1000}
    }
    [pscustomobject]@{KeyMs=$key; MoveMs=$move; Already=$p.up -eq [int]($dir -lt 0)}
})
[pscustomobject]@{
    FrameSamples=$samples.Count; IntervalMs=Get-MedianMs $intervals
    Starts=$observations.Count; AlreadyAligned=@($observations | Where-Object Already).Count
    SameSample=@($observations | Where-Object {$_.KeyMs -eq 0}).Count
    NoMoveWithin500ms=@($observations | Where-Object {$null -eq $_.MoveMs}).Count
    VisibleMotionMs=Get-MedianMs ($observations | ForEach-Object {if($null -ne $_.MoveMs){$_.MoveMs}})
    GrabMs=Get-MedianMs ($timings | ForEach-Object grab)
    DecisionMs=Get-MedianMs ($timings | ForEach-Object decision)
    DirectSamples=@($timings | Where-Object direct).Count; TimingSamples=$timings.Count
}
