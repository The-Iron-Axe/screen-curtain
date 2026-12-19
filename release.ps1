[CmdletBinding()]
param([switch]$UseExistingBuild)
$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'src/ScreenCurtain.WinUI.csproj'
$version = ([xml](Get-Content -LiteralPath $project -Raw -Encoding UTF8)).SelectSingleNode('//Version').InnerText
if ($version -notmatch '^\d+\.\d+\.\d+(?:[-+][A-Za-z0-9.-]+)?$') { throw 'Invalid project version.' }

if (!$UseExistingBuild) { & (Join-Path $PSScriptRoot 'build.ps1') }
$exe = Get-Item -LiteralPath (Join-Path $PSScriptRoot 'build/ScreenCurtain-build.exe')
$info = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'build/build-info.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$hash = (Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
if ($version -ne $info.version -or $hash -ne $info.exe_sha256) { throw 'The executable does not match the build metadata.' }
if ($UseExistingBuild) {
    foreach ($folder in 'src','tools/build','tools/launcher','vendor','tools/environment.py') {
        $changed = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $folder) -File -Recurse |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj|__pycache__)[\\/]' -and $_.LastWriteTimeUtc -gt $exe.LastWriteTimeUtc }
        if ($changed) { throw 'Build inputs changed. Run release.ps1 without -UseExistingBuild.' }
    }
}
& (Join-Path $PSScriptRoot 'test.ps1') -Package $exe.FullName

# Preparation is local. Never replace a published executable or an existing candidate.
function Copy-VerifiedFile([string]$SourceFile, [string]$TargetFile, [string]$ExpectedHash) {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($TargetFile)) | Out-Null
    if (!(Test-Path -LiteralPath $TargetFile)) { [IO.File]::Copy($SourceFile, $TargetFile, $false) }
    if ((Get-FileHash -LiteralPath $TargetFile -Algorithm SHA256).Hash -ne $ExpectedHash) {
        throw "File verification failed: $TargetFile"
    }
}

$output = Join-Path $PSScriptRoot 'outputs'
$current = Join-Path $output '屏幕遮罩.exe'
if (Test-Path -LiteralPath $current -PathType Leaf) {
    $previous = Get-Item -LiteralPath $current
    $oldHash = (Get-FileHash -LiteralPath $current).Hash
    $oldVersion = $previous.VersionInfo.FileVersion -replace '[^0-9.]',''
    $backup = Join-Path $PSScriptRoot ("archive/releases/v{0}-{1}/屏幕遮罩.exe" -f $oldVersion,$oldHash.Substring(0,12))
    $existing = Join-Path $PSScriptRoot 'archive/executables'
    $found = @()
    if (Test-Path -LiteralPath $existing) {
        $found = @(Get-ChildItem -LiteralPath $existing -Filter '*.exe' -File |
            Where-Object { $_.Length -eq $previous.Length -and (Get-FileHash -LiteralPath $_.FullName).Hash -eq $oldHash })
    }
    if (!$found.Count) { Copy-VerifiedFile $current $backup $oldHash }
}
foreach ($file in 'settings.xml','settings.xml.bak') {
    $config = Join-Path $env:LOCALAPPDATA "ScreenCurtain/$file"
    if (Test-Path -LiteralPath $config -PathType Leaf) {
        $configHash = (Get-FileHash -LiteralPath $config).Hash
        $backup = Join-Path $PSScriptRoot ("archive/settings-backups/{0}/{1}" -f $configHash.Substring(0,12),$file)
        Copy-VerifiedFile $config $backup $configHash
    }
}
$destination = Join-Path $output ("candidates/v{0}-{1}" -f $version,$hash.Substring(0,12))
$target = Join-Path $destination '屏幕遮罩.exe'
Copy-VerifiedFile $exe.FullName $target $hash
[IO.File]::WriteAllText($target + '.sha256', "$hash  屏幕遮罩.exe" + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
Write-Host "Local candidate verified: $target"
Write-Host "SHA256 $hash"
