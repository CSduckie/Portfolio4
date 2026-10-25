param([string]$ProjectRoot = 'E:/Portfolio4')
$ErrorActionPreference = 'Stop'
$archivePath = Join-Path $ProjectRoot 'Documentation/Verification/AdultRoom_20261023/Level03.Before.unity.txt'
$hierarchyPath = Join-Path $ProjectRoot 'Documentation/Verification/AdultRoom_20261023/Scene_Baseline_Hierarchy.json'
$outputPath = Join-Path $ProjectRoot 'Documentation/Verification/AdultRoom_20261023/Pending/Integration/SavedAdultBindings.json'
$text = [IO.File]::ReadAllText($archivePath)
$hierarchy = [IO.File]::ReadAllText($hierarchyPath) | ConvertFrom-Json
$blocks = [ordered]@{}
$transforms = @{}
$objects = @{}
foreach ($match in [regex]::Matches($text, '(?ms)^--- !u!(\d+) &(-?\d+)(?: stripped)?\r?\n(.*?)(?=^--- !u!|\z)')) {
    $id = $match.Groups[2].Value
    $body = $match.Groups[3].Value
    $record = [ordered]@{ classId=[int]$match.Groups[1].Value; fileId=$id; body=$body }
    $blocks[$id] = $record
    if ($record.classId -eq 1) {
        $nameMatch = [regex]::Match($body, '(?m)^  m_Name: (.*)\r?$')
        $objects[$id] = [ordered]@{ name=$nameMatch.Groups[1].Value.Trim(); fileId=$id }
    }
    if ($record.classId -eq 4 -or $record.classId -eq 224) {
        $transforms[$id] = [ordered]@{
            fileId=$id
            parent=[regex]::Match($body, 'm_Father: \{fileID: (-?\d+)\}').Groups[1].Value
            object=[regex]::Match($body, 'm_GameObject: \{fileID: (-?\d+)\}').Groups[1].Value
        }
    }
}
function Get-SavedPath([string]$TransformId) {
    $parts = [Collections.Generic.List[string]]::new()
    $seen = [Collections.Generic.HashSet[string]]::new()
    while ($TransformId -ne '0' -and $transforms.ContainsKey($TransformId)) {
        if (-not $seen.Add($TransformId)) { throw "Transform cycle: $TransformId" }
        $transform = $transforms[$TransformId]
        # Stripped prefab transforms have no local GameObject document; leave them
        # explicitly unresolved rather than pretending this parser expands prefabs.
        if (-not $objects.ContainsKey($transform.object)) { return "<prefab-reference:$TransformId>" }
        $parts.Insert(0, $objects[$transform.object].name)
        $TransformId = $transform.parent
    }
    return ($parts -join '/')
}
$paths = @{}
foreach ($id in $transforms.Keys) { $paths[$id] = Get-SavedPath $id }
$targets = @('_Room3D/BookProjector_Climb', '_Room3D/BookProjector_Climb/Book',
    '_Room3D/BookProjector_Islands', '_Room3D/BookProjector_Islands/Book',
    '_Room3D/AdultSupplies/MousePickup', '_Room3D/AdultSupplies/WorkDocuments',
    '_Room3D/StudentSupplies/SuitcasePickup', '_Room3D/FloorMirror',
    '_Room3D/FloorMirror/Enter the mirror', '_Systems')
$rows = foreach ($target in $targets) {
    $ids = @($transforms.Keys | Where-Object { $paths[$_] -eq $target })
    if ($ids.Count -ne 1) { throw "Expected one exact saved path: $target; found $($ids.Count)" }
    $transform = $transforms[$ids[0]]
    $body = $blocks[$transform.object].body
    $componentIds = @([regex]::Matches($body, 'component: \{fileID: (-?\d+)\}') | ForEach-Object { $_.Groups[1].Value })
    [ordered]@{
        path=$target
        gameObjectFileId=$transform.object
        transformFileId=$transform.fileId
        components=@($componentIds | ForEach-Object { $blocks[$_] })
    }
}
$report = [ordered]@{
    description='Offline read-only extraction of archived Unity YAML; not a live Editor or test result.'
    baselineScene=$archivePath
    baselineSha256=(Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
    currentSceneSha256=(Get-FileHash -LiteralPath (Join-Path $ProjectRoot 'Assets/_MirrorOfLife/Scenes/Prototype/Level03.unity') -Algorithm SHA256).Hash
    parsedYamlDocuments=$blocks.Count
    parsedTransforms=$transforms.Count
    unresolvedPrefabTransforms=@($paths.Values | Where-Object { $_ -like '<prefab-reference:*' }).Count
    measuredHierarchyObjects=$hierarchy.Count
    roomHierarchyObjects=@($hierarchy | Where-Object { $_.path -eq '_Room3D' -or $_.path -like '_Room3D/*' }).Count
    roomBindings=$rows
    unresolvedAdultAssetDelivery=@('ArtSource/AdultRoom', 'Assets/_MirrorOfLife/Art/AdultRoom') | Where-Object { -not (Test-Path -LiteralPath (Join-Path $ProjectRoot $_)) }
}
[IO.File]::WriteAllText($outputPath, ($report | ConvertTo-Json -Depth 12), [Text.UTF8Encoding]::new($false))
[pscustomobject]@{ output=$outputPath; yamlDocuments=$blocks.Count; transforms=$transforms.Count; targets=$rows.Count; matchesArchive=($report.baselineSha256 -eq $report.currentSceneSha256) } | ConvertTo-Json -Compress
