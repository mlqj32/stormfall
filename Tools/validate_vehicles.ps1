param([ValidateSet('Logic','Graphics','Items','Supplies')][string]$Mode='Logic',[int[]]$Maps=@(0,1,2))
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $root 'Builds/Vehicles/Stormfall.exe'
$evidence=Join-Path $root 'Validation/Vehicles'
foreach($map in $Maps){
 $working=Join-Path $evidence "Runs/$Mode/Map$map"
 New-Item -ItemType Directory -Force $working | Out-Null
 $flag=switch($Mode){'Logic'{'-storm-vehicle-test'} 'Graphics'{'-storm-vehicle-test'} 'Items'{'-storm-items-test'} 'Supplies'{'-storm-daylight-test'}}
 $render=if($Mode -eq 'Graphics'){'-batchmode -storm-render-balanced -screen-width 1600 -screen-height 900 -screen-fullscreen 0'}else{'-batchmode -nographics'}
 $log=Join-Path $evidence "$($Mode.ToLowerInvariant())-map$map.log"
 $player=$null
 try{
  $player=Start-Process $exe -ArgumentList "$render $flag -storm-map $map -job-worker-count 2 -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(-not $player.WaitForExit(1000)){if($timer.Elapsed.TotalSeconds -gt 600){throw "Timeout $Mode map $map"}}
  Get-Content $log | Select-String 'VEHICLE_PASS|VEHICLE_FAIL|VEHICLE_COVERAGE|CONSUMABLE_TEST_|DAYLIGHT_SUPPLY_|^FAIL |Exception'
  if($player.ExitCode -ne 0){throw "Failed $Mode map $map exit=$($player.ExitCode)"}
  if(-not (Select-String $log -Pattern 'VEHICLE_PASS|CONSUMABLE_TEST_PASS|DAYLIGHT_SUPPLY_PASS' -Quiet)){throw 'Missing completion marker'}
 }finally{if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
}
