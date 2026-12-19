#!/usr/bin/env bash
set -euo pipefail
project="$(cd "$(dirname "$0")/../unity" && pwd)"
editor="${UNITY_EDITOR:-}"
if [[ -z "$editor" || ! -x "$editor" ]]; then
  echo 'Set UNITY_EDITOR to the installed, activated Unity 6000.3.30f1 executable.' >&2
  exit 1
fi
target="${1:-Windows}"
case "$target" in Windows|Linux) ;; *) echo 'Usage: build.sh [Windows|Linux]' >&2; exit 1 ;; esac
mkdir -p "$project/Logs"
"$editor" -batchmode -quit -projectPath "$project" -executeMethod "Watchers.Editor.ProjectSetup.Build$target" -logFile "$project/Logs/$target-build.log"
echo "Build output: $project/Builds/$target"
