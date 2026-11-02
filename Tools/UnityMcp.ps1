param([string]$Method = 'tools/list', [string]$Json = '{}')
$ErrorActionPreference = 'Stop'
$endpoint = 'http://127.0.0.1:8888/mcp'
$headers = @{ Accept = 'application/json, text/event-stream' }
function Invoke-Mcp($payload) {
    $response = Invoke-WebRequest -Uri $endpoint -Method Post -Body ($payload | ConvertTo-Json -Depth 60 -Compress) -ContentType 'application/json' -Headers $headers -TimeoutSec 60
    $data = ($response.Content -split "`n" | Where-Object { $_.StartsWith('data: ') } | Select-Object -Last 1)
    if ($data) { return ($data.Substring(6) | ConvertFrom-Json) }
    return ($response.Content | ConvertFrom-Json)
}
$init = Invoke-WebRequest -Uri $endpoint -Method Post -Body '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"codex-project-tools","version":"1.0"}}}' -ContentType 'application/json' -Headers $headers -TimeoutSec 15
$headers['Mcp-Session-Id'] = [string]($init.Headers['mcp-session-id'] | Select-Object -First 1)
$result = Invoke-Mcp @{ jsonrpc='2.0'; id=2; method=$Method; params=($Json | ConvertFrom-Json) }
$result | ConvertTo-Json -Depth 70
