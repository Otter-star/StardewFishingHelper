$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
# Compile the real event loop against a deterministic clock, frames and key sink.
# Desktop.cs and Automatic.cs are deliberately absent from the test assembly.
$source=Get-Content -Raw -Encoding UTF8 "$root\src\App.cs"
$source+=[Environment]::NewLine+(Get-Content -Raw -Encoding UTF8 "$PSScriptRoot\Flow.cs")
$source=$source.Replace('Pond','FlowTest')
$refs=@((Get-ChildItem "$PSHOME\ref\*.dll").FullName)
$refs+=@('System.Windows.Forms','System.Windows.Forms.Primitives','System.Drawing.Common','System.Private.Windows.Core','System.Private.Windows.GdiPlus')
Add-Type -TypeDefinition ("#define AUTOMATIC`n#define PONDTEST`n"+$source) -ReferencedAssemblies $refs
[FlowTest.Flow]::Run()
