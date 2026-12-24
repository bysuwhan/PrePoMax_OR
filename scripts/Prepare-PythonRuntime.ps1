# Populate a local Debug build with the Python runtime expected by PythonEngineManager.
param([string]$Output = "$PSScriptRoot\..\PrePoMax\bin\x64\Debug")
$ErrorActionPreference = 'Stop'
if (!(Test-Path "$Output\PrePoMax.com")) { throw 'Build PrePoMax first.' }
$target = Join-Path $Output 'Python'
if (Test-Path $target) { throw "Python folder already exists: $target" }
$exe = uv python find 3.12 --system
if ($LASTEXITCODE -ne 0) { throw 'Python 3.12 is required.' }
$homeDir = Split-Path $exe
if (!(Test-Path "$homeDir\python312.dll")) { throw "Missing Python DLL in $homeDir" }
New-Item -ItemType Directory -Path $target | Out-Null
foreach ($file in 'python312.dll','python3.dll','python.exe','LICENSE.txt','vcruntime140.dll','vcruntime140_1.dll') {
    if (Test-Path "$homeDir\$file") { Copy-Item -LiteralPath "$homeDir\$file" -Destination $target }
}
Copy-Item -LiteralPath "$homeDir\DLLs" -Destination $target -Recurse
robocopy "$homeDir\Lib" "$target\Lib" /E /XD site-packages __pycache__ /NFL /NDL /NJH /NJS /NP
if ($LASTEXITCODE -ge 8) { throw 'Could not copy the Python standard library.' }
New-Item -ItemType Directory -Path "$target\Lib\site-packages" | Out-Null
exit 0
