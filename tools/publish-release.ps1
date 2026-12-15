[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Version,
    [string]$Notes = "Mastermind $Version for Windows x64."
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$repo = 'slatz07/Mastermind'
$tag = "v$Version"
$url = "https://github.com/$repo/releases/latest/download/Mastermind-Setup.exe"

function Invoke-GitHub([string[]]$Arguments) {
    $ErrorActionPreference = 'Continue'
    $result = & gh @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw ($result -join [Environment]::NewLine) }
    return $result
}

# Reuse the exact local installer that was tested. A new version builds on first publish.
$folder = Join-Path $root "artifacts/installer/$Version"
$names = @('Mastermind-Setup.exe',"MastermindDesktop-$Version-full.nupkg",'releases.win.json')
$paths = @($names | ForEach-Object { Join-Path $folder $_ })
if (@($paths | Where-Object { -not (Test-Path -LiteralPath $_ -PathType Leaf) }).Count) {
    & (Join-Path $PSScriptRoot 'build-installer.ps1') -Version $Version
}
$entry = @((Get-Content -Raw -LiteralPath $paths[2] | ConvertFrom-Json).Assets)
$hashes = @{}
foreach ($path in $paths) { $hashes[[IO.Path]::GetFileName($path)] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
if ($entry.Count -ne 1 -or $entry[0].Version -ne $Version -or $entry[0].FileName -ne $names[1] -or $entry[0].SHA256 -ne $hashes[$names[1]]) {
    throw 'The local update feed and package disagree. Rebuild this version with tools/build-installer.ps1.'
}
if ([Diagnostics.FileVersionInfo]::GetVersionInfo($paths[0]).ProductVersion -ne $Version) { throw 'The installer has a different version from the update package.' }

try { $null = Invoke-GitHub @('api','user','--jq','.login') }
catch { throw "Sign in to GitHub on this PC with 'gh auth login --web', then rerun this command. $($_.Exception.Message)" }
$visibility = Invoke-GitHub @('api',"repos/$repo",'--jq','.visibility')
if ($visibility -ne 'public') { throw "Public downloads require a public repository at $repo. Check its visibility before publishing." }
$releases = ConvertFrom-Json -InputObject ((Invoke-GitHub @('release','list','--repo',$repo,'--limit','100','--json','tagName,isLatest,isDraft')) -join '')
$existing = $releases | Where-Object tagName -eq $tag | Select-Object -First 1
if ($existing -and -not $existing.isDraft) { Write-Output "$tag is already published: https://github.com/$repo/releases/tag/$tag"; return }
$latest = $releases | Where-Object isLatest | Select-Object -First 1
if ($latest -and [version]($latest.tagName.TrimStart('v')) -ge [version]$Version) { throw "Choose a version newer than $($latest.tagName)." }

$notesPath = Join-Path ([IO.Path]::GetTempPath()) ("Mastermind-release-" + [guid]::NewGuid().ToString('N') + '.md')
try {
    [IO.File]::WriteAllText($notesPath,$Notes)
    if (-not $existing) {
        Invoke-GitHub @('release','create',$tag,'--repo',$repo,'--draft','--title',"Mastermind $Version",'--notes-file',$notesPath)
    }
    $draft = (Invoke-GitHub @('release','view',$tag,'--repo',$repo,'--json','databaseId,isDraft')) -join '' | ConvertFrom-Json
    if (-not $draft.isDraft) { throw "The $tag release has already been published." }
    $endpoint = "repos/$repo/releases/$($draft.databaseId)"
    $draft = (Invoke-GitHub @('api',$endpoint)) -join '' | ConvertFrom-Json
    if (-not $draft.draft) { throw "The $tag release has already been published." }
    foreach ($asset in $draft.assets) {
        if ($asset.name -notin $names -or $asset.digest -ne ('sha256:' + $hashes[$asset.name])) { throw "Review the existing asset $($asset.name) in the $tag draft before publishing." }
    }
    $missing = @($paths | Where-Object { [IO.Path]::GetFileName($_) -notin @($draft.assets.name) })
    if ($missing.Count) { Invoke-GitHub (@('release','upload',$tag,'--repo',$repo) + $missing) }
    $draft = (Invoke-GitHub @('api',$endpoint)) -join '' | ConvertFrom-Json
    if (-not $draft.draft -or @($draft.assets).Count -ne $names.Count) { throw 'The draft is missing release files.' }
    foreach ($asset in $draft.assets) {
        if ($asset.name -notin $names -or $asset.digest -ne ('sha256:' + $hashes[$asset.name])) { throw "GitHub verification failed for $($asset.name)." }
    }
    Invoke-GitHub @('release','edit',$tag,'--repo',$repo,'--draft=false','--latest','--notes-file',$notesPath)
    Write-Output "Public download: $url"
}
finally {
    if (Test-Path -LiteralPath $notesPath) { Remove-Item -LiteralPath $notesPath -Force }
}
