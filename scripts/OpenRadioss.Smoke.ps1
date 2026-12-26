#requires -Version 7.6
# Run in a fresh PowerShell process after building Debug x64.
# Uses the local legacy v2.6.0 SHEAR_SIM fixture. All changes to the model are in memory.
param(
    [string]$Fixture = "$PSScriptRoot\..\ref\mrs15_ori\SHEAR_SIM.pmx",
    [string]$Output = "$PSScriptRoot\..\ref\RadiossTests",
    [ValidateSet('Isotropic','Kinematic','Combined')]
    [string]$Hardening = 'Isotropic',
    [switch]$Benchmark,
    [switch]$Mpi,
    [switch]$DefaultCombinations,
    [string]$Starter
)
$ErrorActionPreference = 'Stop'
$lib = (Resolve-Path "$PSScriptRoot\..\PrePoMax\bin\x64\Debug\lib").Path
foreach ($file in 'CaeGlobals','CaeMesh','CaeModel','CaeJob','CaeResults','PrePoMax.LegacyImport','PrePoMax') {
    $assembly = [Reflection.Assembly]::LoadFrom("$lib\$file.dll")
}
$program = $assembly.GetType('PrePoMax.Program')
$program.GetMethod('SetObjectSerializer', [Reflection.BindingFlags]'Static,NonPublic').Invoke($null, @())
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead((Resolve-Path $Fixture)))
try {
    $version = [Text.Encoding]::ASCII.GetString($reader.ReadBytes(32)).TrimEnd([char]0)
    if ($version -ne 'PrePoMax v2.6.0') { throw "Unexpected fixture version $version" }
    $compressed = [IO.MemoryStream]::new($reader.ReadBytes($reader.ReadInt32()))
    $data = [IO.BinaryReader]::new([CaeGlobals.Tools]::Decompress($compressed))
    $model = [CaeGlobals.Tools]::LoadDumpFromFile[object]($data)[0].Model
    [CaeModel.FeModel]::ReadFromBinaryReader($model, $data, 2006000)
}
finally {
    if ($data) { $data.Dispose() }
    $reader.Dispose()
}

if (!$Starter) { $Starter = [PrePoMax.SolverSettings]::new().RadiossExe }
if (!$Starter -or !(Test-Path -LiteralPath $Starter)) { throw 'Supply -Starter with the path to starter_win64.exe.' }
$directory = (New-Item -ItemType Directory -Force -Path $Output).FullName
$job = [CaeJob.AnalysisJob]::new('Shear', $Starter, '', $directory)
$view = [PrePoMax.Forms.ViewAnalysisJob]::new($job)
$view.PopulateSolverSettings(@('Calculix','OpenRadioss'), @('ccx.exe',$Starter), @($directory,$directory))
$view.SetRadiossChoices(@('Rigid_Body-1','Rigid_Body-2'))
$view.FEMSolver = 'OpenRadioss'
$job.NumCPUs = 6
$solver = [PrePoMax.SolverSettings]::new()
if ($solver.RadiossSmp -or $solver.RadiossCount -ne [CaeJob.RadiossParallel]::PhysicalCores()) { throw 'Default MPI settings' }
$solverView = [PrePoMax.Settings.ViewSolverSettings]::new($solver)
$solverView.RadiossSmp = $true
$solverView.RadiossThreads = 2
if ($solver.RadiossPlan.ToString() -ne '1×2') { throw 'SMP settings' }
$solverView.Reset()
$testSettings = [PrePoMax.SettingsContainer]::new()
[PrePoMax.SettingsContainer]::OverrideFileName = Join-Path $directory 'parallel-settings.json'
try {
    foreach ($setup in [CaeJob.RadiossParallel]::Parse('2, 2x1', 2)) {
        $testSettings.Solver.SetRadiossPlan($setup)
        $testSettings.SaveToFile([PrePoMax.SettingsContainer]::OverrideFileName)
        $loaded = [PrePoMax.SettingsContainer]::new()
        $loaded.LoadFromFile()
        if ($loaded.Solver.RadiossPlan.ToString() -ne $setup.ToString()) { throw "Lost settings $setup" }
    }
    Write-Output 'SMP and MPI settings round trips passed'
} finally { [PrePoMax.SettingsContainer]::OverrideFileName = $null }
if ($solver.RadiossSmp) { throw 'MPI reset' }
$material = $model.Materials['S185']
$plastic = $material.GetProperty[CaeModel.Plastic]()
$pv = [PrePoMax.ViewPlastic]::new($plastic)
if ($pv.Rtcl -or $pv.EpsCal -ne 0.8 -or $pv.DynamicCustomTypeDescriptor.GetProperty('EpsCal').IsBrowsable) { throw 'Legacy defaults' }
if ($pv.CombinedHardening -ne 0.5) { throw 'Legacy combined hardening default' }
$pv.Hardening = $Hardening
if ($pv.DynamicCustomTypeDescriptor.GetProperty('CombinedHardening').IsBrowsable -ne ($Hardening -eq 'Combined')) {
    throw 'Incorrect C_hard visibility'
}
if ($Hardening -eq 'Combined') { $pv.CombinedHardening = 0.35 }
$pv.Rtcl = $true
$pv.EpsCal = 0.76
if (!$pv.DynamicCustomTypeDescriptor.GetProperty('EpsCal').IsBrowsable) { throw 'Hidden EPScal' }
$updated = [CaeGlobals.ObjectSerializer]::Default.Clone[CaeModel.Plastic]($pv.GetBase())
if (!$updated.Rtcl -or $updated.EpsCal -ne 0.76) { throw 'RTCL persistence' }
$material.Properties[$material.Properties.IndexOf($plastic)] = $updated
$view.TargetStep = 1e-5
$view.RigidBody = 'Rigid_Body-1'
$view.HistoryName = 'Upper_blade_force'
$step = $model.StepCollection.StepsList[-1]
$step.TimePeriod = 0.0002
$stepView = [PrePoMax.ViewDynamicStep]::new($step)
$stepView.OutputFrequency = 7
$stepView.OutputMode = 'TimeInterval'
$stepView.OutputTimeInterval = 0.00005
$stepView.OutputMode = 'EqualIntervals'
$stepView.OutputIntervals = 3
$copy = [CaeGlobals.ObjectSerializer]::Default.Clone[CaeModel.DynamicStep]($step)
if ($copy.OutputMode -ne 'EqualIntervals' -or $copy.OutputIntervals -ne 3 -or
    $copy.OutputFrequency -ne 7 -or $copy.OutputTimeInterval -ne 0.00005) { throw 'Step output round trip failed.' }

