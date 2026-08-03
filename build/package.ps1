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

Get-ChildItem $OutputDir -Filter *.pext | ForEach-Object {
    Write-Host "Packed: $($_.FullName)" -ForegroundColor Green
}
