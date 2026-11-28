#!/usr/bin/env sh
# Builds the migration bundle of the Studio database: one executable that applies the migrations not yet applied.
#
#   deploy/db/build-migration-bundle.sh [runtime] [output]
#
#   runtime  for example linux-x64; default: the runtime of this machine
#   output   default: artifacts/efbundle in the repository; a relative path is relative to the repository root
#
# The bundle is self-contained: the machine that runs it needs no .NET runtime. Run it as rules_migrator, between two
# runs of deploy/db/roles.sql:
#
#   artifacts/efbundle --connection "Host=...;Database=...;Username=rules_migrator;Password=..."
set -eu

cd "$(dirname "$0")/../.."
runtime="${1:-}"
output="${2:-artifacts/efbundle}"

dotnet tool restore
# dotnet ef needs a restored project: on a clean checkout nothing has restored it yet.
dotnet restore src/RuleStudio.Infrastructure/RuleStudio.Infrastructure.csproj
dotnet ef migrations bundle \
    --project src/RuleStudio.Infrastructure \
    --configuration Release \
    --self-contained \
    ${runtime:+--target-runtime "$runtime"} \
    --output "$output" \
    --force
