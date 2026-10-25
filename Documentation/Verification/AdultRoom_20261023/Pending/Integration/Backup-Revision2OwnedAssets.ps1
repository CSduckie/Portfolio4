param([string]$ProjectRoot = 'E:/Portfolio4')
$ErrorActionPreference = 'Stop'
$project = [IO.Path]::GetFullPath($ProjectRoot).TrimEnd('\','/')
$backup = Join-Path $project 'Documentation/Verification/AdultRoom_20261023/Pending/Integration/Revision2AssetBackup'
if (Test-Path -LiteralPath $backup) { throw 'Backup already exists; preserve it rather than overwrite its evidence.' }
$receiptPath = Join-Path $project 'Documentation/Verification/AdultRoom_20261023/Prepared_AdultAssets.json'
$receipt = Get-Content -LiteralPath $receiptPath -Raw | ConvertFrom-Json
$materials = Get-Content -LiteralPath (Join-Path $project 'Assets/_MirrorOfLife/Art/AdultRoom/Materials.json') -Raw | ConvertFrom-Json
$installedLayout = Get-Content -LiteralPath (Join-Path $project 'Assets/_MirrorOfLife/Art/AdultRoom/Room_Layout.json') -Raw | ConvertFrom-Json
if ($installedLayout.revision -ne 2 -or $installedLayout.layoutRevision -ne 'desks-against-side-walls') { throw 'Only the installed revision 2 asset baseline is supported.' }
$owned = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$delivery = @{}
foreach ($line in ($receipt.deliveryFingerprint -split '\r?\n')) {
    if ($line -notmatch '^(Assets/_MirrorOfLife/Art/AdultRoom/[^:]+):([A-Fa-f0-9]{64})$') { throw "Unexpected receipt record: $line" }
    $path = $Matches[1]; $delivery[$path] = $Matches[2]
    [void]$owned.Add($path)
}
if ($delivery.Count -ne 11 -or $materials.materials.Count -ne 50) { throw 'Installed revision 2 delivery count changed.' }
foreach ($material in $materials.materials) {
    if ($material.name -notmatch '^ADULT_[A-Za-z0-9_.-]+$') { throw 'Unrecognized owned material name.' }
    [void]$owned.Add("Assets/_MirrorOfLife/Art/AdultRoom/Materials/$($material.name).mat")
}
[void]$owned.Add('Assets/_MirrorOfLife/Prefabs/Rooms/Adult/PF_AdultRoom_Static.prefab')
foreach ($id in @('mouse','work_documents','suitcase')) { [void]$owned.Add("Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals/PF_AdultVisual_$id.prefab") }
foreach ($id in @('Adult_Archive_Door_Left','Adult_Archive_Door_Right','Adult_WorkDesk_Drawer_Lower','Adult_WorkDesk_Drawer_Upper')) {
    [void]$owned.Add("Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_$id.prefab")
    [void]$owned.Add("Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture/Controllers/$id.controller")
    foreach ($suffix in @('Open','Close','ClosedPose','OpenPose')) { [void]$owned.Add("Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture/Animations/${id}_$suffix.anim") }
}
[void]$owned.Add('Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture/PF_Adult_AnimatedFurniture.prefab')
$sources = [Collections.Generic.List[string]]::new()
foreach ($path in ($owned | Sort-Object)) { $sources.Add($path); $sources.Add("$path.meta") }
foreach ($folder in @('Assets/_MirrorOfLife/Art/AdultRoom','Assets/_MirrorOfLife/Art/AdultRoom/Models',
    'Assets/_MirrorOfLife/Art/AdultRoom/Materials','Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture',
    'Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture/Animations','Assets/_MirrorOfLife/Art/AdultRoom/AnimatedFurniture/Controllers',
    'Assets/_MirrorOfLife/Prefabs/Rooms/Adult','Assets/_MirrorOfLife/Prefabs/Rooms/Adult/AnimatedFurniture',
    'Assets/_MirrorOfLife/Prefabs/Levels/Level03/AdultVisuals')) { $sources.Add("$folder.meta") }
$sources.Add('Documentation/Verification/AdultRoom_20261023/Prepared_AdultAssets.json')
$rows = foreach ($relative in $sources) {
    $absolute = [IO.Path]::GetFullPath((Join-Path $project $relative))
    if (-not $absolute.StartsWith($project + '\', [StringComparison]::OrdinalIgnoreCase) -or $relative -match '(^|/)\.\.(/|$)') { throw 'Source path escaped project.' }
    if (-not (Test-Path -LiteralPath $absolute -PathType Leaf)) { throw "Missing owned asset/meta: $relative" }
    $sha = (Get-FileHash -LiteralPath $absolute -Algorithm SHA256).Hash
    if ($delivery.ContainsKey($relative) -and $sha -ne $delivery[$relative]) { throw "Installed export differs from prepared revision 2 receipt: $relative" }
    $guid = $null
    if ($relative.EndsWith('.meta')) { $text = Get-Content -LiteralPath $absolute -Raw; if ($text -match '(?m)^guid: ([a-fA-F0-9]{32})\r?$') { $guid = $Matches[1] } }
    [pscustomobject]@{ path=$relative; sha256=$sha; bytes=(Get-Item -LiteralPath $absolute).Length; guid=$guid }
}
[void](New-Item -ItemType Directory -Path $backup)
foreach ($row in $rows) {
    $source = Join-Path $project $row.path; $target = [IO.Path]::GetFullPath((Join-Path $backup $row.path))
    if (-not $target.StartsWith($backup + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Backup target escaped its dedicated directory.' }
    [void](New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($target)) -Force)
    Copy-Item -LiteralPath $source -Destination $target
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $row.sha256) { throw "Backup checksum mismatch: $($row.path)" }
}
foreach ($row in $rows) { if ((Get-FileHash -LiteralPath (Join-Path $project $row.path) -Algorithm SHA256).Hash -ne $row.sha256) { throw "Source changed during backup: $($row.path)" } }
$manifest = [ordered]@{ kind='Controlled installed revision 2 assets and original meta files; source read only'; sourceRevision=2;
    utc=[DateTime]::UtcNow.ToString('o'); ownedAssetCount=$owned.Count; fileCount=$rows.Count; hashesVerified=$true; files=$rows }
[IO.File]::WriteAllText((Join-Path $backup 'Backup_Manifest.json'), ($manifest | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
[pscustomobject]@{ backup=$backup; ownedAssets=$owned.Count; files=$rows.Count; hashesVerified=$true } | ConvertTo-Json -Compress
