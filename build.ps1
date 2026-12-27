param([switch]$Test, [switch]$RaylibTest, [switch]$Standalone)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $sdk = 'dotnet'
    if (Test-Path -LiteralPath '.tools/dotnet/dotnet.exe') {
        $sdk = Join-Path $PSScriptRoot '.tools/dotnet/dotnet.exe'
        $env:DOTNET_CLI_HOME = Join-Path $PSScriptRoot '.tools'
        $env:NUGET_PACKAGES = Join-Path $PSScriptRoot '.tools/packages'
    }
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    $project = Join-Path $PSScriptRoot 'Chess.csproj'
    $output = Join-Path $PSScriptRoot 'dist'
    $stage = Join-Path $PSScriptRoot 'bin/package'
    $mode = "-p:Standalone=$($Standalone.IsPresent)"
    if ($Standalone) {
        $stage = Join-Path $PSScriptRoot 'bin/standalone'
        $output = Join-Path $PSScriptRoot 'Статические сборки'
    }
    $hostRid = 'win-x64'

    & $sdk restore $project
    if ($LASTEXITCODE) { throw 'NuGet restore failed.' }
    if ($Test -or $RaylibTest) {
        & $sdk build $project --no-restore -c Release -r $hostRid $mode -p:ChessTests=true -p:DebugType=embedded
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        $runner = Join-Path $PSScriptRoot "bin/Release/net10.0/$hostRid/Chess.Tests"
        if ($hostRid -eq 'win-x64') { $runner += '.exe' }
        & $runner
        if ($LASTEXITCODE) { throw 'Chess tests failed.' }
        if ($RaylibTest) {
            Push-Location (Split-Path $runner)
            try {
                & $runner --raylib
                if ($LASTEXITCODE) { throw 'raylib smoke test failed.' }
                & $runner --battle-ui
                if ($LASTEXITCODE) { throw 'Battle interface test failed.' }
            }
            finally { Pop-Location }
        }
    }

    
    & $sdk publish $project --no-restore -c Release -r $hostRid $mode -o "$stage/$hostRid"
    if ($LASTEXITCODE) { throw "Publish failed for $hostRid." }
    if ($Standalone) {
        New-Item -ItemType Directory -Force -Path "$output/Windows-x64" | Out-Null
        Copy-Item -LiteralPath "$stage/win-x64/Chessbound.exe" -Destination "$output/Windows-x64" -Force
        Write-Output $output
        return
    }
    $windows = 'Chessbound.exe','raylib.dll','libSkiaSharp.dll'
    $shared = 'Chessbound.exe.config','PressStart2P-OFL.txt','Audio','Board','Fonts','Languages','Licenses','Menu','Roguelike'
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    foreach ($item in ($windows + $shared)) {
        Copy-Item -LiteralPath "$stage/win-x64/$item" -Destination $output -Recurse -Force
    }
    Write-Output $output
}
finally { Pop-Location }
