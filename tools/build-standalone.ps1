<#
.SYNOPSIS
    Builds a stand-alone Windows folder for Chess Diagram Reader.

.DESCRIPTION
    Produces a folder that runs on a clean Windows 10/11 machine: .NET and the Windows
    App SDK are bundled, so nothing has to be installed on the target computer. The
    recognition model is not part of the source tree, so pass -ModelPath to have it
    copied into the Models folder next to the executable.

.EXAMPLE
    .\tools\build-standalone.ps1 -ModelPath "$env:LOCALAPPDATA\ChessReader\Models\model.pt"
#>
[CmdletBinding()]
param(
    # Where the finished folder is written.
    [string] $Output = "$PSScriptRoot\..\dist\ChessDiagramReader",

    # win-x64 is the only runtime the recognition model can run on.
    [ValidateSet('win-x64', 'win-x86', 'win-arm64')]
    [string] $Runtime = 'win-x64',

    # Optional path to the Fenify *.pt model; copied into <Output>\Models.
    [string] $ModelPath,

    # Precompiles to native code: slower build, faster start-up.
    [switch] $ReadyToRun
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot '..\ChessReader.csproj' | Resolve-Path
$platform = switch ($Runtime) {
    'win-x64' { 'x64' }
    'win-x86' { 'x86' }
    'win-arm64' { 'ARM64' }
}

if (Test-Path $Output) {
    Write-Host "Cleaning $Output"
    Remove-Item $Output -Recurse -Force
}

Write-Host "Publishing $Runtime to $Output"

dotnet publish $project `
    -c Release `
    -r $Runtime `
    -p:Platform=$platform `
    --self-contained true `
    -p:WindowsPackageType=None `
    -p:WindowsAppSDKSelfContained=true `
    -p:PublishReadyToRun=$($ReadyToRun.IsPresent) `
    -o $Output

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

if ($ModelPath) {
    if (-not (Test-Path $ModelPath)) {
        throw "Model file not found: $ModelPath"
    }

    $models = Join-Path $Output 'Models'
    New-Item -ItemType Directory -Force -Path $models | Out-Null
    Copy-Item $ModelPath $models -Force
    Write-Host "Copied model to $models"
}
else {
    Write-Warning 'No -ModelPath given. Put a Fenify *.pt file in the Models folder before shipping.'
}

$sizeMb = (Get-ChildItem $Output -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1MB
Write-Host ('Done: {0} ({1:N0} MB)' -f $Output, $sizeMb)
