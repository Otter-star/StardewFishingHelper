$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
& "$PSScriptRoot\build.ps1" -TestOnly
$dest=Join-Path $root 'dist'
[void][IO.Directory]::CreateDirectory($dest)
$path=Join-Path $dest 'Pond-Test19-Windows-x64.zip'
if(Test-Path -LiteralPath $path){
    $path=Join-Path $dest ("Pond-Test19-Windows-x64-"+(Get-Date -Format 'yyyyMMdd-HHmmss-fff')+".zip")
}
# Explicit allow-list. Never recursively package a working directory.
$files=@("$root\Pond-Test19.exe","$root\docs\QuickStart.txt","$root\LICENSE")
Compress-Archive -LiteralPath $files -DestinationPath $path -CompressionLevel Optimal
$zip=[IO.Compression.ZipFile]::OpenRead($path)
try {
    if($zip.Entries.Count -ne $files.Count){throw 'Unexpected archive contents'}
    foreach($source in $files){
        $entry=$zip.GetEntry([IO.Path]::GetFileName($source))
        if(!$entry){throw "Missing file $source"}
        $stream=$entry.Open()
        try {
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $source).Hash){
                throw "Archive verification failed for $source"
            }
        } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
Get-FileHash -LiteralPath $path
