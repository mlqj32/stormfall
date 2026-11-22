param(
 [ValidateSet('Classic','Visual','Equipment','Arsenal','Items','Balance','Navigation')][string]$Mode='Classic',
 [ValidateRange(0,2)][int[]]$Maps=@(0,1,2)
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$evidence=Join-Path $projectRoot 'Validation/ClassicWorld'
$exe=Join-Path $projectRoot 'Builds/ClassicWorld/Stormfall.exe'
$working=Join-Path $evidence $Mode
New-Item -ItemType Directory -Force $working | Out-Null
foreach($map in $Maps){
 $flag=switch($Mode){
  'Classic' {'-storm-classic-test'}
  'Visual' {'-storm-classic-test -storm-classic-visual -storm-render-balanced -screen-width 1600 -screen-height 900 -screen-fullscreen 0'}
  'Equipment' {'-storm-equipment-test'}
  'Arsenal' {'-storm-arsenal-test'}
  'Items' {'-storm-items-test'}
  'Balance' {'-storm-balance-test'}
  'Navigation' {'-storm-ai-test -storm-ai-fixtures-only'}
 }
 $graphics=if($Mode -eq 'Visual'){''}else{'-batchmode -nographics'}
 $log=Join-Path $evidence "$($Mode.ToLowerInvariant())-final-map$map.log"
 $player=$null
 try{
  $player=Start-Process -FilePath $exe -ArgumentList "$graphics -job-worker-count 2 $flag -storm-map $map -logFile $log" -WorkingDirectory $working -WindowStyle Hidden -PassThru
  $timer=[Diagnostics.Stopwatch]::StartNew()
  while(-not $player.WaitForExit(1000)){if($timer.Elapsed.TotalSeconds -gt 600){throw "Timeout: $Mode map $map"}}
  $exitCode=$player.ExitCode
  Get-Content -LiteralPath $log | Select-String -Pattern 'CLASSIC_WORLD_|EQUIPMENT_|ARSENAL_|COMBAT_BALANCE_|AI_BEHAVIOR_|CONSUMABLE_TEST_|^FAIL |Exception'
  if($exitCode -ne 0){throw "Failed: $Mode map $map exit $exitCode"}
  if(-not (Select-String -LiteralPath $log -Pattern 'CLASSIC_WORLD_PASS|EQUIPMENT_PASS|ARSENAL_PASS|COMBAT_BALANCE_PASS|AI_BEHAVIOR_PASS|CONSUMABLE_TEST_PASS' -Quiet)){throw 'Missing completion marker'}
 }finally{if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
}
