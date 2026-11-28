# Builds the migration bundle of the Studio database: one executable that applies the migrations not yet applied.
#
#   deploy/db/build-migration-bundle.ps1 [-Runtime linux-x64] [-Output artifacts/efbundle.exe]
#
#   Runtime  default: the runtime of this machine
#   Output   default: artifacts/efbundle in the repository, with .exe for a Windows runtime; a relative path is
#            relative to the repository root
#
# The bundle is self-contained: the machine that runs it needs no .NET runtime. Run it as rules_migrator, between two
# runs of deploy/db/roles.sql:
#
#   artifacts/efbundle.exe --connection "Host=...;Database=...;Username=rules_migrator;Password=..."
param(
    [string] $Runtime,
    [string] $Output
)

$ErrorActionPreference = 'Stop'

if (-not $Output) {
    $windows = if ($Runtime) { $Runtime -like 'win*' } else { $env:OS -eq 'Windows_NT' }
    $Output = if ($windows) { 'artifacts/efbundle.exe' } else { 'artifacts/efbundle' }
}

$bundle = @(
    'ef', 'migrations', 'bundle',
    '--project', 'src/RuleStudio.Infrastructure',
    '--configuration', 'Release',
    '--self-contained',
    '--output', $Output,
    '--force'
)
if ($Runtime) {
    $bundle += '--target-runtime', $Runtime
}

Push-Location (Join-Path $PSScriptRoot '../..')
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

    # dotnet ef needs a restored project: on a clean checkout nothing has restored it yet.
    dotnet restore src/RuleStudio.Infrastructure/RuleStudio.Infrastructure.csproj
    if ($LASTEXITCODE -ne 0) { throw 'dotnet restore failed.' }

    dotnet @bundle
    if ($LASTEXITCODE -ne 0) { throw 'The migration bundle was not built.' }
}
finally {
    Pop-Location
}
