param([Parameter(Mandatory)][string[]]$Log,[switch]$Summary)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$code=foreach($file in 'src\Vision.cs','src\Control.cs','tests\Replay.cs') {
    (Get-Content -Raw "$root\$file").Replace('namespace Pond','namespace ReplayTest') -replace '(?m)^using [^;]+;',''
}
Add-Type -TypeDefinition ("using System; using System.IO; using System.Globalization; using System.Collections.Generic;"+($code -join [Environment]::NewLine))
[ReplayTest.Replay]::Results.Clear()
[ReplayTest.Replay]::SummaryOnly=$Summary.IsPresent
foreach($path in $Log){
    [ReplayTest.Replay]::Run((Resolve-Path -LiteralPath $path).Path)
}
if($Summary){
    [ReplayTest.Replay]::Results | Group-Object DelayMs,Mode | ForEach-Object {
        $runs=$_.Group
        [pscustomobject]@{
            DelayMs=$runs[0].DelayMs
            Mode=$runs[0].Mode
            Fights=$runs.Count
            NoOutside=@($runs | Where-Object Outside -eq 0).Count
            OutsideSec=[math]::Round(($runs | Measure-Object TotalMs -Sum).Sum/1000,3)
            LongestMs=[math]::Round(($runs | Measure-Object WorstMs -Maximum).Maximum)
            Switches=($runs | Measure-Object Switches -Sum).Sum
        }
    } | Sort-Object DelayMs,Mode
}
