param(
    [ValidateSet('Baseline','Extreme','Balanced')][string]$Mode='Extreme',
    [ValidateRange(0,2)][int]$Map=0
)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$label=if($Map -eq 0){$Mode.ToLowerInvariant()}else{"$($Mode.ToLowerInvariant())-map$Map"}
$outputRoot=Join-Path $projectRoot "Validation/FarClarity/$label"
New-Item -ItemType Directory -Force $outputRoot | Out-Null
$build=if($Mode -eq 'Baseline'){'ClarityBaseline'}else{'FarClarity'}
$executable=Join-Path $projectRoot "Builds/$build/Stormfall.exe"
$playerLog=Join-Path $projectRoot "Validation/FarClarity/$label-player.log"
$gpuLog=Join-Path $projectRoot "Validation/FarClarity/$label-gpu.csv"
$quality=if($Mode -eq 'Balanced'){'-storm-render-balanced'}elseif($Mode -eq 'Extreme'){'-storm-render-extreme'}else{''}
$player=$null
try {
    'timestamp, utilization.gpu [%], memory.used [MiB], power.draw [W], temperature.gpu' | Set-Content -LiteralPath $gpuLog
    $player=Start-Process -FilePath $executable -ArgumentList "-batchmode -storm-clarity-test -storm-map $Map $quality -logFile $playerLog" -WorkingDirectory $outputRoot -WindowStyle Hidden -PassThru
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(-not $player.WaitForExit(1000)) {
        if($timer.Elapsed.TotalSeconds -gt 240){Stop-Process -Id $player.Id;throw "Benchmark timeout: $label"}
        # One-shot sampling avoids losing a short run to nvidia-smi's buffered -l output.
        & 'C:/Windows/system32/nvidia-smi.exe' --query-gpu=timestamp,utilization.gpu,memory.used,power.draw,temperature.gpu --format=csv,noheader | Add-Content -LiteralPath $gpuLog
    }
    Get-Content -LiteralPath $playerLog | Select-String -Pattern 'CLARITY_BENCH_|CLARITY_CHECK_FAIL|CLARITY_TEST_'
    if($player.ExitCode -ne 0){throw "Benchmark failed: $label ($($player.ExitCode))"}
} finally {
    if($player -and -not $player.HasExited){Stop-Process -Id $player.Id}
}