$stream = [IO.MemoryStream]::new()
[CaeGlobals.ObjectSerializer]::Default.Serialize($stream, $job)
$stream.Position = 0
$job = [CaeGlobals.ObjectSerializer]::Default.Deserialize($stream)
$stream.Dispose()
if ($job.Radioss.FailureMaterial -or $job.NumCPUs -ne 6) { throw 'Settings round trip failed.' }

$prefix = $job.PrepareRadiossRun($step.TimePeriod)
function Test-OutputSchedule($mode, $expected) {
    $stepView.OutputMode = $mode
    [FileInOut.Output.RadiossFileWriter]::Write($prefix, $model, $job.Radioss)
    $engine = Get-Content -LiteralPath "$($prefix)_0001.rad"
    $anim = [Array]::IndexOf($engine, '/ANIM/DT')
    $history = [Array]::IndexOf($engine, '/TFILE/4')
    if ($anim -lt 0 -or $history -lt 0 -or
        [Math]::Abs([double]($engine[$anim+1].Split(' ')[1]) - $expected) -gt 1e-14 -or
        [double]$engine[$history+1] -ne 1e-30) { throw "Invalid $mode schedule." }
}
$job.Radioss.Frames = 9 # Simulate a saved job from before step-level output settings.
Test-OutputSchedule Increments ($step.TimePeriod / 9)
Test-OutputSchedule TimeInterval 0.00005
Test-OutputSchedule EqualIntervals ($step.TimePeriod / 3)
$deck = Get-Content -LiteralPath "$($prefix)_0000.rad" -Raw
foreach ($pattern in '/FAIL/RTCL/1\s+0\.76', '/INTER/TYPE24/2', '/TH/RBODY/', 'Upper_blade_force',
                     '185332\s+185319\s+185830\s+185131\s+186474\s+188039\s+188038\s+186449\s+186404\s+188040') {
    if ($deck -notmatch $pattern) { throw "Missing or incorrect card $pattern" }
}
$job.Submit(1, 1, $false, 120000)
if ($job.JobStatus -ne 'OK') { throw $job.GetAllOutputData() }
$listing = Get-Content -LiteralPath "$($prefix)_0000.out" -Raw
$expectedFactor = @{Isotropic=0; Kinematic=1; Combined=0.35}[$Hardening]
if ($listing -notmatch 'ISO-KINEMATIC HARDENING FACTOR.*?=\s*(\S+)' -or [double]$Matches[1] -ne $expectedFactor) {
    throw "Unexpected Starter hardening factor for $Hardening"
}
foreach ($suffix in '_0000.out','_0001.out','T01','A001') {
    if (!(Test-Path -LiteralPath "$prefix$suffix")) { throw "Missing $suffix" }
}
$titles = Get-Content -LiteralPath "$($prefix)T01_TITLES" -Raw
if ($titles -notmatch '(?s)FX.*FY.*MZ') { throw 'Missing rigid body reaction channels.' }
Write-Output "Starter and Engine passed in $($job.RadiossDirectory)"

