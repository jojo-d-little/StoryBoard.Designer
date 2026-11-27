<#
.SYNOPSIS
Re-saves and re-exports Designer projects through the Designer's own load -> save -> clean
export path (JsonExportService), without opening WPF.

.DESCRIPTION
Movable Feature Consistency M7. For each *.sbe.json project the runner loads the project the
way the Designer opens it, saves it, and writes the clean runtime export, then reports the files
that changed, load diagnostics (for example legacy Movable values migrated) and export errors.
Project JSON is never edited by hand.

User-level environment variables (for example %STORYBOARD_ASSET_SOURCE_ROOT%) are loaded the
same way the Designer loads them at startup. A project that references an undefined variable
fails with a clear message before anything is written.

.PARAMETER ProjectPath
One or more *.sbe.json project files.

.PARAMETER WhatIf
Load, save and export inside an isolated temporary copy and report what would change. Nothing in
the real project or its runtime export folder is written.

.PARAMETER ContinueOnError
Keep going after a failed project. By default the run stops at the first failure.

.PARAMETER ReportPath
Optional path for a JSON report with one entry per project.

.EXAMPLE
tools\Resave-Projects.ps1 StoryboardDesigner.App\StarterProjects\MinimalStarter\MinimalStarter.sbe.json -WhatIf
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0, ValueFromRemainingArguments = $true)]
    [string[]] $ProjectPath,

    [switch] $WhatIf,

    [switch] $ContinueOnError,

    [string] $ReportPath
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$runnerProject = Join-Path $PSScriptRoot 'ProjectResave\ProjectResave.csproj'

$resolvedPaths = foreach ($path in $ProjectPath) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Project file does not exist: $path"
    }
    (Resolve-Path -LiteralPath $path).Path
}

Write-Host 'Building the project re-save runner...'
& dotnet build $runnerProject -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) {
    throw "Building the re-save runner failed with exit code $LASTEXITCODE."
}

$runnerArgs = @()
if ($WhatIf) { $runnerArgs += '--what-if' }
if ($ContinueOnError) { $runnerArgs += '--continue-on-error' }
if ($ReportPath) { $runnerArgs += @('--report', $ReportPath) }
$runnerArgs += $resolvedPaths

& dotnet run --project $runnerProject -c Release --no-build -- @runnerArgs
$exitCode = $LASTEXITCODE
if ($exitCode -ne 0) {
    throw "Project re-save reported failures (exit code $exitCode)."
}
