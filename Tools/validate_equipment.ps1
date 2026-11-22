param(
 [ValidateSet('Equipment','EquipmentVisual','Arsenal','Visual','Balance','Items','Navigation')][string]$Mode='Equipment',
 [ValidateRange(0,2)][int[]]$Maps=@(0,1,2)
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$evidence=Join-Path $projectRoot 'Validation/Equipment'
$exe=Join-Path $projectRoot 'Builds/Equipment/Stormfall.exe'
foreach($map in $Maps){
 $working=$projectRoot
 $flag='-storm-arsenal-test'
 $graphics='-nographics'
 $batch='-batchmode'
 if($Mode -ne 'Equipment' -and $Mode -ne 'Arsenal'){
  $working=Join-Path $evidence $Mode
  New-Item -ItemType Directory -Force $working | Out-Null
 }
 switch($Mode){
  'Equipment' {$flag='-storm-equipment-test'}
  'EquipmentVisual' {$flag='-storm-equipment-test -storm-equipment-visual -storm-render-balanced -screen-width 1600 -screen-height 900 -screen-fullscreen 0';$graphics='';$batch=''}
  'Visual' {$flag='-storm-arsenal-test -storm-arsenal-visual -storm-render-balanced -screen-width 1600 -screen-height 900 -screen-fullscreen 0';$graphics='';$batch=''}
  'Balance' {$flag='-storm-balance-test'}
  'Items' {$flag='-storm-items-test'}
  'Navigation' {$flag='-storm-ai-test -storm-ai-fixtures-only'}
 }
 $log=Join-Path $evidence "$($Mode.ToLowerInvariant())-map$map.log"
 $player=$null
 try{
  $player=Start-Process -FilePath $exe -ArgumentList "$batch $graphics -job-worker-count 2 $flag -storm-map $map -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(-not $player.WaitForExit(1000)){if($timer.Elapsed.TotalSeconds -gt 600){throw "Timeout: $Mode map $map"}}
  $exitCode=$player.ExitCode
  Get-Content -LiteralPath $log | Select-String -Pattern 'EQUIPMENT_|ARSENAL_|COMBAT_BALANCE_|AI_BEHAVIOR_|CONSUMABLE|^FAIL |Exception'
  if($exitCode -ne 0){throw "Failed: $Mode map $map exit $exitCode"}
  if(-not (Select-String -LiteralPath $log -Pattern 'EQUIPMENT_PASS|ARSENAL_PASS|COMBAT_BALANCE_PASS|AI_BEHAVIOR_PASS|CONSUMABLE.*PASS' -Quiet)){throw 'Missing completion marker'}
 }finally{if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
}
