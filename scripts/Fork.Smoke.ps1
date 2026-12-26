#requires -Version 7.6
# Run in a fresh pwsh -STA after building x64 Debug.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$root = (Resolve-Path "$PSScriptRoot\..").Path
$lib = "$root\PrePoMax\bin\x64\Debug\lib"
foreach ($dll in 'CaeGlobals','CaeJob','CaeMesh','CaeModel','UserControls','vtkControl','PrePoMax') {
    [void][Reflection.Assembly]::LoadFrom("$lib\$dll.dll")
}

# Check the managed/native boundary before exercising any view controls.
$header = Get-Content "$root\vtkNative\include\vtkNativeWidgets.h" -Raw
$ids = @{}
foreach ($name in [Enum]::GetNames([vtkControl.Native.VtkNativeNavigation])) {
    $id = [int][vtkControl.Native.VtkNativeNavigation]::$name
    $key = 'VTKN_NAVIGATE_' + ($name -creplace '([a-z])([A-Z])','$1_$2').ToUpperInvariant()
    if ($ids.ContainsKey($id) -or $header -notmatch "\b$key\s*=\s*$id\b") {
        throw "Duplicate or mismatched navigation command $key ($id)"
    }
    $ids[$id] = $name
}
if ($ids[10001] -ne 'SetShiftZoom') { throw 'Missing Shift zoom command' }

$splash = [PrePoMax.Forms.FrmSplash]::new()
try {
    $splash.ShowHelp = $true
    $repo = $splash.Controls['llRepository']
    $close = $splash.Controls['llClose']
    if (!$repo.Text -or !$splash.Controls['labBaseVersion'].Text -or
        !$splash.ClientRectangle.Contains($repo.Bounds) -or !$splash.ClientRectangle.Contains($close.Bounds) -or
        $repo.Bounds.IntersectsWith($close.Bounds)) { throw 'Invalid splash layout' }
} finally { $splash.Dispose() }

[CaeGlobals.UiText]::Initialize('한국어', [cultureinfo]::CurrentCulture)
function Test-StepProperties($view) {
    $grid = [UserControls.TabEnabledPropertyGrid]::new()
    try {
        $grid.SelectedObject = $view
        $props = @($grid.SelectedGridItem.Parent.Parent.GridItems | ForEach-Object { $_.GridItems } |
            ForEach-Object { $_.PropertyDescriptor.Name })
        if ($view.GetBase().OpenRadioss) {
            $expected = @('Name','TimePeriod','OutputMode','MassScaling','StepFactor')
            if ($view.MassScaling) { $expected += 'MinimumStep' }
            if ($view.OutputMode -eq 'TimeInterval') { $expected += 'OutputTimeInterval' }
            else { $expected += 'OutputIntervals' }
            if (Compare-Object $expected $props) { throw "Unexpected step properties $props" }
        } elseif ($props -notcontains 'SolverType') { throw 'Missing standard solver option' }
    } finally { $grid.Dispose() }
}
Test-StepProperties ([PrePoMax.ViewDynamicStep]::new([CaeModel.DynamicStep]::new('Normal'), $true))
$step = [CaeModel.DynamicStep]::CreateOpenRadioss('Step-1')
$view = [PrePoMax.ViewDynamicStep]::new($step, $true)
Test-StepProperties $view
$view.MassScaling = $true
$view.MinimumStep = 1e-5
$view.OutputMode = 'TimeInterval'
Test-StepProperties $view
$view.MassScaling = $false
if ($step.TargetStep -ne 0) { throw 'Mass scaling still enabled' }
$view.MassScaling = $true
if ($step.TargetStep -ne 1e-5) { throw 'Minimum increment lost' }
'Navigation, splash and dynamic step checks passed.'
