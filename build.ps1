[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$python = (Get-Command python.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
Get-Command dotnet.exe -CommandType Application -ErrorAction Stop | Out-Null
& $python -X utf8 -c "import lzma,sys; sys.exit(0 if sys.version_info >= (3,11) else 1)"
if ($LASTEXITCODE) { throw 'Use Python 3.11+ with lzma support.' }
& $python -X utf8 (Join-Path $PSScriptRoot 'tools/build/build_extreme.py')
if ($LASTEXITCODE) { throw 'Build failed.' }
