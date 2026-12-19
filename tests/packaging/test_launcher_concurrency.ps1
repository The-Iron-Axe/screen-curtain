param([Parameter(Mandatory=$true)][string]$Executable,[Parameter(Mandatory=$true)][string]$CacheRoot)
$ErrorActionPreference='Stop'
$workRoot=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$testRoot=[System.IO.Path]::GetFullPath($CacheRoot)
$labRoot=[System.IO.Path]::GetFullPath((Join-Path $workRoot 'build/lab')).TrimEnd('\')+'\'
if(-not $testRoot.StartsWith($labRoot,[StringComparison]::OrdinalIgnoreCase)) { throw 'Concurrency test cache must be inside the test workspace.' }
if(Test-Path -LiteralPath $testRoot) { throw 'Use a fresh concurrency test cache.' }
New-Item -ItemType Directory -Path $testRoot | Out-Null
$env:SCREENCURTAIN_TEST_CACHE_ROOT=$testRoot; $env:SCREENCURTAIN_TEST_NO_COMPACT='1'
$exePath=[System.IO.Path]::GetFullPath($Executable)
$report1=Join-Path $testRoot 'concurrency-first.txt'; $report2=Join-Path $testRoot 'concurrency-second.txt'
$first=Start-Process -FilePath $exePath -ArgumentList @('--self-test-launcher-only',('"'+$report1+'"')) -PassThru -WindowStyle Hidden
$second=Start-Process -FilePath $exePath -ArgumentList @('--self-test-launcher-only',('"'+$report2+'"')) -PassThru -WindowStyle Hidden
if(-not $first.WaitForExit(120000) -or -not $second.WaitForExit(120000)) { throw 'Concurrent launch did not finish.' }
if($first.ExitCode -ne 0 -or $second.ExitCode -ne 0) { throw 'One concurrent launcher failed.' }
if((Get-Content -LiteralPath $report1 -Raw) -notmatch '^PASS' -or (Get-Content -LiteralPath $report2 -Raw) -notmatch '^PASS') { throw 'Both launchers must validate the cache.' }
$directories=@(Get-ChildItem -LiteralPath $testRoot -Directory -Force)
if($directories.Count -ne 1 -or -not (Test-Path -LiteralPath (Join-Path $directories[0].FullName '.ready'))) { throw 'Concurrent starts did not leave exactly one valid cache.' }
'PASS: simultaneous first starts share one verified cache and both complete.'

# A same-length change must not pass the fast cache path, even with the original timestamp.
$fixture = Get-ChildItem -LiteralPath $directories[0].FullName -File -Filter '*.dll' |
    Where-Object { $_.Length -gt 0 } | Sort-Object Length -Descending | Select-Object -First 1
if (!$fixture -or ($fixture.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'No suitable test component.' }
$expected = (Get-FileHash -LiteralPath $fixture.FullName).Hash
$timestamp = $fixture.LastWriteTimeUtc
$stream = [IO.File]::Open($fixture.FullName, 'Open', 'ReadWrite', 'None')
try {
    $offset = $stream.Length - 1
    $stream.Position = $offset
    $value = $stream.ReadByte()
    $stream.Position = $offset
    $stream.WriteByte($value -bxor 1)
} finally { $stream.Dispose() }
[IO.File]::SetLastWriteTimeUtc($fixture.FullName, $timestamp)
$report = Join-Path $testRoot 'repaired.txt'
$repair = Start-Process -FilePath $exePath -ArgumentList @('--self-test-launcher-only', ('"'+$report+'"')) -PassThru -WindowStyle Hidden
if (!$repair.WaitForExit(120000) -or $repair.ExitCode -ne 0 -or
    (Get-Content -LiteralPath $report -Raw) -notmatch '^PASS' -or
    (Get-FileHash -LiteralPath $fixture.FullName).Hash -ne $expected) {
    throw 'Cache corruption was not repaired.'
}
'PASS: same-length cache corruption is detected and repaired.'
