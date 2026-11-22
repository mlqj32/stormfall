$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$rootPrefix = $projectRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$manifest = Get-Content -LiteralPath (Join-Path $projectRoot 'SourceAssets/CompressedAssets/manifest.json') -Raw | ConvertFrom-Json

foreach ($asset in $manifest.assets) {
    $targetPath = [IO.Path]::GetFullPath((Join-Path $projectRoot $asset.path))
    $archivePath = [IO.Path]::GetFullPath((Join-Path $projectRoot $asset.archive))
    if (!$targetPath.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase) -or !$archivePath.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Asset paths must remain inside the project.'
    }
    if (Test-Path -LiteralPath $targetPath) {
        if ((Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash -ieq $asset.sha256) {
            Write-Output "Already restored: $($asset.path)"
            continue
        }
        throw "Existing asset differs from the archive; preserve or move it before restoring: $($asset.path)"
    }
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($targetPath)) | Out-Null
    $temporaryPath = $targetPath + '.restore-' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        $sourceStream = [IO.File]::OpenRead($archivePath)
        try {
            $gzipStream = [IO.Compression.GZipStream]::new($sourceStream, [IO.Compression.CompressionMode]::Decompress)
            try {
                $outputStream = [IO.File]::Create($temporaryPath)
                try { $gzipStream.CopyTo($outputStream) } finally { $outputStream.Dispose() }
            } finally { $gzipStream.Dispose() }
        } finally { $sourceStream.Dispose() }
        if ((Get-Item -LiteralPath $temporaryPath).Length -ne $asset.size -or (Get-FileHash -LiteralPath $temporaryPath -Algorithm SHA256).Hash -ine $asset.sha256) {
            throw "Restored asset failed size or SHA-256 validation: $($asset.path)"
        }
        Move-Item -LiteralPath $temporaryPath -Destination $targetPath
        Write-Output "Restored and verified: $($asset.path)"
    } finally {
        if (Test-Path -LiteralPath $temporaryPath) { Remove-Item -LiteralPath $temporaryPath }
    }
}
