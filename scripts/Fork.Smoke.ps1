#requires -Version 7.6
# Run in a fresh pwsh -STA after building x64 Debug.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$root = (Resolve-Path "$PSScriptRoot\..").Path
$lib = "$root\PrePoMax\bin\x64\Debug\lib"
foreach ($dll in 'CaeGlobals','CaeJob','CaeMesh','CaeModel','UserControls','vtkControl','PrePoMax') {
    [void][Reflection.Assembly]::LoadFrom("$lib\$dll.dll")
}

$cases = [CaeJob.RadiossParallel]::Defaults(6, 12, $true)
if ($cases -ne '1, 2, 4, 6, 12, 6×1, 12×1') { throw "Unexpected defaults: $cases" }
if ([CaeJob.RadiossParallel]::Defaults(10, 20, $false) -ne '1, 2, 4, 6, 8, 10, 20' -or
    [CaeJob.RadiossParallel]::Defaults(4, 4, $true) -ne '1, 2, 4, 4×1' -or
    [CaeJob.RadiossParallel]::Defaults(1, 1, $true) -ne '1') { throw 'Unexpected CPU combinations' }
Write-Output "Benchmark defaults passed: $cases"

$settings = [PrePoMax.SolverSettings]::new()
$solverView = [PrePoMax.Settings.ViewSolverSettings]::new($settings)
foreach ($smp in $false,$true,$false) {
    $solverView.RadiossSmp = $smp
    $props = [ComponentModel.TypeDescriptor]::GetProperties($solverView)
    if ($props['RadiossProcesses'].IsBrowsable -eq $smp -or $props['RadiossThreads'].IsBrowsable -ne $smp) {
        throw 'Unexpected OpenRadioss settings visibility'
    }
}
if ([PrePoMax.Forms.ViewAnalysisJob].GetProperty('Threads')) { throw 'Per-job thread editor still exists' }
Write-Output 'Solver mode visibility passed'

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
            $expected = @('Name','TimePeriod','OutputMode','MassScaling','StepFactor','EstimatedRuntime','TimingSource')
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

# Exercise the actual grid view HWND. The editor receives value clicks separately.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class GridSample {
    public bool AutoSize { get; set; }
    public DayOfWeek Day { get; set; }
}
public static class GridMouse {
    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr handle, int msg, IntPtr flags, IntPtr point);
}
'@
$form = [System.Windows.Forms.Form]::new()
$sample = [GridSample]::new()
try {
    $form.Opacity = 0
    $form.ShowInTaskbar = $false
    $form.Size = [Drawing.Size]::new(560,640)
    $grid = [UserControls.TabEnabledPropertyGrid]::new()
    $grid.Dock = 'Fill'
    $form.Controls.Add($grid)
    $grid.SelectedObject = $sample
    $form.Show()
    $surface = $grid.Controls | Where-Object { $_.GetType().Name -eq 'PropertyGridView' }
    [void]$surface.Focus()
    $height = $surface.GetType().GetProperty('RowHeight',52).GetValue($surface) + 1
    function Invoke-LabelDoubleClick([IntPtr]$point) {
        foreach ($msg in 0x201,0x202,0x203,0x202) {
            [void][GridMouse]::SendMessage($surface.Handle,$msg,[int]($msg -ne 0x202),$point)
        }
        [System.Windows.Forms.Application]::DoEvents()
    }
    $row = 0
    $items = $grid.SelectedGridItem.Parent.Parent.GridItems | ForEach-Object { $_.GridItems }
    foreach ($property in 'AutoSize','Day') {
        $item = $items | Where-Object { $_.PropertyDescriptor.Name -eq $property }
        $grid.SelectedGridItem = $item
        [System.Windows.Forms.Application]::DoEvents()
        $row++
        $point = [IntPtr](([int](($row + 0.5) * $height) -shl 16) + 60)
        $before = $sample.$property
        Invoke-LabelDoubleClick $point
        if ($grid.SelectedGridItem -ne $item -or $sample.$property -ne $before) {
            throw "Label double-click changed $property from $before to $($sample.$property)"
        }
    }
    $category = $grid.SelectedGridItem.Parent
    $point = [IntPtr](([int]($height / 2) -shl 16) + 60)
    foreach ($expected in $false,$true) {
        Invoke-LabelDoubleClick $point
        if ($category.Expanded -ne $expected) { throw 'Category double-click failed' }
    }
} finally {
    $form.Dispose()
}
'Boolean, enum and category double-clicks passed.'
