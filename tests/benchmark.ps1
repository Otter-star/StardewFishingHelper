param([string]$Binary='Pond-Test19.exe')
$ErrorActionPreference='Stop'
$exe=Join-Path (Split-Path $PSScriptRoot) $Binary
# Only exercise the compiled Guide. No form, capture or keyboard input.
$assembly=[Reflection.Assembly]::LoadFrom($exe)
$refs=@((Get-ChildItem "$PSHOME\ref\*.dll").FullName)+@($exe)
$code=@'
using System;
using System.Diagnostics;
using Pond;
public static class SpeedCheck
{
    public static void Run()
    {
        var g=new Guide{UseKalman=true};
        var r=new Reading{Height=104};
        long[] elapsed=new long[12000];
        int presses=0;
        for(int i=0;i<13000;i++)
        {
            r.Fish=290+230*Math.Cos(i*0.033);
            r.Center=290+200*Math.Cos(i*0.033-0.32);
            long begin=Stopwatch.GetTimestamp();
            if(g.Step(r,i/36.0)) presses++;
            if(i>=1000) elapsed[i-1000]=Stopwatch.GetTimestamp()-begin;
        }
        if(presses<500 || presses>12500) throw new Exception("control stuck");
        Array.Sort(elapsed);
        Console.WriteLine("KF step median {0:F4} ms, p99 {1:F4} ms",
            1000.0*elapsed[6000]/Stopwatch.Frequency,1000.0*elapsed[11880]/Stopwatch.Frequency);
    }
}
'@
Add-Type -TypeDefinition $code -ReferencedAssemblies $refs
[SpeedCheck]::Run()
