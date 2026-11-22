param([switch]$Preview)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Directory]::GetParent($PSScriptRoot).FullName
if($projectRoot -ne 'D:\Unity\project\Stormfall'){throw 'Unexpected project root.'}
$reportPath=Join-Path $projectRoot 'Validation\project-cleanup.json'
$record=Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
if($record.projectRoot -ne $projectRoot){throw 'Cleanup manifest project mismatch.'}
if($record.completed){Write-Output 'Project cleanup is already complete.';return}
$allowedRoots=@('Validation','Logs','_zcode_tmp','Assets/_zcode_tmp','Tools/__pycache__',
    'Library/PlayerDataCache','Library/Bee','Library/BurstCache','Library/TempArtifacts',
    'Library/BuildPlayerData','Library/BuildInstructions')
function Check-Target([string]$relative){
    $allowed=$relative -eq 'Assets/_zcode_tmp.meta'
    foreach($prefix in $allowedRoots){if($relative -eq $prefix -or $relative.StartsWith($prefix+'/',[StringComparison]::Ordinal)){$allowed=$true}}
    if(-not $allowed -or $relative -match '(^|/)\.\.(/|$)'){throw "Unreviewed target: $relative"}
    $absolute=[IO.Path]::GetFullPath((Join-Path $projectRoot $relative))
    if(-not $absolute.StartsWith($projectRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Outside project: $absolute"}
    $item=Get-Item -LiteralPath $absolute -Force
    $ancestor=$item
    while($ancestor -and $ancestor.FullName -ne $projectRoot){
        if($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Linked target: $absolute"}
        if($ancestor -is [IO.DirectoryInfo]){$ancestor=$ancestor.Parent}else{$ancestor=$ancestor.Directory}
    }
    if(-not $ancestor){throw "Unable to verify target ancestry: $absolute"}
    return $item
}
function Check-Memory {
    $status=Get-CimInstance Win32_OperatingSystem
    $used=100*(1-$status.FreePhysicalMemory/$status.TotalVisibleMemorySize)
    if($used -ge 80){throw "STOP: physical memory reached $used percent."}
}
Check-Memory
if(@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'").Count){throw 'Close the Unity editor before cleaning generated project caches.'}
$files=@($record.plannedFiles)
$counter=0
Write-Output "Checking $($files.Count) audited deletion targets."
foreach($entry in $files){
    $item=Check-Target $entry.path
    if($item.PSIsContainer){throw "Expected a file: $($entry.path)"}
    if((Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash -ne $entry.sha256){throw "File changed since audit: $($entry.path)"}
    if((++$counter)%100 -eq 0){Check-Memory}
}
foreach($relative in $record.emptyDirectories){
    $item=Check-Target $relative
    if(-not $item.PSIsContainer){throw "Expected a directory: $relative"}
}
Write-Output "Checking $(@($record.protectedHashes.PSObject.Properties).Count) retained-file hashes."
foreach($entry in $record.protectedHashes.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $projectRoot $entry.Name) -Algorithm SHA256).Hash -ne $entry.Value){throw "Retained file changed: $($entry.Name)"}
    if((++$counter)%100 -eq 0){Check-Memory}
}
if($Preview){Write-Output "Preview passed: $($files.Count) files; $([math]::Round($record.plannedBytes/1e9,3)) GB; all protected hashes verified. No files deleted.";return}
if(@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'").Count){throw 'Unity opened during preflight; no files were deleted.'}
Write-Output 'Preflight passed; deleting only the audited files.'
$removedBytes=0L
foreach($entry in $files){
    Remove-Item -LiteralPath (Join-Path $projectRoot $entry.path) -Force
    $removedBytes+=[long]$entry.bytes
    if((++$counter)%100 -eq 0){Check-Memory}
}
# Only audited empty directories, deepest first; never recursive deletion.
foreach($relative in $record.emptyDirectories){
    $target=Join-Path $projectRoot $relative
    if(@(Get-ChildItem -LiteralPath $target -Force).Count -eq 0){Remove-Item -LiteralPath $target -Force}
}
Write-Output 'Deletion finished; verifying retained sources and the current release.'
foreach($entry in $files){if(Test-Path -LiteralPath (Join-Path $projectRoot $entry.path)){throw "Target still present: $($entry.path)"}}
foreach($entry in $record.protectedHashes.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $projectRoot $entry.Name) -Algorithm SHA256).Hash -ne $entry.Value){throw "Retained file verification failed: $($entry.Name)"}
    if((++$counter)%100 -eq 0){Check-Memory}
}
$record.completed=$true
$record | Add-Member -NotePropertyName removedFiles -NotePropertyValue $files.Count -Force
$record | Add-Member -NotePropertyName removedBytes -NotePropertyValue $removedBytes -Force
$record | Add-Member -NotePropertyName completedUtc -NotePropertyValue ([DateTime]::UtcNow.ToString('o')) -Force
$record | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath -Encoding utf8
Write-Output "Project cleanup complete: $($files.Count) files; $([math]::Round($removedBytes/1e9,3)) GB. All protected files verified."
