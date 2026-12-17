[CmdletBinding()]
param([string[]]$PackageSources = @(), [switch]$Office)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $root
try {
    $restore = @('restore','Mastermind.slnx','--disable-build-servers','-m:1')
    foreach ($source in $PackageSources) { $restore += @('--source',$source) }
    & dotnet @restore
    if ($LASTEXITCODE -ne 0) { throw "Restore exited with $LASTEXITCODE." }
    & dotnet build Mastermind.slnx -c Release --no-restore --disable-build-servers -m:1
    if ($LASTEXITCODE -ne 0) { throw "Release build exited with $LASTEXITCODE." }
    & dotnet tests/Mastermind.Tests/bin/Release/net10.0/Mastermind.Tests.dll
    if ($LASTEXITCODE -ne 0) { throw "Core and integration tests exited with $LASTEXITCODE." }
    $qa = Join-Path $root ('artifacts/checks-' + [guid]::NewGuid().ToString('N'))
    $desktop = 'tests/Mastermind.DesktopChecks/bin/Release/net10.0-windows10.0.19041.0/Mastermind.DesktopChecks.dll'
    $desktopArgs = @('--workspace',$qa)
    if ($Office) { $desktopArgs += '--word-check' }
    & dotnet $desktop @desktopArgs
    if ($LASTEXITCODE -ne 0) { throw "Desktop checks exited with $LASTEXITCODE." }
    if ($Office) {
        & dotnet $desktop --workspace (Join-Path $qa 'office') --office-check (Join-Path $root 'samples/Recall-cues.pptx')
        if ($LASTEXITCODE -ne 0) { throw "PowerPoint automation check exited with $LASTEXITCODE." }
    }
    Write-Output "Check outputs: $qa"
}
finally { Pop-Location }
