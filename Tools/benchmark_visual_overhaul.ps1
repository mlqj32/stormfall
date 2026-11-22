param(
 [ValidateSet('Extreme','Balanced','Regression','Shadow')][string]$Mode='Extreme',
 [ValidateRange(0,2)][int]$Map=0
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$label=if($Mode -eq 'Regression'){'regression'}elseif($Mode -eq 'Shadow'){'shadow'}else{"$($Mode.ToLowerInvariant())-map$Map"}
$destination=Join-Path $projectRoot "Validation/VisualOverhaul/$label"
New-Item -ItemType Directory -Force $destination | Out-Null
$log=Join-Path $projectRoot "Validation/VisualOverhaul/$label-player.log"
$gpu=Join-Path $projectRoot "Validation/VisualOverhaul/$label-gpu.csv"
$flag=if($Mode -eq 'Regression'){'-storm-visual-test'}elseif($Mode -eq 'Shadow'){'-storm-shadow-test'}else{'-storm-clarity-test'}
$quality=if($Mode -eq 'Balanced'){'-storm-render-balanced'}else{'-storm-render-extreme'}
$player=$null
try {
 'timestamp, utilization.gpu [%], memory.used [MiB], power.draw [W], temperature.gpu' | Set-Content -LiteralPath $gpu
 $exe=Join-Path $projectRoot 'Builds/VisualOverhaul/Stormfall.exe'
 $player=Start-Process -FilePath $exe -ArgumentList "-batchmode $flag -storm-map $Map $quality -logFile $log" -WorkingDirectory $destination -WindowStyle Hidden -PassThru
 $timer=[Diagnostics.Stopwatch]::StartNew()
 while(-not $player.WaitForExit(1000)) {
  if($timer.Elapsed.TotalSeconds -gt 300){Stop-Process -Id $player.Id;throw "Render test timeout: $label"}
  & 'C:/Windows/system32/nvidia-smi.exe' --query-gpu=timestamp,utilization.gpu,memory.used,power.draw,temperature.gpu --format=csv,noheader | Add-Content -LiteralPath $gpu
 }
 Get-Content -LiteralPath $log | Select-String -Pattern 'CLARITY_BENCH_|CLARITY_CHECK_FAIL|CLARITY_TEST_|VISUAL_REGRESSION_|VISUAL_CHECK_FAIL|SHADOW_.*(PASS|FAIL)|Exception'
 if($player.ExitCode -ne 0){throw "Render test failed: $label ($($player.ExitCode))"}
} finally {if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}}
