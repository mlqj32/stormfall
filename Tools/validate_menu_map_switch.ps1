param([switch]$Legacy,[string]$Label='Candidate',[string]$Executable="$PSScriptRoot/../Builds/TacticsLoot/Stormfall.exe")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
$player=(Resolve-Path $Executable).Path
if(Get-Process Stormfall -ErrorAction SilentlyContinue){throw 'Close the running game before measuring map switch frames.'}
$output=Join-Path $root "Validation/MenuMapSwitch/$Label"
New-Item -ItemType Directory -Force $output | Out-Null
$arguments=@('-storm-menu-map-test','-storm-map','0','-storm-menu-output',$output,
    '-storm-render-balanced','-storm-render-static','-screen-width','2560','-screen-height','1440','-screen-fullscreen','0','-logFile',"$output/player.log")
if($Legacy){$arguments+='-storm-menu-map-legacy'}
# Real camera, HUD and presentation: no hidden window or nographics measurement.
& $player @arguments | Out-Null
Get-Content "$output/results.txt" | Select-String '^MENU_SWITCH |^MENU_MAP_SWITCH_|^FAIL '
if($LASTEXITCODE -ne 0){throw "Map switch validation failed: $output"}
