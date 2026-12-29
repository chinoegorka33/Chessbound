#requires -Version 7.2
# Sort entries and use one UTC timestamp so ZIP bytes do not depend on checkout time.
param([Parameter(Mandatory)][string]$Game,
      [Parameter(Mandatory)][string]$Zip,
      [Parameter(Mandatory)][long]$Epoch)
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $Game).FullName.TrimEnd('\')
$stamp=[DateTimeOffset]::FromUnixTimeSeconds($Epoch)
[string[]]$paths=Get-ChildItem -LiteralPath $root -File -Recurse -Force | ForEach-Object {
    if($_.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link'}
    $_.FullName.Substring($root.Length+1).Replace('\','/')
}
[Array]::Sort($paths,[StringComparer]::Ordinal)
if('Chessbound.exe' -cnotin $paths -or $paths -match '(^|/)Saves/|\.(cs|pdb|csproj)$'){throw 'Invalid release tree'}
$archive=[IO.Compression.ZipFile]::Open($Zip,'Create')
try{
    foreach($path in $paths){
        $entry=$archive.CreateEntry("Chessbound/$path",[IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime=$stamp
        $stream=$entry.Open()
        try{
            $source=[IO.File]::OpenRead("$root/$path")
            try{$source.CopyTo($stream)}finally{$source.Dispose()}
        }finally{$stream.Dispose()}
    }
}finally{$archive.Dispose()}
