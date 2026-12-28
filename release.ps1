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
$numericVersion = ($version -split '[-+]',2)[0] + '.0'
$manifest = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'src/app.manifest') -Raw -Encoding UTF8)
if ($exe.VersionInfo.FileVersion -ne $numericVersion -or $manifest.assembly.assemblyIdentity.version -ne $numericVersion) {
    throw 'The executable, app manifest and project must agree on the numeric version.'
}
if ($UseExistingBuild) {
    foreach ($folder in 'src','tools/build','tools/launcher','vendor','tools/environment.py') {
        $changed = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $folder) -File -Recurse |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj|__pycache__)[\\/]' -and $_.LastWriteTimeUtc -gt $exe.LastWriteTimeUtc }
        if ($changed) { throw 'Build inputs changed. Run release.ps1 without -UseExistingBuild.' }
    }
}
& (Join-Path $PSScriptRoot 'test.ps1') -Package $exe.FullName

# Keep the published executable intact until a release is explicitly promoted.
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
    $found = $false
    foreach ($folder in 'archive/releases','archive/executables') {
        $existing = Join-Path $PSScriptRoot $folder
        if (Test-Path -LiteralPath $existing) {
            $found = Get-ChildItem -LiteralPath $existing -Filter '*.exe' -File |
                Where-Object { $_.Length -eq $previous.Length -and (Get-FileHash -LiteralPath $_.FullName).Hash -eq $oldHash } |
                Select-Object -First 1
            if ($found) { break }
        }
    }
    if (!$found) { Copy-VerifiedFile $current $backup $oldHash }
}
foreach ($file in 'settings.xml','settings.xml.bak') {
    $config = Join-Path $env:LOCALAPPDATA "ScreenCurtain/$file"
    if (Test-Path -LiteralPath $config -PathType Leaf) {
        $configHash = (Get-FileHash -LiteralPath $config).Hash
        $backup = Join-Path $PSScriptRoot ("archive/settings-backups/{0}/{1}" -f $configHash.Substring(0,12),$file)
        Copy-VerifiedFile $config $backup $configHash
    }
}
$candidates = Join-Path $output 'candidates'
$destination = Join-Path $candidates ("v{0}-{1}" -f $version,$hash.Substring(0,12))
$target = Join-Path $destination '屏幕遮罩.exe'
foreach ($path in $output, $candidates, $destination, $target, "$target.sha256") {
    if ((Test-Path -LiteralPath $path) -and ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected link in candidate path: $path"
    }
}
Copy-VerifiedFile $exe.FullName $target $hash
[IO.File]::WriteAllText($target + '.sha256', "$hash  屏幕遮罩.exe" + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
Write-Host "Local candidate verified: $target"
Write-Host "SHA256 $hash"

# Retire only intact, script-generated pairs after the new candidate passed all checks.
foreach ($dir in Get-ChildItem -LiteralPath $candidates -Directory) {
    if ($dir.FullName -eq $destination -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $dir.Name -notmatch '^v\d+\.\d+\.\d+(?:[-+][A-Za-z0-9.-]+)?-([0-9a-f]{12})$') { continue }
    $prefix = $Matches[1]
    $files = @(Get-ChildItem -LiteralPath $dir.FullName -Force)
    if ($files.Count -ne 2 -or ($files | Where-Object {
        $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $_.Name -notin '屏幕遮罩.exe','屏幕遮罩.exe.sha256'
    })) { continue }
    $old = Join-Path $dir.FullName '屏幕遮罩.exe'
    $digest = (Get-FileHash -LiteralPath $old -Algorithm SHA256).Hash
    if ($digest.Substring(0,12) -ne $prefix -or
        [IO.File]::ReadAllText("$old.sha256").Trim() -ne "$digest  屏幕遮罩.exe") { continue }
    try {
        [IO.File]::Delete($old)
        [IO.File]::Delete("$old.sha256")
        [IO.Directory]::Delete($dir.FullName, $false)
    } catch { Write-Warning "Could not retire $($dir.Name): $_" }
}
