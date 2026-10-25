param(
    [string]$Tool,
    [string]$Resource,
    [string]$ArgumentsJson = '{}',
    [string]$CodePath,
    [string]$ResultPath,
    [int]$TimeoutSeconds = 50
)
$ErrorActionPreference = 'Stop'
if ($Resource) {
    $method = 'resources/read'
    $parameters = @{ uri = $Resource }
} else {
    $method = 'tools/call'
    if ($CodePath) {
        $Tool = 'execute_code'
        $arguments = @{ action = 'execute'; code = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $CodePath)); compiler = 'auto' }
    } else {
        $arguments = ConvertFrom-Json -InputObject $ArgumentsJson -AsHashtable
    }
    $parameters = @{ name = $Tool; arguments = $arguments }
}
$raw = & "$PSScriptRoot/../DevelopmentArchive/2026-10-07-Staging/Invoke-UnityMcp.ps1" -Method $method -ParamsJson ($parameters | ConvertTo-Json -Depth 100 -Compress) -TimeoutSeconds $TimeoutSeconds
if ($ResultPath) { $raw | Set-Content -LiteralPath $ResultPath -Encoding utf8 }
$result = $raw | ConvertFrom-Json -AsHashtable
$blocks = $result.content
if (!$blocks) { $blocks = $result.contents }
if ($blocks -and $blocks.Count -eq 1 -and $blocks[0].text) { $blocks[0].text }
else { $result | ConvertTo-Json -Depth 100 -Compress }
