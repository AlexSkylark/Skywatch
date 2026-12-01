#!/usr/bin/env bash
# Build Skywatch in Release (without copying to GameData) and verify that no Debug-only code shipped:
# the "[SELFTEST]" string and the self-test/dev-window types must be absent from the Release DLL.
#   bash tools/check-release.sh
set -u
cd "$(dirname "$0")/.."

echo "== Building Release"
if ! dotnet build src/Skywatch/Skywatch.csproj -c Release -p:KSPBT_CopyDLLsToPluginFolder=false -v quiet -nologo; then
  echo "FAIL: Release build failed" >&2
  exit 1
fi

DLL="$(find src/Skywatch/bin/Release -name Skywatch.dll | head -n 1)"
if [ -z "$DLL" ]; then
  echo "FAIL: Release Skywatch.dll not found under src/Skywatch/bin/Release" >&2
  exit 1
fi
echo "DLL: $DLL"

# String literals are stored as UTF-16; dropping NUL bytes makes them greppable as ASCII.
TEXT="$(tr -d '\000' < "$DLL")"
status=0
for needle in '[SELFTEST]' 'SelfTestRunner' 'SelfTestResult' 'DevWindow' 'PresentationObserver' 'PresentationCheck' 'BalanceSimulator'; do
  if printf '%s' "$TEXT" | grep -a -q -F "$needle"; then
    echo "FAIL: '$needle' found in Release DLL"
    status=1
  else
    echo "ok: '$needle' absent"
  fi
done
exit $status
