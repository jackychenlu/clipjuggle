#!/usr/bin/env bash
# Runs every check that works without Unity. Needs the .NET 8 SDK and Node 20 or later.
# Pass a folder made by fetch-unity-reference.sh to also check the Unity API names.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
dotnet test "DotNetTests~/CoreTests"
dotnet test "DotNetTests~/AdapterTests"
dotnet build "DotNetTests~/Samples"
dotnet build "DotNetTests~/NetStandard"
node "Tools~/make-meta.mjs" --check
if [ "${1:-}" != "" ]; then node "Tools~/check-unity-api.mjs" "$1"; else echo "Unity API check skipped: pass a reference folder to run it."; fi
