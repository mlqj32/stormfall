param([string]$Executable="$PSScriptRoot/../Builds/TacticsLoot/Stormfall.exe",[string[]]$Only)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
$player=(Resolve-Path $Executable).Path
$runs=@(@('loot-integrity',0),@('equipment',0),@('arsenal',0),@('tactics',0),@('tactics',1),@('tactics',2),@('loot-visual',0),@('navigation',0),@('recovery',2),@('loot-graphics',0),@('optics',0),@('ai-match',2))
if($Only){$runs=@($runs | Where-Object {$Only -contains $_[0]})}
foreach($run in $runs){
    $deadline=[DateTime]::UtcNow.AddMinutes(20)
    while(Get-Process Unity,Stormfall -ErrorAction SilentlyContinue){if([DateTime]::UtcNow -gt $deadline){throw 'An existing build/game/test is still running; no process was interrupted.'};Start-Sleep -Seconds 2}
    $kind=$run[0];$map=$run[1]
    $folder=Join-Path $root "Validation/TacticsLoot/Regression/$kind-map$map"
    New-Item -ItemType Directory -Force $folder | Out-Null
    $mode='-batchmode -nographics';$flags="-storm-$kind-test";$windowStyle='Hidden'
    switch($kind){
        'navigation' {$flags='-storm-ai-test -storm-ai-fixtures-only'}
        'recovery' {$flags='-storm-ai-test -storm-ai-probes-only'}
        'loot-graphics' {$mode='-screen-width 2560 -screen-height 1440 -screen-fullscreen 0';$flags='-storm-loot-integrity-test -storm-render-balanced';$windowStyle='Normal'}
    }
    $process=Start-Process $player -WorkingDirectory $folder -ArgumentList "$mode $flags -storm-map $map -job-worker-count 2 -logFile $folder/player.log" -WindowStyle $windowStyle -PassThru
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(-not $process.WaitForExit(1000)){
        if($timer.Elapsed.TotalSeconds -gt 900){Stop-Process -Id $process.Id;throw "Timeout $kind map $map"}
    }
    Get-Content "$folder/player.log" | Select-String '^LOOT_INTEGRITY_|^EQUIPMENT_|^ARSENAL_|^BOT_TACTICS_|^LOOT_VISIBILITY_|^AI_BEHAVIOR_|^OPTICS_|^AI_FULL_MATCH_|^AI_TACTICS_MATCH|^AI_VEHICLES_MATCH|^FAIL |Exception'
    if($process.ExitCode -ne 0){throw "Failed $kind map $map; see $folder/player.log"}
}
