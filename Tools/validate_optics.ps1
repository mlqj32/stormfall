param([ValidateSet('Optics','Graphics','Equipment','Arsenal','Items','Classic','Shadow')][string[]]$Modes=@('Optics','Equipment','Arsenal','Items','Classic'))
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $projectRoot 'Builds/Optics/Stormfall.exe'
$evidence=Join-Path $projectRoot 'Validation/Optics'
foreach($mode in $Modes){
 $working=Join-Path $evidence "Runs/$mode"
 New-Item -ItemType Directory -Force $working | Out-Null
 $flag=switch($mode){'Optics'{'-storm-optics-test'} 'Graphics'{'-storm-optics-test'} 'Equipment'{'-storm-equipment-test'} 'Arsenal'{'-storm-arsenal-test'} 'Items'{'-storm-items-test'} 'Classic'{'-storm-classic-test'} 'Shadow'{'-storm-shadow-test'}}
 $graphics=if($mode -in @('Graphics','Shadow')){'-batchmode -storm-render-balanced -screen-width 1600 -screen-height 900 -screen-fullscreen 0'}else{'-batchmode -nographics'}
 $log=Join-Path $evidence "$($mode.ToLowerInvariant())-verified.log"
 $player=$null
 try{
  $player=Start-Process -FilePath $exe -ArgumentList "$graphics -job-worker-count 2 $flag -storm-map 0 -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(-not $player.WaitForExit(1000)){if($timer.Elapsed.TotalSeconds -gt 600){throw "Timeout: $mode"}}
  Get-Content -LiteralPath $log | Select-String -Pattern 'OPTICS_|CLASSIC_WORLD_|EQUIPMENT_|ARSENAL_|CONSUMABLE_TEST_|SHADOW_TEST_|^FAIL |Exception'
  if($player.ExitCode -ne 0){throw "Failed: $mode exit $($player.ExitCode)"}
  if(-not (Select-String -LiteralPath $log -Pattern 'OPTICS_PASS|CLASSIC_WORLD_PASS|EQUIPMENT_PASS|ARSENAL_PASS|CONSUMABLE_TEST_PASS|SHADOW_TEST_PASS' -Quiet)){throw "Missing completion marker: $mode"}
 }finally{if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
}
