param([string]$ProjectRoot = 'E:/Portfolio4')
$ErrorActionPreference = 'Stop'
$taskScene = 'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity'
$taskBaseline = 'Documentation/Verification/AdultCorner_20261023/UnityPreparation/Rev4_Core_Saved.json'
$taskOutput = 'Documentation/Verification/AdultNotebooks_20261023/UnityPreparation/Notebook_Bindings_Audit.json'
$taskText = [IO.File]::ReadAllText((Join-Path $ProjectRoot $taskScene))
$taskSnapshot = [IO.File]::ReadAllText((Join-Path $ProjectRoot $taskBaseline)) | ConvertFrom-Json -Depth 100
$taskHash = (Get-FileHash -LiteralPath (Join-Path $ProjectRoot $taskScene)).Hash
if($taskHash -ne $taskSnapshot.savedSceneSha256){ throw 'Saved scene no longer matches accepted rev4 snapshot.' }
$taskBlocks = @{}
foreach($m in [regex]::Matches($taskText,'(?ms)^--- !u!(\d+) &(-?\d+)(?: stripped)?\r?\n(.*?)(?=^--- !u!|\z)')){
    $taskBlocks[$m.Groups[2].Value] = [ordered]@{classId=[int]$m.Groups[1].Value; fileId=$m.Groups[2].Value; yaml=$m.Groups[3].Value}
}
$taskRecords=[ordered]@{}
foreach($p in $taskSnapshot.objects.PSObject.Properties){
    if($p.Name -notmatch '^_Room3D/BookProjector_(Climb|Islands)(::|/Book::)'){continue}
    $m=[regex]::Match($p.Value.globalObjectId,'^GlobalObjectId_V1-2-[a-f0-9]+-(-?\d+)-0$')
    if(-not $m.Success -or -not $taskBlocks.ContainsKey($m.Groups[1].Value)){throw ('Actual YAML object absent: '+$p.Name)}
    $taskRecords[$p.Name]=[ordered]@{snapshot=$p.Value; actualSavedYaml=$taskBlocks[$m.Groups[1].Value]}
}
if($taskRecords.Count -ne 22){throw ('Expected 22 original root/Book records; got '+$taskRecords.Count)}
$taskPoses=[ordered]@{}
foreach($p in $taskSnapshot.poses.PSObject.Properties){if($p.Name -match '^_Room3D/BookProjector_(Climb|Islands)(/Book)?$'){$taskPoses[$p.Name]=$p.Value}}
$taskReport=[ordered]@{
    scope='Offline disk/YAML verification only; no Unity editor/runtime action.'
    scene=$taskScene;sceneSHA256=$taskHash;acceptedSnapshot=$taskBaseline
    acceptedSnapshotSHA256=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot $taskBaseline)).Hash
    originalSceneRecordCount=@($taskSnapshot.objects.PSObject.Properties).Count
    originalNotebookRecordCount=$taskRecords.Count
    proposedNewRecordCount=6
    poses=$taskPoses;bindings=$taskRecords;originalBookGeometry=$taskSnapshot.books
}
$taskDestination=Join-Path $ProjectRoot $taskOutput
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($taskDestination))|Out-Null
[IO.File]::WriteAllText($taskDestination,($taskReport|ConvertTo-Json -Depth 40),[Text.UTF8Encoding]::new($false))
[pscustomobject]@{output=$taskOutput;sceneSHA256=$taskHash;records=$taskRecords.Count;fullBaselineCount=$taskReport.originalSceneRecordCount}|ConvertTo-Json -Compress
