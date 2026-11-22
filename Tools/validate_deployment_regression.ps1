param([string]$Executable="$PSScriptRoot/../Builds/DeploymentBalance/Stormfall.exe",[switch]$SkipArsenal)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
$player=(Resolve-Path $Executable).Path
$runs=@(@('arsenal',0),@('arsenal',1),@('arsenal',2),@('tactics',0),@('ai-match',2))
if($SkipArsenal){$runs=@(@('tactics',0),@('ai-match',2))}
foreach($run in $runs){
    $kind=$run[0];$map=$run[1]
    $folder=Join-Path $root "Validation/DeploymentBalance/Regression/$kind-map$map"
    New-Item -ItemType Directory -Force $folder | Out-Null
    $process=Start-Process $player -WorkingDirectory $folder -ArgumentList "-batchmode -nographics -storm-$kind-test -storm-map $map -job-worker-count 2 -logFile $folder/player.log" -WindowStyle Hidden -PassThru
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(-not $process.WaitForExit(1000)){
        if($timer.Elapsed.TotalSeconds -gt 900){Stop-Process -Id $process.Id;throw "Timeout $kind map $map; see $folder"}
    }
    Get-Content "$folder/player.log" | Select-String '^ARSENAL_|^BOT_TACTICS_|^AI_FULL_MATCH_|^AI_TACTICS_MATCH|^AI_VEHICLES_MATCH|^FAIL |Exception'
    if($process.ExitCode -ne 0){throw "Failed $kind map $map; see $folder"}
}
