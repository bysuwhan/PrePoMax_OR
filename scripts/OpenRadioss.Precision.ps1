# Compare paired Starter/Engine builds using a previously exported OpenRadioss deck.
param([Parameter(Mandatory)][string]$Prefix, [Parameter(Mandatory)][string]$Exec,
      [Parameter(Mandatory)][string]$Output, [int]$Threads = 6)
$ErrorActionPreference = 'Stop'
$lib = "$PSScriptRoot/../PrePoMax/bin/x64/Debug/lib"
foreach ($dll in 'CaeGlobals','CaeJob') { Add-Type -Path "$lib/$dll.dll" }
$name = Split-Path $Prefix -Leaf
$lines = Get-Content -LiteralPath "${Prefix}_0001.rad"
$run = [Array]::IndexOf($lines, "/RUN/$name/1")
$dt = [Array]::IndexOf($lines, '/DT/NODA/CST/0')
if ($run -lt 0 -or $dt -lt 0) { throw 'Use a mass-scaled PrePoMax_OR deck.' }
$period = [double]$lines[$run+1]
$factor,$floor = $lines[$dt+1].Split(' ')
foreach ($suffix in '_sp','') {
    $starter = Join-Path $Exec "starter_win64$suffix.exe"
    $work = (New-Item -ItemType Directory -Path "$Output/Bench$suffix").FullName
    $job = [CaeJob.AnalysisJob]::new($name, $starter, '', $work)
    $job.FEMSolver = 'OpenRadioss'
    $job.NumCPUs = $Threads
    $end = [Math]::Min($period, 200 * [double]$floor)
    $dest = $job.PrepareRadiossRun($end)
    Copy-Item -LiteralPath "${Prefix}_0000.rad" -Destination "${dest}_0000.rad"
    $lines[$run+1] = $end.ToString('G13',[cultureinfo]::InvariantCulture)
    $lines | Set-Content -LiteralPath "${dest}_0001.rad" -Encoding ascii
    $job.Submit(1,1,$false,120000)
    if ($job.JobStatus -ne 'OK') { throw ($job.GetAllOutputData() | Select-Object -Last 1) }
    Select-String -Path "${dest}_0001.out" -Pattern 'Precision Version|TOTAL NUMBER OF CYCLES|ENGINE RUNTIME' | ForEach-Object Line
    if (!$job.GetAllOutputData().Contains("engine_win64$suffix.exe")) { throw 'Unexpected Engine' }
    $deck = [IO.File]::ReadAllText("${Prefix}_0000.rad").Replace("/BEGIN`r`n$name`r`n","/BEGIN`r`nBench`r`n").Replace("/BEGIN`n$name`n","/BEGIN`nBench`n")
    [IO.File]::WriteAllText("$work/Bench_0000.rad", $deck, [Text.Encoding]::ASCII)
    $lines[$run] = '/RUN/Bench/1'
    $lines | Set-Content -LiteralPath "$work/Bench_0001.rad" -Encoding ascii
    $lines[$run] = "/RUN/$name/1"
    $runner = [CaeJob.RadiossBenchmark]::new($starter, $work)
    foreach ($plan in [CaeJob.RadiossParallel]::Parse("$Threads, ${Threads}x1", [Environment]::ProcessorCount)) {
        $sample = $runner.MeasurePlan($plan, $period, $factor, $floor, [Threading.CancellationToken]::None, 100)
        $sample | Format-List
        Select-String -Path "$work/Bench_0001.out" -Pattern 'Precision Version|ENGINE RUNTIME' | ForEach-Object Line
    }
}
