param([switch]$Preview)
$ErrorActionPreference='Stop'
$projectRoot=[IO.Directory]::GetParent($PSScriptRoot).FullName
if($projectRoot -ne 'D:\Unity\project\Stormfall'){throw 'Unexpected project root.'}
$reportPath=Join-Path $projectRoot 'Validation\model-cleanup.json'
$record=Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
if($record.projectRoot -ne $projectRoot){throw 'Cleanup manifest belongs to another project.'}
if(@($record.blockedReferences).Count){throw 'Cleanup manifest contains referenced assets.'}
if($record.completed){Write-Output 'Model cleanup is already complete.';return}
$allowedPrefixes=@(
    'Assets/ThirdParty/CC0_Vroid/',
    'Assets/Resources/Stormfall/CharacterLods/',
    'Validation/GithubCharacters/Downloads/',
    'Validation/MapCycle/Downloads/'
)
$allowedExact=@(
    'Assets/ThirdParty/GithubCharacters/Locomotion/HumanoidWalk.fbx',
    'Assets/ThirdParty/GithubCharacters/Locomotion/HumanoidWalk.fbx.meta',
    'Validation/TitleRoster/Ayaka.zip',
    'Validation/TitleRoster/Ganyu.zip',
    'Validation/TitleRoster/Raiden.zip',
    'Validation/TitleRoster/YaeMiko.zip',
    'Validation/TitleRoster/Yoimiya.zip'
)
$files=@($record.plannedFiles)
foreach($entry in $files){
    $relative=[string]$entry.path
    $allowed=$allowedExact -contains $relative
    foreach($prefix in $allowedPrefixes){if($relative.StartsWith($prefix,[StringComparison]::Ordinal)){$allowed=$true}}
    if(-not $allowed -or $relative.Contains('..')){throw "Unreviewed target: $relative"}
    $target=[IO.Path]::GetFullPath((Join-Path $projectRoot $relative))
    if(-not $target.StartsWith($projectRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Target outside project: $target"}
    $ancestor=Get-Item -LiteralPath $target -Force
    if($ancestor.PSIsContainer){throw "Expected an individual file: $target"}
    while($ancestor -and $ancestor.FullName -ne $projectRoot){
        if($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Linked target: $target"}
        if($ancestor.PSIsContainer){$ancestor=$ancestor.Parent}else{$ancestor=$ancestor.Directory}
    }
    if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $entry.sha256){throw "Target changed after audit: $relative"}
}
foreach($entry in $record.protectedHashes.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $projectRoot $entry.Name) -Algorithm SHA256).Hash -ne $entry.Value){throw "Retained asset changed: $($entry.Name)"}
}
if($Preview){
    Write-Output "Preview passed: $($files.Count) reviewed files, $([math]::Round($record.plannedBytes/1e6,2)) MB. No files deleted."
    return
}
# Standalone players use their packaged *_Data, never project Assets sources.
$running=@(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'")
if($running.Count){throw 'Close the Unity editor before cleaning imported assets.'}
# Delete only the exact audited files. No recursive directory deletion.
$removedBytes=0L
foreach($entry in $files){
    $target=Join-Path $projectRoot $entry.path
    Remove-Item -LiteralPath $target -Force
    $removedBytes+=[long]$entry.bytes
}
foreach($relative in @('Assets/ThirdParty/CC0_Vroid','Validation/GithubCharacters/Downloads','Validation/MapCycle/Downloads')){
    $cacheRoot=[IO.Path]::GetFullPath((Join-Path $projectRoot $relative))
    $directories=@(Get-ChildItem -LiteralPath $cacheRoot -Directory -Recurse -Force | Sort-Object { $_.FullName.Length } -Descending)
    foreach($directory in $directories){
        if(-not $directory.FullName.StartsWith($cacheRoot+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Directory outside cleanup root.'}
        if($directory.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked directory in cleanup tree.'}
        if(@(Get-ChildItem -LiteralPath $directory.FullName -Force).Count -eq 0){Remove-Item -LiteralPath $directory.FullName -Force}
    }
}
foreach($entry in $files){if(Test-Path -LiteralPath (Join-Path $projectRoot $entry.path)){throw "Target still exists: $($entry.path)"}}
foreach($entry in $record.protectedHashes.PSObject.Properties){
    if((Get-FileHash -LiteralPath (Join-Path $projectRoot $entry.Name) -Algorithm SHA256).Hash -ne $entry.Value){throw "Retained asset verification failed: $($entry.Name)"}
}
$record.completed=$true
$record | Add-Member -NotePropertyName removedFiles -NotePropertyValue $files.Count -Force
$record | Add-Member -NotePropertyName removedBytes -NotePropertyValue $removedBytes -Force
$record | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath -Encoding utf8
Write-Output "Model cleanup complete: $($files.Count) files, $([math]::Round($removedBytes/1e6,2)) MB. All retained hashes verified."
