<#
.SYNOPSIS
    Builds Release and packs a .pext for distribution.

.DESCRIPTION
    Windows only — Toolbox.exe is a .NET Framework Windows executable that depends on
    Playnite core. Build and test run anywhere; packing does not.

.EXAMPLE
    .\build\package.ps1
    .\build\package.ps1 -ToolboxPath "C:\Playnite\Toolbox.exe"
#>
[CmdletBinding()]
param(
    [string]$ToolboxPath = "$env:LOCALAPPDATA\Playnite\Toolbox.exe",
    [string]$OutputDir = "$PSScriptRoot\..\dist"
)

$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path "$PSScriptRoot\.."
$project = Join-Path $repoRoot 'source\LibraryEntryDuplicator'
$buildOutput = Join-Path $project 'bin\Release'

if (-not (Test-Path $ToolboxPath)) {
    throw "Toolbox.exe not found at '$ToolboxPath'. Pass -ToolboxPath with your Playnite install location."
}

Write-Host 'Running tests...' -ForegroundColor Cyan
dotnet test (Join-Path $repoRoot 'tests\LibraryEntryDuplicator.Tests') --nologo
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

Write-Host 'Building Release...' -ForegroundColor Cyan
dotnet build $project -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

# Toolbox wants the directory holding extension.yaml and the built assembly.
foreach ($required in 'extension.yaml', 'LibraryEntryDuplicator.dll') {
    if (-not (Test-Path (Join-Path $buildOutput $required))) {
        throw "Expected '$required' in '$buildOutput'."
    }
}

if (-not (Test-Path $OutputDir)) {
    New-Item -ItemType Directory -Path $OutputDir | Out-Null
}

Write-Host 'Packing .pext...' -ForegroundColor Cyan
& $ToolboxPath pack $buildOutput $OutputDir
if ($LASTEXITCODE -ne 0) { throw 'Toolbox pack failed.' }

# Toolbox names the package after the manifest Id, which is deliberately still the add-on's
# original name so existing installs update in place rather than being orphaned. Nothing on
# the install path parses the filename, so rename it to something users will recognise.
$manifest = Get-Content (Join-Path $buildOutput 'extension.yaml')
$version = ($manifest | Select-String '^Version:\s*(.+)$').Matches.Groups[1].Value.Trim()
$friendly = "LibraryEntryDuplicator_$($version -replace '\.', '_').pext"

Get-ChildItem $OutputDir -Filter *.pext | ForEach-Object {
    $target = Join-Path $OutputDir $friendly
    if ($_.FullName -ne $target) {
        Move-Item -Path $_.FullName -Destination $target -Force
    }

    # Ship a .zip copy too. A .pext is just a zip, but browsers routinely block or mangle the
    # unrecognised extension, and a blocked download looks like a broken release.
    $zip = [IO.Path]::ChangeExtension($target, 'zip')
    Copy-Item -Path $target -Destination $zip -Force

    Write-Host "Packed: $target" -ForegroundColor Green
    Write-Host "Packed: $zip" -ForegroundColor Green
    Write-Host ("SHA256: " + (Get-FileHash $target -Algorithm SHA256).Hash) -ForegroundColor Cyan
}
