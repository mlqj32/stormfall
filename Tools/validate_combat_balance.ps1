param(
    [ValidateSet('Combat','Navigation')][string]$Mode='Combat',
    [ValidateRange(0,2)][int[]]$Maps=@(0,1,2)
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $projectRoot 'Builds/CombatBalance/Stormfall.exe'
$evidence=Join-Path $projectRoot 'Validation/CombatBalance'
New-Item -ItemType Directory -Force $evidence | Out-Null
foreach($map in $Maps) {
    $log=Join-Path $evidence "$($Mode.ToLowerInvariant())-map$map.log"
    $working=$projectRoot
    $flag='-storm-balance-test'
    if($Mode -eq 'Navigation') {
        $working=Join-Path $evidence 'Navigation'
        New-Item -ItemType Directory -Force $working | Out-Null
        $flag='-storm-ai-test -storm-ai-fixtures-only'
    }
    $player=$null
    try {
        $player=Start-Process -FilePath $exe -ArgumentList "-batchmode -nographics -job-worker-count 2 $flag -storm-map $map -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
        $timer=[Diagnostics.Stopwatch]::StartNew()
        while(-not $player.WaitForExit(1000)) {
            if($timer.Elapsed.TotalSeconds -gt 600){throw "Validation timeout: $Mode map $map"}
        }
        $exitCode=$player.ExitCode
        Get-Content -LiteralPath $log | Select-String -Pattern 'COMBAT_BALANCE_|AI_BEHAVIOR_|^FAIL |Exception'
        if($exitCode -ne 0){throw "Validation failed: $Mode map $map exit $exitCode"}
        if(-not (Select-String -LiteralPath $log -Pattern 'COMBAT_BALANCE_PASS|AI_BEHAVIOR_PASS' -Quiet)){throw 'Missing completion marker'}
    } finally {
        if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}
    }
}
