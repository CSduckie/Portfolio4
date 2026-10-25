param(
    [ValidateSet('Prepare','Book','Audit')] [string]$Part = 'Prepare',
    [switch]$Apply
)
# Default is filesystem-only preparation. Only -Part Book|Audit -Apply calls Unity MCP.
# Run one application at a time in idle Edit Mode; inspect compilation before the next.
$ErrorActionPreference = 'Stop'
$workspace = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../../..'))
$specPath = Join-Path $workspace 'Documentation/Verification/AdultRoom_20261023/Pending/Verification/AdultTemplate_TestFixtureEdits.json'
$spec = Get-Content -LiteralPath $specPath -Raw | ConvertFrom-Json -AsHashtable
$utf8 = [Text.UTF8Encoding]::new($false)
if ($Apply -and $Part -eq 'Prepare') { throw 'Apply one explicit part: -Part Book -Apply, then compile, then -Part Audit -Apply.' }
function Get-Sha([byte[]]$bytes) { [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant() }
function Point-At([string]$text, [int]$offset) {
    $prefix = $text.Substring(0,$offset)
    $lastNewline = $prefix.LastIndexOf("`n")
    @{ line = 1 + ([regex]::Matches($prefix,"`n")).Count; col = $offset - $lastNewline }
}
$plans = @()
foreach ($file in $spec.files) {
    $key = if ($file.path.EndsWith('/AdultBookPlacementPlayTests.cs')) { 'Book' } else { 'Audit' }
    if ($Part -ne 'Prepare' -and $key -ne $Part) { continue }
    $source = Join-Path $workspace $file.path
    $bytes = [IO.File]::ReadAllBytes($source)
    $oldSha = Get-Sha $bytes
    if ($oldSha -ne $file.expectedSha256.ToLowerInvariant()) { throw "Old SHA mismatch; do not overwrite $($file.path): $oldSha" }
    $old = [IO.File]::ReadAllText($source).Replace("`r`n","`n")
    $new = $old
    $spans = @()
    foreach ($change in $file.edits) {
        $from = $change.oldText.Replace("`r`n","`n")
        $to = $change.newText.Replace("`r`n","`n")
        $matches = [regex]::Matches($old,[regex]::Escape($from))
        if ($matches.Count -ne $change.expectedOccurrences) { throw "Original fragment count differs in $($file.path): expected $($change.expectedOccurrences), got $($matches.Count)." }
        foreach ($match in $matches) {
            $start = Point-At $old $match.Index
            $end = Point-At $old ($match.Index + $match.Length)
            $spans += [ordered]@{ offset=$match.Index; length=$match.Length; edit=[ordered]@{
                startLine=$start.line; startCol=$start.col; endLine=$end.line; endCol=$end.col; newText=$to
            }}
        }
        $new = $new.Replace($from,$to)
    }
    $orderedSpans = @($spans | Sort-Object -Property { [int]$_['offset'] } -Descending)
    $reconstructed = $old
    foreach ($span in $orderedSpans) {
        $reconstructed = $reconstructed.Remove($span.offset,$span.length).Insert($span.offset,$span.edit.newText)
    }
    if ($reconstructed -cne $new) { throw 'Coordinate edits do not reproduce exact replacements.' }
    $newSha = Get-Sha ($utf8.GetBytes($new))
    if ($newSha -ne $file.previewSha256.ToLowerInvariant()) { throw "Expected after SHA changed: $($file.path)" }
    $beforePath = Join-Path $PSScriptRoot ($key+'Fixture.Before.cs.txt')
    if (Test-Path -LiteralPath $beforePath) {
        if ((Get-Sha ([IO.File]::ReadAllBytes($beforePath))) -ne $oldSha) { throw "Existing before evidence differs: $beforePath" }
    } else { [IO.File]::WriteAllBytes($beforePath,$bytes) }
    $arguments = [ordered]@{
        uri=$file.path; precondition_sha256=$oldSha; strict=$true
        edits=@($orderedSpans | ForEach-Object { $_.edit })
    }
    $argsPath = Join-Path $PSScriptRoot ($key+'FixtureEdit.args.json')
    [IO.File]::WriteAllText($argsPath,($arguments | ConvertTo-Json -Depth 12),$utf8)
    $receipt = [ordered]@{ path=$file.path; beforeSha256=$oldSha; expectedAfterSha256=$newSha; editCount=$orderedSpans.Count; beforeEvidence=$beforePath; argsPath=$argsPath }
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot ($key+'Fixture.Preparation.json')),($receipt | ConvertTo-Json -Depth 8),$utf8)
    $plans += @{key=$key; source=$source; arguments=$arguments; expectedAfter=$newSha; receipt=$receipt}
}
if (!$Apply) {
    $plans | ForEach-Object { $_.receipt } | ConvertTo-Json -Depth 8
    return
}
if ($plans.Count -ne 1) { throw 'Apply exactly one part per invocation.' }
$plan = $plans[0]
$invoke = Join-Path $workspace 'Documentation/Verification/StudentTownLevel02_20261023/Invoke-Mcp.ps1'
$guardArguments = @{
    action='execute'; compiler='auto'
    code='if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) throw new System.InvalidOperationException("Fixture edits require idle Edit Mode; never interrupt the active input smoke."); return "EDITOR_READY_FOR_TEST_FIXTURE_EDIT";'
}
Push-Location $workspace
try {
    $guardRaw = & $invoke -Tool 'execute_code' -ArgumentsJson ($guardArguments | ConvertTo-Json -Compress) -ResultPath (Join-Path $PSScriptRoot ($plan.key+'FixtureEdit.Guard.json'))
    $guard = $guardRaw | ConvertFrom-Json -AsHashtable
    if (!$guard.success -or $guard.data.result -ne 'EDITOR_READY_FOR_TEST_FIXTURE_EDIT') { throw 'Unity did not confirm idle Edit Mode; no text edit sent.' }
    $raw = & $invoke -Tool 'apply_text_edits' -ArgumentsJson ($plan.arguments | ConvertTo-Json -Depth 12 -Compress) -ResultPath (Join-Path $PSScriptRoot ($plan.key+'FixtureEdit.result.json'))
    $result = $raw | ConvertFrom-Json -AsHashtable
    if (!$result.success) { throw ('MCP edit failed: '+$raw) }
    $actual = Get-Sha ([IO.File]::ReadAllBytes($plan.source))
    if ($actual -ne $plan.expectedAfter) { throw "MCP returned success but after SHA differs: $actual. Inspect evidence before any retry." }
    [ordered]@{applied=$plan.key;afterSha256=$actual;next='Wait for compilation and inspect Console; then apply the other fixture or rerun only the 3 specified failed cases.'} | ConvertTo-Json
} finally { Pop-Location }
