[CmdletBinding()]
param(
    [string[]]$PackageSources = @(),
    [switch]$SelfContained,
    [string]$RuntimeFrameworkVersion
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = ([xml](Get-Content -Raw (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.Version
$releaseDirectory = [IO.Directory]::CreateDirectory((Join-Path $root 'artifacts/release')).FullName
$workDirectory = [IO.Directory]::CreateDirectory((Join-Path $root 'artifacts/package-work')).FullName
$stage = [IO.Directory]::CreateDirectory((Join-Path $workDirectory ([guid]::NewGuid().ToString('N')))).FullName
$suffix = if ($SelfContained) { '-standalone' } else { '' }
$archive = Join-Path $releaseDirectory "Mastermind-$version-win-x64$suffix.zip"
$tempZip = Join-Path $releaseDirectory (([guid]::NewGuid().ToString('N')) + '.tmp')
$docs = 'README.md','ARCHITECTURE.md','ROADMAP.md','CHANGELOG.md','TESTING.md','KNOWN_ISSUES.md','THIRD_PARTY_NOTICES.md'

function Copy-SourceTree([string]$From, [string]$To) {
    [IO.Directory]::CreateDirectory($To) | Out-Null
    foreach ($item in Get-ChildItem -LiteralPath $From -Force) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { continue }
        if ($item.PSIsContainer) {
            if ($item.Name -in 'bin','obj','TestResults','__pycache__') { continue }
            Copy-SourceTree $item.FullName (Join-Path $To $item.Name)
        } elseif ($item.Extension -notin '.user','.suo','.pyc') {
            Copy-Item -LiteralPath $item.FullName -Destination $To
        }
    }
}

Push-Location $root
try {
    $publish = @('publish','src/Mastermind.App/Mastermind.App.csproj','-c','Release','-r','win-x64',
        '--self-contained', $SelfContained.IsPresent.ToString().ToLowerInvariant(),'-o',$stage,
        '--disable-build-servers','-m:1','-p:DebugType=None','-p:DebugSymbols=false')
    foreach ($source in $PackageSources) { $publish += @('--source',$source) }
    if ($RuntimeFrameworkVersion) { $publish += "-p:RuntimeFrameworkVersion=$RuntimeFrameworkVersion" }
    & dotnet @publish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish exited with $LASTEXITCODE." }

    $sourceTree = [IO.Directory]::CreateDirectory((Join-Path $stage 'Source')).FullName
    foreach ($name in 'src','tests','samples','tools','third_party') {
        Copy-SourceTree (Join-Path $root $name) (Join-Path $sourceTree $name)
    }
    foreach ($name in $docs) {
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $stage
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $sourceTree
    }
    foreach ($name in 'Mastermind.slnx','Directory.Build.props','global.json','.gitignore') {
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $sourceTree
    }
    if ($SelfContained) {
        $runtime = Get-Content -Raw (Join-Path $stage 'Mastermind.runtimeconfig.json') | ConvertFrom-Json
        $assets = Get-Content -Raw (Join-Path $root 'src/Mastermind.App/obj/project.assets.json') | ConvertFrom-Json
        foreach ($framework in $runtime.runtimeOptions.includedFrameworks) {
            $package = $framework.name.ToLowerInvariant() + '.runtime.win-x64'
            $folder = $assets.packageFolders.PSObject.Properties.Name | ForEach-Object {
                Join-Path (Join-Path $_ $package) $framework.version
            } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
            if (-not $folder) { throw "Cannot locate notices for $package $($framework.version)." }
            $output = [IO.Directory]::CreateDirectory((Join-Path $stage ('Licenses/' + $framework.name))).FullName
            Get-ChildItem -File -LiteralPath $folder | Where-Object { $_.Name -in 'LICENSE','LICENSE.TXT','THIRD-PARTY-NOTICES.TXT' } | Copy-Item -Destination $output
        }
    }

    $expected = 'Mastermind.exe','Mastermind.dll','Mastermind.runtimeconfig.json','e_sqlite3.dll','pdfium.dll',
        'Samples/Working-memory.pptx','Samples/Working-memory.mindboard','Samples/Recall-cues.pdf','Samples/Recall-cues.pptx','Source/Mastermind.slnx',
        'Licenses/pdfium/pdfium.txt','Licenses/Apache-2.0.txt','Licenses/MIT.txt'
    if ($SelfContained) { $expected += 'coreclr.dll','PresentationFramework.dll' }
    foreach ($name in $expected) {
        if (-not (Test-Path -LiteralPath (Join-Path $stage $name) -PathType Leaf)) { throw "Package is missing $name." }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$tempZip,[IO.Compression.CompressionLevel]::Optimal,$false)
    if (Test-Path -LiteralPath $archive) { [IO.File]::Replace($tempZip,$archive,[System.Management.Automation.Language.NullString]::Value) }
    else { [IO.File]::Move($tempZip,$archive) }
    Get-Item -LiteralPath $archive | Select-Object FullName,Length
    Get-FileHash -LiteralPath $archive -Algorithm SHA256
}
finally {
    Pop-Location
    if (Test-Path -LiteralPath $tempZip) { Remove-Item -LiteralPath $tempZip -Force }
    if ((Split-Path -Parent ([IO.Path]::GetFullPath($stage))) -eq $workDirectory) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
