#!/usr/bin/env bash
# Rebuild GameData/Skywatch/KSPedia/skywatch.ksp from tools/kspedia (needs the Unity editor KSP was made with).
set -e
cd "$(dirname "$0")/kspedia"
UNITY="${UNITY_EDITOR:-/c/Program Files/Unity/Hub/Editor/2019.4.18f1/Editor/Unity.exe}"
[ -x "$UNITY" ] || { echo "Unity 2019.4.18f1 not found; set UNITY_EDITOR." >&2; exit 1; }
"$UNITY" -batchmode -nographics -quit -projectPath "$(pwd -W 2>/dev/null || pwd)" -buildTarget Win64 \
  -executeMethod BuildKspedia.Build -logFile build.log || { tail -40 build.log >&2; exit 1; }
ls -l ../../GameData/Skywatch/KSPedia
