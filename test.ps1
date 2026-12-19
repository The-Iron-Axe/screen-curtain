[CmdletBinding(DefaultParameterSetName='Full')]
param(
    [Parameter(ParameterSetName='Quick')][switch]$Quick,
    [Parameter(ParameterSetName='Full')][string]$Package
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src/ScreenCurtain.WinUI.csproj'
$assembly = ([xml](Get-Content -Raw -LiteralPath $project -Encoding UTF8)).SelectSingleNode('//AssemblyName').InnerText
if (!$Quick -and !$Package) {
    & (Join-Path $PSScriptRoot 'build.ps1')
    $Package = Join-Path $PSScriptRoot 'build/ScreenCurtain-build.exe'
}
$lab = Join-Path $PSScriptRoot 'build/lab'
$run = Join-Path $lab ('test-' + [Guid]::NewGuid().ToString('N'))
$reports = Join-Path $run 'reports'
$publish = Join-Path $run 'app'
New-Item -ItemType Directory -Path $reports -Force | Out-Null
Write-Host "Test reports: $reports"

function Invoke-AppCheck([string]$Mode, [string]$Name) {
    $report = Join-Path $reports "$Name.txt"
    $app = Join-Path $publish "$assembly.exe"
    $process = Start-Process -FilePath $app -ArgumentList $Mode, ('"'+$report+'"') -WindowStyle Hidden -PassThru
    if (!$process.WaitForExit(180000)) {
        $process.Kill()
        throw "Timed out: $Name"
    }
    $last = Get-Content -LiteralPath $report -Tail 1 -Encoding UTF8
    if ($process.ExitCode -ne 0 -or $last -notmatch '^RESULT: [1-9][0-9]* (?:numbering |resource )?checks passed$') {
        Get-Content -LiteralPath $report -Tail 12 -Encoding UTF8
        throw "Failed: $Name. See $reports"
    }
    Write-Host "$Name $last"
}

function Invoke-IsolatedScript([string]$Script, [string[]]$Parameters) {
    $shell = (Get-Process -Id $PID).Path
    & $shell -NoProfile -NonInteractive -File (Join-Path $PSScriptRoot $Script) @Parameters
    if ($LASTEXITCODE) { throw "Failed: $Script" }
}

& dotnet publish $project -c Test -o $publish
if ($LASTEXITCODE) { throw 'Test publish failed.' }
Invoke-AppCheck '--self-test' 'functional'
Invoke-AppCheck '--self-test-numbering' 'numbering'
Invoke-AppCheck '--self-test-resources' 'resources'
& python -X utf8 (Join-Path $PSScriptRoot 'tests/packaging/test_dynamic_packaging.py')
if ($LASTEXITCODE) { throw 'Dynamic packaging failed.' }

if (!$Quick) {
    $exe = (Resolve-Path -LiteralPath $Package).Path
    $cache = Join-Path $run 'startup'
    foreach ($phase in 'cold','warm') {
        $tag = (Split-Path -Leaf $run) + '-' + $phase
        Invoke-IsolatedScript 'tools/benchmark/benchmark_launcher.ps1' @('-Executable',$exe,'-CacheRoot',$cache,'-Tag',$tag)
        $ready = @(Get-ChildItem -LiteralPath $cache -File -Recurse -Force -Filter '.ready')
        if ($ready.Count -ne 1) { throw "Missing or unexpected cache after $phase launch" }
        if ($phase -eq 'cold') { $stamp = $ready[0].LastWriteTimeUtc }
        elseif ($stamp -ne $ready[0].LastWriteTimeUtc) { throw 'The warm launch rebuilt the cache.' }
    }
    & python -X utf8 (Join-Path $PSScriptRoot 'tests/packaging/test_launcher_retry.py') $exe
    if ($LASTEXITCODE) { throw 'Locked cache retry failed.' }
    foreach ($case in 'concurrency','recovery') {
        Invoke-IsolatedScript "tests/packaging/test_launcher_$case.ps1" @('-Executable',$exe,'-CacheRoot',(Join-Path $run $case))
    }
}

# Only discard the disposable trees of this successful run. Keep diagnostics on failure.
foreach ($leaf in 'app','startup','concurrency','recovery') {
    $path = Join-Path $run $leaf
    if (!(Test-Path -LiteralPath $path)) { continue }
    $item = Get-Item -LiteralPath $path -Force
    if ($item.Parent.FullName -ne $run -or (Split-Path -Parent $run) -ne $lab -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "Unexpected path: $path" }
    Remove-Item -LiteralPath $item.FullName -Force -Recurse
}
Write-Host 'PASS: all requested tests completed.'
