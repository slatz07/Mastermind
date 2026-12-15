[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Version,
    [string[]]$PackageSources = @(),
    [string]$RuntimeFrameworkVersion
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$workRoot = [IO.Directory]::CreateDirectory((Join-Path $root 'artifacts/installer-work')).FullName
$work = [IO.Directory]::CreateDirectory((Join-Path $workRoot ([guid]::NewGuid().ToString('N')))).FullName
$payload = Join-Path $work 'app'
$feed = Join-Path $work 'feed'
$output = Join-Path $root "artifacts/installer/$Version"
$appProject = [xml](Get-Content -Raw (Join-Path $root 'src/Mastermind.App/Mastermind.App.csproj'))
$vpkVersion = $appProject.SelectSingleNode('//PackageReference[@Include="Velopack"]').Version
$vpkHome = Join-Path $root "artifacts/installer-tools/$vpkVersion"
$vpk = Join-Path $vpkHome 'vpk.exe'

Push-Location $root
try {
    if (-not (Test-Path -LiteralPath $vpk -PathType Leaf)) {
        $install = @('tool','install','vpk','--tool-path',$vpkHome,'--version',$vpkVersion)
        foreach ($source in $PackageSources) { $install += @('--add-source',$source) }
        & dotnet @install
        if (-not (Test-Path -LiteralPath $vpk -PathType Leaf)) { throw "Could not install Velopack $vpkVersion." }
    }
    & (Join-Path $PSScriptRoot 'publish-app.ps1') -Destination $payload -SelfContained -Version $Version -PackageSources $PackageSources -RuntimeFrameworkVersion $RuntimeFrameworkVersion
    Copy-Item -LiteralPath (Join-Path $root 'THIRD_PARTY_NOTICES.md') -Destination $payload
    $vpkNotices = Join-Path $vpkHome ".store/vpk/$vpkVersion/vpk/$vpkVersion/vendor/THIRD_PARTY_NOTICES.md"
    Copy-Item -LiteralPath $vpkNotices -Destination (Join-Path $payload 'Licenses/Velopack-components.md')
    foreach ($path in 'Mastermind.exe','Mastermind.dll','coreclr.dll','PresentationFramework.dll','Velopack.dll','e_sqlite3.dll','pdfium.dll','Samples/Working-memory.mindboard','Licenses/Velopack.txt') {
        if (-not (Test-Path -LiteralPath (Join-Path $payload $path) -PathType Leaf)) { throw "Installer payload is missing $path." }
    }
    $sourceFiles = Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object { $_.Extension -in '.cs','.xaml','.csproj','.slnx','.pdb','.ps1','.db' }
    if ($sourceFiles) { throw "Unexpected file in the installer payload: $($sourceFiles[0].Name)" }

    # The package ID also names the install folder. Workspace data lives outside it in %LocalAppData%\Mastermind.
    & $vpk pack --packId MastermindDesktop --packTitle Mastermind --packAuthors Mastermind --packVersion $Version --packDir $payload --mainExe Mastermind.exe --runtime win-x64 --channel win --outputDir $feed --noPortable --delta None --shortcuts StartMenuRoot --icon (Join-Path $root 'src/Mastermind.App/Mastermind.ico') --splashProgressColor '#962C40'
    if ($LASTEXITCODE -ne 0) { throw "Velopack exited with $LASTEXITCODE." }

    $index = Join-Path $feed 'releases.win.json'
    $packageName = "MastermindDesktop-$Version-full.nupkg"
    $setup = @(Get-ChildItem -LiteralPath $feed -File -Filter '*-Setup.exe')
    if ($setup.Count -ne 1) { throw 'Expected one Windows installer.' }
    $package = Get-Item -LiteralPath (Join-Path $feed $packageName)
    $entry = @((Get-Content -Raw $index | ConvertFrom-Json).Assets)
    if ($entry.Count -ne 1 -or $entry[0].FileName -ne $packageName -or $entry[0].Version -ne $Version -or
        $entry[0].SHA256 -ne (Get-FileHash -LiteralPath $package.FullName -Algorithm SHA256).Hash) {
        throw 'The update feed does not match the new Windows package.'
    }
    [IO.Directory]::CreateDirectory($output) | Out-Null
    Copy-Item -LiteralPath $setup[0].FullName -Destination (Join-Path $output 'Mastermind-Setup.exe') -Force
    Copy-Item -LiteralPath $package.FullName,$index -Destination $output -Force
    Write-Output "Installer ready: $(Join-Path $output 'Mastermind-Setup.exe')"
}
finally {
    Pop-Location
    if ((Split-Path -Parent ([IO.Path]::GetFullPath($work))) -eq $workRoot) { Remove-Item -LiteralPath $work -Recurse -Force }
}