function Test-CycleHistory([string]$prefix) {
    $log = Get-Content -LiteralPath "$($prefix)_0001.out" -Raw
    if ($log -notmatch 'TOTAL NUMBER OF CYCLES\s*:\s*(\d+)') { throw 'Missing cycle count.' }
    $cycles = [int]$Matches[1]
    Push-Location (Split-Path $prefix)
    try {
        & (Join-Path (Split-Path $Starter) 'th_to_csv_win64.exe') ShearT01 | Out-Null
        $rows = @(Import-Csv -LiteralPath 'ShearT01.csv')
        # The Engine can count a final cycle beyond /RUN. Check the actual time
        # sequence through the requested duration, allowing for CSV rounding.
        if ($rows.Count -lt 2 -or [double]$rows[0].time -ne 0) { throw 'Missing initial history.' }
        foreach ($i in 0..($rows.Count - 2)) {
            $dt = [double]$rows[$i].'TIME STEP'
            $elapsed = [double]$rows[$i+1].time - [double]$rows[$i].time
            if ($dt -le 0 -or [Math]::Abs($elapsed - $dt) -gt $dt * 1e-4) {
                throw "History gap at cycle $i."
            }
        }
        if ([double]$rows[-1].time + [double]$rows[-1].'TIME STEP' -lt $step.TimePeriod * 0.999999) {
            throw 'History ended early.'
        }
        Write-Output "Cycles=$cycles T01 rows=$($rows.Count) first=$($rows[0].time) last=$($rows[-1].time) dt=$($rows[0].'TIME STEP')"
    }
    finally { Pop-Location }
}
Test-CycleHistory $prefix
# Deliberately retain a conflicting job setting to verify step precedence.
$dedicated = [CaeModel.DynamicStep]::CreateOpenRadioss($step.Name)
foreach ($bc in $step.BoundaryConditions.Values) { [void]$dedicated.AddBoundaryCondition($bc) }
$model.StepCollection.StepsList[0] = $dedicated
$editor = [PrePoMax.ViewDynamicStep]::new($dedicated)
$editor.OutputIntervals = 3
$editor.StepFactor = 0.8
$step = $dedicated
foreach ($scaled in $false,$true) {
    $editor.MassScaling = $scaled
    $step.TimePeriod = 2e-6
    if ($scaled) {
        $editor.MinimumStep = 5e-6
        $step.TimePeriod = 0.0001
    }
    $plan = if ($scaled -and $Mpi) { $solver.RadiossPlan } else { [CaeJob.RadiossParallel]::new(1,6) }
    $prefix = $job.PrepareRadiossRun($step.TimePeriod, $step.TargetStep, $plan)
    [FileInOut.Output.RadiossFileWriter]::Write($prefix, $model, $job.Radioss)
    $engine = Get-Content -LiteralPath "$($prefix)_0001.rad"
    $card = if ($scaled) { '/DT/NODA/CST/0' } else { '/DT' }
    $index = [Array]::IndexOf($engine, $card)
    $argsLine = $engine[$index+1].Split(' ')
    if ($index -lt 0 -or $argsLine.Count -ne 2 -or [double]$argsLine[0] -ne 0.8 -or [double]$argsLine[1] -ne $step.TargetStep) {
        throw "Unexpected time control for $card"
    }
    $job.Submit(1, 1, $false, 120000)
    if ($job.JobStatus -ne 'OK') { throw $job.GetAllOutputData() }
    $listing = Get-Content "$($prefix)_0001.out" -Raw
    if ($listing -notmatch "NUMBER OF SPMD DOMAINS\s+$($plan.Processes)\b" -or
        $listing -notmatch "NUMBER OF THREADS PER DOMAIN\s+$($plan.Threads)\b") { throw 'Incorrect solver mode' }
    Write-Output "Analysis plan passed: $plan"
    Test-CycleHistory $prefix
}

