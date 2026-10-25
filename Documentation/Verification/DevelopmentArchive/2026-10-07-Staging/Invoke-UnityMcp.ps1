[CmdletBinding()]
param(
    [string]$Method = 'resources/read',
    [string]$ParamsJson = '{"uri":"mcpforunity://editor/state"}',
    [string]$Instance = 'Portfolio4@f27d81d42747aeb6',
    [ValidateRange(1, 65535)][int]$Port = 8080,
    [ValidateRange(1, 300)][int]$TimeoutSeconds = 30,
    [switch]$Rest
)

# Uses the package's supported local HTTP interfaces. No credentials or session
# identifiers are persisted. Every JSON-RPC invocation gets its own MCP session.
# Examples:
#   ./Invoke-UnityMcp.ps1
#   ./Invoke-UnityMcp.ps1 -Method tools/list -ParamsJson '{}'
#   ./Invoke-UnityMcp.ps1 -Rest -Method manage_scene -ParamsJson '{"action":"get_loaded_scenes"}'
#   ./Invoke-UnityMcp.ps1 -Method tools/call -ParamsJson '{"name":"read_console","arguments":{"types":["error"],"count":20}}'

$ErrorActionPreference = 'Stop'
$unityBase = "http://127.0.0.1:$Port"
$unityParams = ConvertFrom-Json -InputObject $ParamsJson -AsHashtable
if ($Rest) {
    $unityPayload = @{ type = $Method; params = $unityParams; unity_instance = $Instance }
    (Invoke-WebRequest -Uri "$unityBase/api/command" -Method Post -ContentType 'application/json' `
        -Body ($unityPayload | ConvertTo-Json -Depth 100 -Compress) -TimeoutSec $TimeoutSeconds).Content
    exit
}

$script:unityRpcHeaders = @{ Accept = 'application/json, text/event-stream' }
$script:unityRpcSequence = 0

function Send-UnityRpc {
    param([string]$RpcMethod, [hashtable]$RpcParams, [switch]$Notification)
    $unityMessage = @{ jsonrpc = '2.0'; method = $RpcMethod; params = $RpcParams }
    if (!$Notification) {
        $script:unityRpcSequence++
        $unityMessage.id = $script:unityRpcSequence
    }
    $unityResponse = Invoke-WebRequest -Uri "$unityBase/mcp" -Method Post -ContentType 'application/json' `
        -Headers $script:unityRpcHeaders -Body ($unityMessage | ConvertTo-Json -Depth 100 -Compress) `
        -TimeoutSec $TimeoutSeconds
    if ($unityResponse.Headers.ContainsKey('Mcp-Session-Id')) {
        $script:unityRpcHeaders['Mcp-Session-Id'] = [string]($unityResponse.Headers['Mcp-Session-Id'] | Select-Object -First 1)
    }
    if ($Notification) { return }
    $unityContent = [string]$unityResponse.Content
    if ($unityContent.TrimStart().StartsWith('{')) {
        $unityEnvelope = ConvertFrom-Json -InputObject $unityContent -AsHashtable
    } else {
        $unityEnvelope = $null
        foreach ($unityLine in ($unityContent -split '\r?\n')) {
            if (!$unityLine.StartsWith('data:')) { continue }
            $unityEvent = ConvertFrom-Json -InputObject $unityLine.Substring(5).Trim() -AsHashtable
            if ($unityEvent.ContainsKey('id') -and $unityEvent.id -eq $unityMessage.id) { $unityEnvelope = $unityEvent }
        }
    }
    if ($null -eq $unityEnvelope) { throw "MCP returned no response for $RpcMethod." }
    if ($unityEnvelope.ContainsKey('error')) { throw ($unityEnvelope.error | ConvertTo-Json -Depth 30 -Compress) }
    return $unityEnvelope.result
}

try {
    $unityInitialize = Send-UnityRpc 'initialize' @{
        protocolVersion = '2024-11-05'
        capabilities = @{}
        clientInfo = @{ name = 'Portfolio4 verification'; version = '1.0' }
    }
    $script:unityRpcHeaders['MCP-Protocol-Version'] = $unityInitialize.protocolVersion
    Send-UnityRpc 'notifications/initialized' @{} -Notification
    if ($Instance) {
        $unitySelection = Send-UnityRpc 'tools/call' @{ name = 'set_active_instance'; arguments = @{ instance = $Instance } }
        if ($unitySelection.isError) { throw ($unitySelection | ConvertTo-Json -Depth 30 -Compress) }
    }
    Send-UnityRpc $Method $unityParams | ConvertTo-Json -Depth 100
} finally {
    if ($script:unityRpcHeaders.ContainsKey('Mcp-Session-Id')) {
        try {
            $null = Invoke-WebRequest -Uri "$unityBase/mcp" -Method Delete -Headers $script:unityRpcHeaders -TimeoutSec 5
        } catch { Write-Verbose 'MCP session cleanup was unavailable; no session identifier was saved.' }
    }
}
