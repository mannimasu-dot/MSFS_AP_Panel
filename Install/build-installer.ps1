<#
Builds Install\MSFS_AP_Panel_Setup.exe:
  1. Publishes the application (self-contained, win-x64) into Install\publish
  2. Compiles Install\MSFS_AP_Panel.iss with Inno Setup 6

Requirements: .NET SDK and Inno Setup 6 (winget install JRSoftware.InnoSetup)
#>

$ErrorActionPreference = 'Stop'

$installDir = $PSScriptRoot
$repoRoot = Split-Path -Parent $installDir
$publishDir = Join-Path $installDir 'publish'

$candidates = @(
	"$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
	"${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
	"$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 (ISCC.exe) not found. Install it with: winget install JRSoftware.InnoSetup" }

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

Write-Host "Publishing application..."
dotnet publish (Join-Path $repoRoot 'MSFS_AP_Panel.csproj') -c Release -r win-x64 --self-contained true -p:Platform=x64 -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Write-Host "Compiling installer..."
& $iscc (Join-Path $installDir 'MSFS_AP_Panel.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed." }

Write-Host "Done: $(Join-Path $installDir 'MSFS_AP_Panel_Setup.exe')"
