param([ValidateSet('Tactics','Graphics','Navigation','Soak','Match','Classic','Equipment','Items','Supplies','Arsenal','Balance','WorldArena','Vehicles','WorldGraphics')][string]$Mode='Tactics',[ValidateRange(0,2)][int[]]$Maps=@(0,1,2),[int]$Seed=0)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $root 'Builds/WorldArenaFinal/Stormfall.exe'
$evidence=Join-Path $root 'Validation/WorldArena'
foreach($map in $Maps){
 $working=Join-Path $evidence "Runs/$Mode/Map$map"
 New-Item -ItemType Directory -Force $working | Out-Null
 $flag=switch($Mode){
  'WorldArena'{'-storm-world-arena-test'} 'Vehicles'{'-storm-vehicle-test'} 'WorldGraphics'{'-storm-world-arena-test'}
  'Tactics'{'-storm-tactics-test'} 'Graphics'{'-storm-tactics-test'}
  'Navigation'{'-storm-ai-test -storm-ai-fixtures-only'} 'Soak'{'-storm-ai-test'} 'Match'{'-storm-ai-match-test'}
  'Classic'{'-storm-classic-test'} 'Equipment'{'-storm-equipment-test'} 'Items'{'-storm-items-test'}
  'Supplies'{'-storm-daylight-test'} 'Arsenal'{'-storm-arsenal-test'} 'Balance'{'-storm-balance-test'}
 }
 if($Seed -ne 0){$flag+=" -storm-match-seed $Seed"}
 $render=if($Mode -eq 'Graphics' -or $Mode -eq 'WorldGraphics'){'-batchmode -storm-render-balanced -screen-width 1280 -screen-height 720 -screen-fullscreen 0'}else{'-batchmode -nographics'}
 $log=Join-Path $evidence "$($Mode.ToLowerInvariant())-map$map$(if($Seed -ne 0){"-seed$Seed"}).log"
 $player=$null
 try{
  $player=Start-Process $exe -ArgumentList "$render $flag -storm-map $map -job-worker-count 2 -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(-not $player.WaitForExit(1000)){if($timer.Elapsed.TotalSeconds -gt 1200){throw "Timeout $Mode map $map"}}
  Get-Content $log | Select-String 'WORLD_ARENA_|VEHICLE_|BOT_TACTICS_|AI_BEHAVIOR_|AI_FULL_MATCH_|AI_SOAK|CONSUMABLE_TEST_|DAYLIGHT_SUPPLY_|CLASSIC_WORLD_|EQUIPMENT_PASS|EQUIPMENT_FAIL|ARSENAL_PASS|ARSENAL_FAIL|COMBAT_BALANCE_|^FAIL |Exception'
  if($player.ExitCode -ne 0){throw "Failed $Mode map $map exit=$($player.ExitCode)"}
  if(-not (Select-String $log -Pattern 'WORLD_ARENA_PASS|VEHICLE_PASS|BOT_TACTICS_PASS|AI_BEHAVIOR_PASS|AI_FULL_MATCH_PASS|CONSUMABLE_TEST_PASS|DAYLIGHT_SUPPLY_PASS|CLASSIC_WORLD_PASS|EQUIPMENT_PASS|ARSENAL_PASS|COMBAT_BALANCE_PASS' -Quiet)){throw 'Missing completion marker'}
 }finally{if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
}
