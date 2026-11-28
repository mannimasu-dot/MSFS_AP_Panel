<#
Cleanup script: moves the SimConnect SDK Samples/Documentation and detected SimConnect binaries into a backup directory.
Does not delete anything irreversibly - files are moved so they can be restored if needed.
#>

param(
	[switch] $Force
)

$root = Split-Path -Parent $MyInvocation.MyCommand.Definition
$timestamp = Get-Date -Format "yyyyMMdd_HHmmss"
$backup = Join-Path $root "removed_simconnect_backup_$timestamp"

Write-Host "Working directory: $root"
Write-Host "Backup folder: $backup"

if (-not $Force)
{
	$ans = Read-Host "This script moves 'Samples/', 'Documentation/' and SimConnect*.dll to $backup. Continue? (Y/N)"
	if ($ans -ne 'Y' -and $ans -ne 'y') { Write-Host "Aborted."; exit 0 }
}

New-Item -ItemType Directory -Path $backup -Force | Out-Null

$itemsMoved = @()

$pathsToRemove = @("Samples", "Documentation")
foreach ($p in $pathsToRemove)
{
	$full = Join-Path $root $p
	if (Test-Path $full)
	{
		$dest = Join-Path $backup $p
		Write-Host "Moving $full -> $dest"
		Move-Item -Path $full -Destination $dest -Force
		$itemsMoved += $full
	}
}

# SimConnect binaries in repo root or subfolders
$dllPatterns = @('SimConnect*.dll','SimConnect_*.dll')
Get-ChildItem -Path $root -Recurse -Include $dllPatterns -File -ErrorAction SilentlyContinue | ForEach-Object {
	$relative = $_.FullName.Substring($root.Length).TrimStart('\')
	$destDir = Join-Path $backup (Split-Path $relative)
	if (-not (Test-Path $destDir)) { New-Item -ItemType Directory -Path $destDir -Force | Out-Null }
	Write-Host "Moving $($_.FullName) -> $destDir"
	Move-Item -Path $_.FullName -Destination $destDir -Force
	$itemsMoved += $_.FullName
}

if ($itemsMoved.Count -eq 0) { Write-Host "No SDK files found to move." } else { Write-Host "Moved: $($itemsMoved.Count) items." }

Write-Host "Done. Backup is located in: $backup"
Write-Host "Note: To delete the files permanently, delete the backup directory manually."