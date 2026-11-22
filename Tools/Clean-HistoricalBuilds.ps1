param([switch]$Preview)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Directory]::GetParent($PSScriptRoot).FullName
$expectedRoot='D:\Unity\project\Stormfall'
if($projectRoot -ne $expectedRoot){throw 'Unexpected project location. No files were deleted.'}
$buildRoot=[IO.Path]::GetFullPath((Join-Path $projectRoot 'Builds'))
$keepRoot=Join-Path $buildRoot 'TitleRosterFinal'
$reportPath=Join-Path $projectRoot 'Validation\build-cleanup.json'
$record=Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
if($record.completed){Write-Output "Historical cleanup is complete. Current release: D:\Game\Stormfall";return}
if($record.retained -ne $keepRoot){throw 'Retained build does not match the inspected manifest.'}
if((Get-Item -LiteralPath $buildRoot).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Build root is a link.'}
$targets=@($record.deleted)
$allowed=@{}
foreach($entry in $targets){
    $target=[IO.Path]::GetFullPath($entry.path)
    if($target -eq $keepRoot -or [IO.Directory]::GetParent($target).FullName -ne $buildRoot){throw "Unsafe target: $target"}
    if(-not $target.StartsWith($buildRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Target outside Builds: $target"}
    $allowed[$target]=$true
}
foreach($directory in Get-ChildItem -LiteralPath $buildRoot -Directory -Force){
    if($directory.FullName -ne $keepRoot -and -not $allowed.ContainsKey($directory.FullName)){throw "A new, unreviewed build exists: $($directory.FullName). No files were deleted."}
}
$links=@(Get-ChildItem -LiteralPath $buildRoot -Recurse -Force | Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0})
if($links.Count){throw 'Build tree contains a linked path. No files were deleted.'}
foreach($hash in $record.retainedHashes.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $keepRoot $hash.Name) -Algorithm SHA256).Hash -ne $hash.Value){throw "Retained build changed: $($hash.Name). No files were deleted."}
}
if($Preview){
    $targets | Select-Object path,bytes | Format-Table -AutoSize
    "Keep: $keepRoot"
    "Historical builds: $($targets.Count); total: $([math]::Round($record.logicalBytesRemoved/1e9,2)) GB"
    exit 0
}
$running=@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe' OR Name='Stormfall.exe'")
if($running.Count){throw 'Close Unity and Stormfall before cleaning builds.'}
$removed=0
foreach($entry in $targets){
    if(Test-Path -LiteralPath $entry.path){Remove-Item -LiteralPath $entry.path -Recurse -Force;$removed++}
}
$remaining=@(Get-ChildItem -LiteralPath $buildRoot -Directory -Force)
if($remaining.Count -ne 1 -or $remaining[0].FullName -ne $keepRoot){throw 'Unexpected directories remain in Builds.'}
foreach($hash in $record.retainedHashes.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $keepRoot $hash.Name) -Algorithm SHA256).Hash -ne $hash.Value){throw "Retained build verification failed: $($hash.Name)"}
}
foreach($launcher in Get-ChildItem -LiteralPath $projectRoot -Filter 'Play*.cmd' -File){
    $content=Get-Content -LiteralPath $launcher.FullName -Raw
    $content=[regex]::Replace($content,'Builds\\[^\\"\r\n]+\\Stormfall\.exe','Builds\TitleRosterFinal\Stormfall.exe')
    [IO.File]::WriteAllText($launcher.FullName,$content,[Text.UTF8Encoding]::new($false))
}
$record.completed=$true
$record | Add-Member -NotePropertyName removedBuildsThisRun -NotePropertyValue $removed -Force
$record | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $reportPath -Encoding utf8
"Cleanup complete. Removed $removed historical builds. Retained: $keepRoot"
