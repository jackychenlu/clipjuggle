#!/usr/bin/env bash
# Downloads the parts of Unity's C# reference source that check-unity-api.mjs reads, for each checked version.
# Usage: Tools~/fetch-unity-reference.sh <empty folder>
set -euo pipefail
out="${1:?give a folder to fill}"
versions=(2021.3.58f1 2022.3.76f1 6000.0.87f1 6000.3.31f1 6000.7.1f1 7000.0.0b2)
paths=(Runtime/Export Modules/Animation/ScriptBindings Modules/Animation/Managed Modules/Director Modules/Scripting)
mkdir -p "$out"
repo="$out/.repo"
git clone --quiet --filter=blob:none --no-checkout https://github.com/Unity-Technologies/UnityCsReference.git "$repo"
for v in "${versions[@]}"; do
  git -C "$repo" fetch --quiet --depth 1 --filter=blob:none origin tag "$v"
  mkdir -p "$out/$v"
  for p in "${paths[@]}"; do
    if git -C "$repo" cat-file -e "$v:$p" 2>/dev/null; then git -C "$repo" archive "$v" "$p" | tar -x -C "$out/$v"; fi
  done
  echo "$v done"
done
rm -rf "$repo"
