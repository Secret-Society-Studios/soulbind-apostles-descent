$ErrorActionPreference = 'Stop'
$projectRoot = (Get-Location).Path
$assetsRoot = [IO.Path]::GetFullPath((Join-Path $projectRoot 'Assets')) + [IO.Path]::DirectorySeparatorChar
$planPath = Join-Path $projectRoot 'Docs/RemovedAssets.json'
$plan = Get-Content -LiteralPath $planPath -Raw | ConvertFrom-Json

# Validate every concrete path and hash before creating the backup or removing a file.
foreach ($entry in $plan.entries) {
    $target = [IO.Path]::GetFullPath((Join-Path $projectRoot $entry.path))
    if (!$target.StartsWith($assetsRoot, [StringComparison]::OrdinalIgnoreCase)) { throw "Outside Assets: $target" }
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant() -ne $entry.sha256) {
        throw "Changed since audit: $target"
    }
}

$archiveFolder = Join-Path $projectRoot 'AssetArchive'
[IO.Directory]::CreateDirectory($archiveFolder) | Out-Null
$archivePath = Join-Path $archiveFolder ('unused-assets-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.zip')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($archivePath, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($entry in $plan.entries) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,
            (Join-Path $projectRoot $entry.path), $entry.path, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $archive.Dispose() }

# Read the actual ZIP back and verify all bytes before removing the original files.
$archive = [IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    foreach ($entry in $plan.entries) {
        $stream = $archive.GetEntry($entry.path).Open()
        $sha = [Security.Cryptography.SHA256]::Create()
        try {
            $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant()
            if ($hash -ne $entry.sha256) { throw "Backup validation failed: $($entry.path)" }
        } finally { $stream.Dispose(); $sha.Dispose() }
    }
} finally { $archive.Dispose() }

foreach ($entry in $plan.entries) {
    $target = [IO.Path]::GetFullPath((Join-Path $projectRoot $entry.path))
    if (!$target.StartsWith($assetsRoot, [StringComparison]::OrdinalIgnoreCase)) { throw "Outside Assets: $target" }
    Remove-Item -LiteralPath $target
}
$plan | Add-Member -NotePropertyName archive -NotePropertyValue ('AssetArchive/' + [IO.Path]::GetFileName($archivePath)) -Force
$plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $planPath -Encoding utf8
Write-Output "Removed $($plan.assets) unused assets and their metadata. Verified recovery ZIP: $archivePath"
