$ErrorActionPreference='Stop'
$root=Join-Path (Split-Path $PSScriptRoot) 'bin'
foreach($name in 'Auto','Guide') {
    $a=[Reflection.Assembly]::LoadFile("$root\Pond-$name.exe")
    $keys=$a.GetType('Pond.Automatic')
    if($name -eq 'Auto') {
        if($keys.GetNestedType('Input',32).StructLayoutAttribute.Size -ne 40) { throw 'INPUT size' }
    } else {
        if($keys -or [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($a.Location)).Contains('SendInput')) {
            throw 'Unexpected input code in Guide'
        }
    }
    $t=$a.GetType('Pond.App')
    # Exercise clean defaults independently of the player's saved choices.
    $ctor=$t.GetConstructors(36) | Where-Object { $_.GetParameters().Count -eq 2 }
    if($name -eq 'Auto' -and $ctor) {
        $form=$ctor.Invoke(@([Func[string]]{return ''},[Action[string]]{param($value)}))
    } else {
        $form=[Activator]::CreateInstance($t)
    }
    try {
        $paused=$t.GetField('paused',36)
        if($paused.GetValue($form)) { throw 'startup state' }
        if($name -eq 'Auto') {
            if($t.GetField('repeat',36).GetValue($form).Checked) { throw 'unexpected auto repeat' }
            # Only a simulated held key. The callback never calls user32.
            $script:released=0
            $fake=[Func[bool,bool]]{ param($down) if($down){throw 'unexpected press'}; $script:released++; return $true }
            $inputController=$t.GetField('keys',36).GetValue($form)
            $keys.GetField('send',36).SetValue($inputController,$fake)
            $keys.GetField('held',36).SetValue($inputController,$true)
            $t.GetMethod('Reset',36).Invoke($form,$null)
            $t.GetMethod('Reset',36).Invoke($form,$null)
            if($script:released -ne 1) { throw 'release on focus reset' }
        }
        # No screen capture or input. Open hidden controls and check pause.
        $t.GetMethod('Toggle',36).Invoke($form,$null)
        if(!$paused.GetValue($form)) { throw 'pause state' }
        if($form.Visible) { throw 'hidden test' }
        Write-Output "$name startup and pause OK"
    } finally {
        $t.GetField('timer',36).GetValue($form).Dispose()
        $t.GetField('hint',36).GetValue($form).Dispose()
        $t.GetField('badge',36).GetValue($form).Dispose()
        $form.Dispose()
    }
}