if ($Benchmark) {
    $step.TimePeriod = 0.1
    $dir = (New-Item -ItemType Directory -Path (Join-Path $directory 'Benchmark')).FullName
    [FileInOut.Output.RadiossFileWriter]::Write((Join-Path $dir 'Bench'), $model, $job.Radioss)
    $runner = [CaeJob.RadiossBenchmark]::new($Starter, $dir)
    $key = [FileInOut.Output.RadiossFileWriter]::BenchmarkKey($model, $job.Radioss)
    $samples = [Collections.Generic.List[CaeJob.RadiossSample]]::new()
    foreach ($n in 1,2) {
        $sample = $runner.Measure($n, $step.TimePeriod, $step.StepFactor, $step.TargetStep, [Threading.CancellationToken]::None, 100)
        $samples.Add($sample)
        $sample | Format-List
        if ($sample.Threads -ne $n -or $sample.Cycles -lt 50 -or $sample.SecondsPerCycle -le 0) { throw 'Invalid benchmark' }
    }
    if ($Mpi -or $DefaultCombinations) {
        $cores = [CaeJob.RadiossParallel]::PhysicalCores()
        Write-Output "Physical=$cores Logical=$([Environment]::ProcessorCount)"
        $limit = [Environment]::ProcessorCount
        $cases = if ($DefaultCombinations) { [CaeJob.RadiossParallel]::Defaults($cores, $limit, $true) } else { '2x1, 2×2' }
        foreach ($plan in [CaeJob.RadiossParallel]::Parse($cases, $limit)) {
            if ($plan.Processes -eq 1 -and $plan.Threads -in 1,2) { continue }
            $sample = $runner.MeasurePlan($plan, $step.TimePeriod, $step.StepFactor, $step.TargetStep, [Threading.CancellationToken]::None, 100)
            $sample | Format-List
            if ($sample.Processes -ne $plan.Processes -or $sample.Threads -ne $plan.Threads) { throw 'MPI mismatch' }
            $samples.Insert(0, $sample)
        }
    }
    $path = Join-Path $dir 'timing.json'
    $timing = [PrePoMax.RadiossTiming]::new($runner.StableIncrement, $step.StepFactor, $step.TargetStep, $samples.ToArray())
    $timing.Save($path)
    $saved = [PrePoMax.RadiossTiming]::Load($path)
    $editor.SetBenchmark($saved, 'Shear', [CaeJob.RadiossParallel]::new(1, 2))
    $eta = $editor.EstimatedRuntime
    if ($Mpi) {
        $editor.SetBenchmark($saved, 'Shear', [CaeJob.RadiossParallel]::new(2, 1))
        if ($editor.TimingSource -notlike '*MPI 2×1' -or $editor.EstimatedRuntime -notlike '≈ *') { throw 'MPI estimate' }
        $editor.SetBenchmark($saved, 'Shear', [CaeJob.RadiossParallel]::new(1, 2))
    }
    if ($eta -notlike '≈ *' -or $editor.TimingSource -notlike 'Shear*2*') { throw 'Missing estimate' }
    $editor.TimePeriod = 0.2
    if ($editor.EstimatedRuntime -eq $eta) { throw 'Estimate unchanged' }
    $scaledTime = $saved.Estimate($step, $samples[1])
    $editor.MassScaling = $false
    if ($saved.Estimate($step, $samples[1]) -le $scaledTime) { throw 'Automatic increment not applied' }
    $editor.OutputIntervals = 300
    if ([FileInOut.Output.RadiossFileWriter]::BenchmarkKey($model, $job.Radioss) -ne $key) { throw 'Step edit discarded benchmark' }
    $editor.SetBenchmark($saved, 'Shear', [CaeJob.RadiossParallel]::new(1, ([Environment]::ProcessorCount + 1)))
    if ($editor.EstimatedRuntime -like '≈ *') { throw 'Unmeasured thread count' }
    Write-Output "Benchmark cache and step estimates passed: $eta"
}

$bad = $job.PrepareRadiossRun($step.TimePeriod)
'Invalid deck' | Set-Content -LiteralPath "$($bad)_0000.rad"
$job.Submit(1, 1, $false, 30000)
if ($job.JobStatus -ne 'Failed' -or $job.GetAllOutputData().Contains('engine_win64.exe')) {
    throw 'Starter failure must prevent Engine launch.'
}
Write-Output 'Starter failure handling passed.'
