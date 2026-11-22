param(
    [string]$Executable = "$PSScriptRoot/../Builds/TacticsLoot/Stormfall.exe",
    [int[]]$Maps = @(0, 1, 2),
    [ValidateRange(8, 120)][int]$Seconds = 30,
    [switch]$Stress,
    [string]$Output
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path "$PSScriptRoot/..").Path
$player = (Resolve-Path $Executable).Path
if (Get-Process Stormfall -ErrorAction SilentlyContinue) { throw 'Close the running game before measuring performance.' }
if (!$Output) { $Output = Join-Path $project ('Validation/Performance60/Recheck-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) }
$Output = [IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Force -Path $Output | Out-Null
Push-Location $project
try {
    foreach ($map in $Maps) {
        $destination = Join-Path $Output "Map$map"
        $arguments = @('-storm-performance-test', '-storm-perf-live', '-storm-perf-acceptance',
            '-storm-perf-seconds', "$Seconds", '-storm-render-balanced', '-storm-render-static',
            '-screen-width', '2560', '-screen-height', '1440', '-screen-fullscreen', '0',
            '-storm-map', "$map", '-storm-perf-output', $destination, '-logFile', "$Output/map$map.log")
        if ($Stress -and $map -eq 0) { $arguments += '-storm-perf-stress' }
        # A visible game window is required: hidden/minimized windows can omit rendering.
        & $player @arguments | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Map $map did not meet the native 60 FPS gate. See $Output/map$map.log" }
        Get-Content "$destination/results.txt" | Select-String '^PERF |^NATIVE60_|^COMBAT_LIFECYCLE'
    }
} finally { Pop-Location }
