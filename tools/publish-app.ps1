[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Destination,
    [string]$Version,
    [switch]$SelfContained,
    [string[]]$PackageSources = @(),
    [string]$RuntimeFrameworkVersion
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$publish = @('publish', (Join-Path $root 'src/Mastermind.App/Mastermind.App.csproj'),
    '-c','Release','-r','win-x64','--self-contained',$SelfContained.IsPresent.ToString().ToLowerInvariant(),
    '-o',$Destination,'--disable-build-servers','-m:1','-p:DebugType=None','-p:DebugSymbols=false')
foreach ($source in $PackageSources) { $publish += @('--source',$source) }
if ($Version) { $publish += "-p:Version=$Version" }
if ($RuntimeFrameworkVersion) { $publish += "-p:MastermindRuntimeVersion=$RuntimeFrameworkVersion" }
& dotnet @publish
if ($LASTEXITCODE -ne 0) { throw "dotnet publish exited with $LASTEXITCODE." }

if ($SelfContained) {
    $runtime = Get-Content -Raw (Join-Path $Destination 'Mastermind.runtimeconfig.json') | ConvertFrom-Json
    $assets = Get-Content -Raw (Join-Path $root 'src/Mastermind.App/obj/project.assets.json') | ConvertFrom-Json
    foreach ($framework in $runtime.runtimeOptions.includedFrameworks) {
        $package = $framework.name.ToLowerInvariant() + '.runtime.win-x64'
        $folder = $assets.packageFolders.PSObject.Properties.Name | ForEach-Object {
            Join-Path (Join-Path $_ $package) $framework.version
        } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (-not $folder) { throw "Cannot locate notices for $package $($framework.version)." }
        $output = [IO.Directory]::CreateDirectory((Join-Path $Destination ('Licenses/' + $framework.name))).FullName
        Get-ChildItem -File -LiteralPath $folder | Where-Object { $_.Name -in 'LICENSE','LICENSE.TXT','THIRD-PARTY-NOTICES.TXT' } | Copy-Item -Destination $output
    }
}
