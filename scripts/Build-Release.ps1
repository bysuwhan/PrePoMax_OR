#requires -Version 7.4
# Run explicitly from PowerShell 7. Normal builds never download solver bundles or create this archive.
[CmdletBinding()]
param([switch]$NoRestore)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = (Resolve-Path "$PSScriptRoot\..").Path
$base = 'PrePoMax v3.0.2 dev'
$url = 'https://prepomax.fs.um.si/Files/Downloads/PrePoMax%20v3.0.2%20dev.zip'
$sha = '3726DF3D13BA51EC2164FD93FE95AE51DE2F2FABED96B621FCC6C933AFB8AB7F'
$cache = Join-Path $root 'PrePoMax\obj\Distribution'
$archive = Join-Path $cache 'PrePoMax-v3.0.2-dev.zip'
$artifacts = Join-Path $root 'artifacts'
$version = [regex]::Match((Get-Content "$root\PrePoMax\Globals.cs" -Raw), 'const string ForkVersion = "([\w.-]+)"').Groups[1].Value
if (!$version) { throw 'Cannot determine ForkVersion.' }
$id = [guid]::NewGuid().ToString('N')
$stage = Join-Path $root "PrePoMax\bin\x64\Package-$id"
$app = Join-Path $stage 'PrePoMaxShear'
$target = Join-Path $artifacts "PrePoMaxShear_v$($version)_win64.zip"
$tempZip = "$target.$id.partial"
$ccx = Join-Path $cache 'ccx_2.22.src.tar.bz2'
function Get-PackageInput([string]$uri, [string]$file, [string]$digest) {
    if (Test-Path -LiteralPath $file) {
        if ((Get-FileHash $file).Hash -ne $digest) { throw "Invalid cached file. Check and replace $file" }
        return
    }
    $partial = "$file.$id.partial"
    try {
        Invoke-WebRequest -Uri $uri -OutFile $partial -MaximumRetryCount 2
        if ((Get-FileHash $partial).Hash -ne $digest) { throw "Unexpected SHA-256 for $uri" }
        [IO.File]::Move($partial, $file)
    } finally {
        if ([IO.File]::Exists($partial)) { Remove-Item -LiteralPath $partial -Force }
    }
}

New-Item -ItemType Directory -Force -Path $artifacts,$cache | Out-Null
New-Item -ItemType Directory -Path $stage | Out-Null

