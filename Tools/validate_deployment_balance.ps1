param([int[]]$Maps=@(0,1,2),[switch]$Legacy,[int]$Seed=0,[string]$Label='Candidate',
    [string]$Executable="$PSScriptRoot/../Builds/DeploymentBalance/Stormfall.exe")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
$player=(Resolve-Path $Executable).Path
foreach($map in $Maps){
    $runSeed=if($Seed -eq 0){87211+$map}else{$Seed}
    $output=Join-Path $root "Validation/DeploymentBalance/$Label/Map$map-Seed$runSeed"
    New-Item -ItemType Directory -Force $output | Out-Null
    $arguments=@('-batchmode','-nographics','-storm-deployment-balance-test','-storm-map',"$map",'-storm-match-seed',"$runSeed",'-storm-drop-output',$output,'-job-worker-count','2','-logFile',"$output/player.log")
    if($Legacy){$arguments+='-storm-drop-legacy'}
    & $player @arguments | Out-Null
    Get-Content "$output/results.txt" | Select-String '^OPENING |^DEPLOYMENT_BALANCE_|^FAIL '
    if($LASTEXITCODE -ne 0){throw "Deployment validation failed for map $map. See $output"}
}
