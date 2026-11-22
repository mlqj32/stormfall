param(
    [string]$Executable = "$PSScriptRoot/../Builds/TacticsLoot/Stormfall.exe",
    [string]$Output = "$PSScriptRoot/../Validation/Performance60/NativeClosure/Regression"
)
$ErrorActionPreference = 'Stop'
$player = (Resolve-Path $Executable).Path
$Output = [IO.Path]::GetFullPath($Output)
if (Get-Process Stormfall -ErrorAction SilentlyContinue) { throw 'Close the running game before validation.' }
New-Item -ItemType Directory -Force -Path $Output | Out-Null
Push-Location $Output
try {
    foreach ($map in 0,1,2) {
        & $player -batchmode -nographics -storm-ai-test -storm-map $map -job-worker-count 2 -logFile "$Output/ai-map$map.log" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "AI regression failed on map $map; see $Output/ai-map$map.log" }
        Get-Content "Validation/AIBehavior/Map$map/results.txt" | Select-String '^AI_SOAK|^AI_BEHAVIOR_'
    }
    & $player -storm-clarity-test -storm-render-balanced -storm-render-static -screen-width 2560 -screen-height 1440 -screen-fullscreen 0 -logFile "$Output/clarity.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Clarity regression failed; see $Output/clarity.log" }
    Get-Content 'Validation/FarClarity/results.txt' | Select-String '^CLARITY_TEST_'
    & $player -storm-vehicle-test -storm-map 0 -storm-render-balanced -storm-render-static -screen-width 2560 -screen-height 1440 -screen-fullscreen 0 -logFile "$Output/vehicles.log" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Vehicle regression failed; see $Output/vehicles.log" }
    Get-Content 'Validation/Vehicles/Map0/results.txt' | Select-String '^VEHICLE_'
} finally { Pop-Location }