Push-Location $root
try {
    Write-Host "Checking $base ..."
    Get-PackageInput $url $archive $sha
    Get-PackageInput 'https://www.dhondt.de/ccx_2.22.src.tar.bz2' $ccx '3A94DCC775A31F570229734B341D6B06301EBDC759863DF901C8B9BF1854C0BC'

    Write-Host 'Building a clean x64 Release with OpenCourant ...'
    $build = @('build','PrePoMax.sln','-c','Release','-p:Platform=x64',"-p:PrePoMaxPackageId=$id",
               '-p:BundleOpenCourant=true','-v:q')
    if ($NoRestore) { $build += '--no-restore' }
    else { $build += @('--source','https://api.nuget.org/v3/index.json') }
    & dotnet @build
    if ($LASTEXITCODE) { throw "Release build failed ($LASTEXITCODE)." }

    Write-Host 'Adding CalculiX, Python, examples, material library, tools and help ...'
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($entry in $zip.Entries) {
            if (!$entry.Name -or !$entry.FullName.StartsWith("$base/")) { continue }
            $relative = $entry.FullName.Substring($base.Length + 1)
            if ($relative -notmatch '^(Models/|Solver/|Python/|Tools/|Help/|materials\.lib$)') { continue }
            $path = [IO.Path]::GetFullPath($relative, $app)
            if (!$path.StartsWith("$app\", [StringComparison]::OrdinalIgnoreCase)) { throw "Invalid entry: $relative" }
            # The fork generates its own Python API reference and SKILL.md during Build.
            if ($relative.StartsWith('Help/') -and [IO.File]::Exists($path)) { continue }
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $path, $false)
        }
    } finally { $zip.Dispose() }

    Copy-Item -LiteralPath "$root\Licenses\CPython\LICENSE.txt" -Destination "$app\Python\LICENSE.txt"
    Copy-Item -LiteralPath "$root\Licenses\CalculiX\COPYING.txt" -Destination "$app\Solver\COPYING.txt"
    Copy-Item -LiteralPath $ccx -Destination "$app\Solver"
    [void][IO.Directory]::CreateDirectory("$app\Temp")
    $settings = @{ Solver = @{ '$type' = 10543; workDirectory = '#\Temp'; calculixExe = '#\Solver\ccx_dynamic.exe' } }
    $settings | ConvertTo-Json | Set-Content -LiteralPath "$app\settings.json" -Encoding utf8NoBOM
    @(
        "PrePoMaxShear v$version - https://github.com/bysuwhan/PrePoMax_OR"
        "Additional files from $base - $url"
        'PrePoMax - https://github.com/PrePoMax/PrePoMax'
        'CalculiX 2.22 - Copyright (C) 1998-2024 Guido Dhondt. See Solver/COPYING.txt and Solver/ccx_2.22.src.tar.bz2.'
        'CPython 3.12.10 - see Python/LICENSE.txt.'
        'OpenCourant - see Solver/OpenCourant/COPYRIGHT.md, LICENSE.md and SOURCE.txt.'
        'Third-party notices are included with their components.'
    ) | Set-Content -LiteralPath "$app\SOURCES.txt" -Encoding utf8NoBOM
    $required = @('PrePoMaxShear.exe','PrePoMax.com','lib/PrePoMax.dll','lib/coreclr.dll','lib/hostfxr.dll',
        'lib/vtkNative.dll','Meshers/Netgen/NetGenMesher.exe','LICENSE','materials.lib','PrePoMaxShear.lib','settings.json',
        'Solver/COPYING.txt','Solver/ccx_2.22.src.tar.bz2','Python/LICENSE.txt',
        'Python/python312.dll','Python/Lib/os.py','Models/Assembly.STEP','Tools/abqodb_to_ccxfrd.py',
        'Help/Python/Python_API_Overview.html','Solver/ccx_dynamic.exe','Solver/README_Install',
        'Solver/OpenCourant/exec/starter_win64_sp.exe','Solver/OpenCourant/exec/engine_win64_sp.exe',
        'Solver/OpenCourant/exec/engine_win64_impi_sp.exe',
        'Solver/OpenCourant/exec/starter_win64.exe','Solver/OpenCourant/exec/engine_win64.exe',
        'Solver/OpenCourant/exec/engine_win64_impi.exe','Solver/OpenCourant/extlib/intelOneAPI_runtime/win64/mpiexec.exe',
        'Solver/OpenCourant/LICENSE.md','Solver/OpenCourant/SOURCE.txt','Solver/OpenCourant/COPYRIGHT.md')
    foreach ($file in $required) {
        if (![IO.File]::Exists("$app\$file")) { throw "Missing package component: $file" }
    }
    Write-Host 'Creating ZIP ...'
    [IO.Compression.ZipFile]::CreateFromDirectory($app, $tempZip, [IO.Compression.CompressionLevel]::Fastest, $true)
    $zip = [IO.Compression.ZipFile]::OpenRead($tempZip)
    try {
        foreach ($file in $required) {
            if (!$zip.GetEntry("PrePoMaxShear/$file")) { throw "Missing archive entry: $file" }
        }
        if (!$zip.GetEntry('PrePoMaxShear/Temp/')) { throw 'Missing Temp directory.' }
    } finally { $zip.Dispose() }
    $hash = (Get-FileHash $tempZip).Hash
    [IO.File]::Move($tempZip, $target, $true)
    "$hash  $([IO.Path]::GetFileName($target))" | Set-Content -LiteralPath "$target.sha256" -Encoding ascii
    Write-Host "Package: $target"
    Write-Host "SHA256: $hash"
} finally {
    Pop-Location
    if ([IO.File]::Exists($tempZip)) { Remove-Item -LiteralPath $tempZip -Force }
    # Only remove the private build directory created by this invocation.
    $resolved = (Resolve-Path -LiteralPath $stage).Path
    if ($resolved -eq "$root\PrePoMax\bin\x64\Package-$id") {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
