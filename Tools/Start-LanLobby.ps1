param([int]$Port=8787,[string]$Node='D:/DevTools/Node/node.exe')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if(-not (Test-Path "$root/Server/node_modules/ws")){throw 'Run npm ci inside Server first.'}
$previousHost=$env:HOST;$previousPort=$env:PORT
try {
 $env:HOST='0.0.0.0';$env:PORT="$Port"
 Write-Output "Starting LAN lobby on port $Port. Other PCs use ws://HOST-LAN-IP:$Port/ws"
 & $Node "$root/Server/server.mjs"
} finally {$env:HOST=$previousHost;$env:PORT=$previousPort}
