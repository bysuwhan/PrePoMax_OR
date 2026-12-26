param([Parameter(Mandatory)][string]$First, [string]$ReactionFile)
$ErrorActionPreference = 'Stop'
$lib = "$PSScriptRoot/../PrePoMax/bin/x64/Debug/lib"
foreach ($dll in 'CaeGlobals','CaeMesh','vtkControl','CaeResults') { Add-Type -Path "$lib/$dll.dll" }
$files = [CaeResults.RadiossAnimation]::Files((Split-Path $First), ((Split-Path $First -Leaf) -replace 'A[0-9]+$',''))
$unit = [CaeGlobals.UnitSystem]::new([CaeGlobals.UnitSystemType]::MM_TON_S_C)
$r = [CaeResults.FeResults]::ReadRadioss($files,$unit)
$r.Mesh.Parts.Keys
$r.GetVisibleFieldNames()
$ids = $r.GetStepIncrementIds(1)
if ($ids.Length -ne $files.Length) { throw 'Wrong step count' }
$part = @($r.Mesh.Parts.Values | Where-Object Visible)[0]
$prev = -1
foreach ($id in $ids) {
    $fd = $r.GetFieldData('PLASTIC_STRAIN','PEEQ',1,$id,$true)
    $frame = $r.Radioss.Frame($id)
    if (!$fd.Valid -or $fd.Time -lt $prev) { throw 'Invalid frame' }
    $prev = $fd.Time
    $r.SetMeshDeformation(1,1,$id)
    $data = $r.Radioss.Surface($r,$part,$fd)
    $face = $frame.Surfaces[$part.PartId-1][0]
    if ($data.Nodes.Values[0] -ne $frame.Scalars['Plastic Strain'][$face.Owner]) { throw 'Element color mismatch' }
    if ([Math]::Abs($data.Nodes.Coor[0][0]-$frame.Points[$face.A*3]) -gt 0.002) { throw 'Wrong displacement' }
    Write-Output "$id time=$($fd.Time) faces=$($data.Cells.Ids.Length) max=$($data.ExtremeNodes.Values[1])"
}
foreach ($name in $r.GetVisibleFieldNames()) {
    $component = $r.GetFieldComponentNames($name)[0]
    $fd = $r.GetFieldData($name,$component,1,$ids[-1],$true)
    if ($r.GetField($fd).GetComponentValues($component).Length -ne $frame.NodeIds.Length) { throw $name }
}
Write-Output 'Integrated results passed'
if ($r.Radioss.HistoryWarning) { throw $r.Radioss.HistoryWarning }
$history = $r.GetHistory().Sets['OpenRadioss']
$energy = $history.Fields['ENERGY'].Components['INTERNAL'].Entries['INTERNAL']
Write-Output "T01 samples=$($energy.Time.Count), final internal energy=$($energy.Values[-1])"
if ($energy.Time.Count -lt 2 -or $energy.Values[-1] -le 0) { throw 'Missing energy' }
if ($ReactionFile) {
    $old = [CaeResults.RadiossHistory]::Read($ReactionFile,$unit)
    $fy = $old.Fields['Upper_blade_force'].Components['FY'].Entries['FY']
    if ($fy.Time.Count -lt 2 -or ($fy.Values | Measure-Object -Maximum).Maximum -le 0) { throw 'Missing FY' }
    Write-Output "Reaction samples=$($fy.Time.Count)"
}
