param([Parameter(Mandatory)][string]$Game)
$ErrorActionPreference='Stop'
$root = Split-Path $PSScriptRoot
$source = @("$root\src\Vision.cs", "$root\tests\Checks.cs")
if(Test-Path "$root\src\Control.cs") { $source += "$root\src\Control.cs" }
Add-Type -Path $source
# Sample the local install in memory only. No screenshots, input, or save access.
$mg=[Reflection.Assembly]::LoadFrom("$Game\MonoGame.Framework.dll")
$type=$mg.GetType("MonoGame.Framework.Utilities.LzxDecoderStream")
$f=[IO.File]::OpenRead("$Game\Content\LooseSprites\Cursors.zh-CN.xnb")
try {
    $reader=[IO.BinaryReader]::new($f)
    $f.Position=6
    $len=$reader.ReadInt32()-14
    $size=$reader.ReadInt32()
    $stream=$type.GetConstructors(62)[0].Invoke(@($f,$size,$len))
    $rd=[IO.BinaryReader]::new($stream)
    $null=$rd.ReadByte(),$rd.ReadString(),$rd.ReadInt32(),$rd.ReadByte(),$rd.ReadByte(),$rd.ReadInt32()
    $width=$rd.ReadInt32()
    $null=$rd.ReadInt32(),$rd.ReadInt32()
    [Pond.Checks]::Run($rd.ReadBytes($rd.ReadInt32()),$width)
} finally { $f.Dispose() }
