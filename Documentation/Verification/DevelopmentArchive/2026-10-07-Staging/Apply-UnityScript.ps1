[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$TargetPath,
      [Parameter(Mandatory=$true)][string]$ContentFile)
$ErrorActionPreference = 'Stop'
if (!$TargetPath.StartsWith('Assets/_MirrorOfLife/') -or !$TargetPath.EndsWith('.cs')) {
    throw 'Only MirrorOfLife C# assets are accepted.'
}
$unitySource = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $ContentFile))
if (Test-Path -LiteralPath $TargetPath) {
    $unityOriginal = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $TargetPath))
    $unityLines = $unityOriginal -split '\r?\n'
    $unityRequest = @{name='apply_text_edits';arguments=@{uri=$TargetPath;edits=@(@{
        startLine=1;startCol=1;endLine=$unityLines.Count;endCol=($unityLines[-1].Length+1);newText=$unitySource
    })}}
} else {
    $unityRequest = @{name='create_script';arguments=@{path=$TargetPath;contents=$unitySource}}
}
& "$PSScriptRoot/Invoke-UnityMcp.ps1" -Method tools/call -ParamsJson ($unityRequest | ConvertTo-Json -Depth 15 -Compress) -TimeoutSeconds 60
