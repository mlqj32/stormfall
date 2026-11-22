param([ValidateSet('Graphics','Logic','Equipment','Arsenal','Shadow','Optics')][string]$Mode='Graphics',[int[]]$Maps=@(0,1,2))
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $root 'Builds/DaylightSupplies/Stormfall.exe'
$evidence=Join-Path $root 'Validation/DaylightSupplies'
foreach($map in $Maps){
 $working=Join-Path $evidence "Runs/$Mode/Map$map"
 New-Item -ItemType Directory -Force $working | Out-Null
 $flag=switch($Mode){'Graphics'{'-storm-daylight-test'} 'Logic'{'-storm-daylight-test'} 'Equipment'{'-storm-equipment-test'} 'Arsenal'{'-storm-arsenal-test'} 'Shadow'{'-storm-shadow-test'} 'Optics'{'-storm-optics-test'}}
 $render=if($Mode -in @('Graphics','Shadow','Optics')){'-batchmode -storm-render-balanced -screen-width 1600 -screen-height 900 -screen-fullscreen 0'}else{'-batchmode -nographics'}
 $log=Join-Path $evidence "$($Mode.ToLowerInvariant())-map$map.log"
 $player=$null
 try{
  $player=Start-Process $exe -ArgumentList "$render $flag -storm-map $map -job-worker-count 2 -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(-not $player.WaitForExit(1000)){if($timer.Elapsed.TotalSeconds -gt 600){throw "Timeout $Mode map $map"}}
  Get-Content $log | Select-String 'DAYLIGHT_SUPPLY_|EQUIPMENT_|ARSENAL_|SHADOW_TEST_|OPTICS_|^FAIL |Exception'
  if($player.ExitCode -ne 0){throw "Failed $Mode map $map exit=$($player.ExitCode)"}
  if(-not (Select-String $log -Pattern 'DAYLIGHT_SUPPLY_PASS|EQUIPMENT_PASS|ARSENAL_PASS|SHADOW_TEST_PASS|OPTICS_PASS' -Quiet)){throw 'Missing test completion marker'}
 }finally{if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
}
