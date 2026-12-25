# Register only the fork's project extension for the current Windows user.
param([string]$Executable = "$PSScriptRoot\..\PrePoMax\bin\x64\Debug\PrePoMax.exe")
$ErrorActionPreference = 'Stop'
$exe = (Get-Item -LiteralPath $Executable -ErrorAction Stop).FullName
if ([IO.Path]::GetFileName($exe) -ne 'PrePoMax.exe') { throw 'Specify the PrePoMax OR executable.' }
$classes = 'HKCU:\Software\Classes'
$id = 'PrePoMaxOR.Project'
$extension = "$classes\.pmxor"
if (Test-Path -LiteralPath $extension) {
    $current = (Get-Item -LiteralPath $extension).GetValue('')
    if ($current -and $current -ne $id) { throw "The .pmxor extension already belongs to $current." }
}
$entries = [ordered]@{
    "$classes\$id" = 'PrePoMax OR Project'
    "$classes\$id\DefaultIcon" = '"{0}",0' -f $exe
    "$classes\$id\shell\open\command" = '"{0}" -f "%1"' -f $exe
    $extension = $id
}
foreach ($path in $entries.Keys) {
    if (!(Test-Path -LiteralPath $path)) { New-Item -Path $path -Force | Out-Null }
    Set-Item -LiteralPath $path -Value $entries[$path]
    if ((Get-Item -LiteralPath $path).GetValue('') -ne $entries[$path]) { throw "Registration failed for $path" }
}
Add-Type -Namespace PrePoMaxOR -Name Shell -MemberDefinition @'
    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    public static extern void SHChangeNotify(int eventId, uint flags, System.IntPtr first, System.IntPtr second);
'@
[PrePoMaxOR.Shell]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero)
Write-Output "Registered .pmxor for $exe"
