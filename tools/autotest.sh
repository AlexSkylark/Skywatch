#!/usr/bin/env bash
# Run one automated in-game scenario: build, install the test driver, start KSP, wait for it to quit,
# and collect the screenshots and logs.
#   bash tools/autotest.sh <scenario> [--release]
#     smoke    load a copy of a save and take a screenshot
#     archive  the R&D science archive follows discovery
#     building the KSC Observatory building and buying levels
#     rbconflict  Skywatch stays off with a stub assembly named ResearchBodies (installed only for the run)
#     survey   v0.1 slice 1 in the stock install
#     observe  v0.1 slice 2 (observe and study) in the stock install
#     sky      v0.1 slice 3 (sky sectors, faint companions, history) in the stock install
#     flight   completion in flight and targeting from a vessel on the launch pad
#     layout   Observatory window at several UI scales, listing texts that do not fit on one line
#     contracts  v0.1 contract filter in the stock install
#     contracts-manual  leaves the save autotest-manual-contracts ready for the manual contract checks
#     window-manual  prepares the save autotest-manual-window and leaves the game open for manual checks
#     checklist  mechanical steps of docs/test-checklist.md, on copies of the skywatch-* dev saves
#     archive-clicks  the science archive used with the real mouse (takes it over; do not touch it)
#     clicks   real mouse clicks (Debug; takes over the mouse, do not touch it while it runs)
#     cc       Contract Configurator offers (install: KSP_CC_ROOT, default <KSP_ROOT>-CC)
#     gaps     survey over capacity, older data, mod contracts, vessels and asteroids at hidden bodies
#     nofilter filterContracts = false (temporary patch)
#     renamed  a planet pack that renames and hides bodies (temporary patch on the planet pack install)
#     planets  discovery with a planet pack (install: KSP_PLANETS_ROOT, default <KSP_ROOT>-Planets)
#     balance  measures the stock system against the balancing targets (Debug; CSVs in .autotest/balance)
#     balance-planets  the same report for the planet pack install, without targets
#   --release runs the scenario against the Release build, then puts the Debug build back.
# Env: KSP_ROOT (dev install), AUTOTEST_SOURCE_SAVE (save copied for the scenario, default skywatch-career-early),
#      AUTOTEST_TIMEOUT (seconds, default 960).
# Only saves named autotest-* are created or overwritten. Refuses to run while KSP is already open.

set -u
cd "$(dirname "$0")/.."
REPO="$(pwd)"

SCENARIO="${1:?usage: bash tools/autotest.sh <scenario> [--release]}"
CONFIG=Debug
[ "${2:-}" = "--release" ] && CONFIG=Release
TIMEOUT="${AUTOTEST_TIMEOUT:-960}"
# The game stays open for a person: no timeout, the script ends when they quit.
[ "$SCENARIO" = "window-manual" ] && TIMEOUT=86400
SOURCE_SAVE="${AUTOTEST_SOURCE_SAVE:-skywatch-career-early}"

[ -n "${KSP_ROOT:-}" ] || { echo "KSP_ROOT is not set." >&2; exit 1; }
if command -v cygpath >/dev/null 2>&1; then ROOT="$(cygpath -u "$KSP_ROOT")"; else ROOT="$KSP_ROOT"; fi
if [ "$SCENARIO" = "planets" ] || [ "$SCENARIO" = "renamed" ] || [ "$SCENARIO" = "balance-planets" ]; then
  ROOT="${KSP_PLANETS_ROOT:-${ROOT%/}-Planets}"
fi
if [ "$SCENARIO" = "cc" ]; then ROOT="${KSP_CC_ROOT:-${ROOT%/}-CC}"; fi
[ -f "$ROOT/KSP_x64.exe" ] || { echo "KSP_x64.exe not found in $ROOT" >&2; exit 1; }

ksp_running() { tasklist 2>/dev/null | grep -qi '^KSP_x64\.exe'; }
if ksp_running; then
  echo "KSP is already running. Close it first; nothing was changed." >&2
  exit 1
fi

echo "== Building"
if [ "$CONFIG" = "Release" ]; then
  trap 'echo "== Restoring the Debug build"; dotnet build Skywatch.sln -v quiet -nologo' EXIT
fi
dotnet build Skywatch.sln -c "$CONFIG" -v quiet -nologo || exit 1
dotnet build src/Skywatch.TestDriver -c "$CONFIG" -v quiet -nologo || exit 1
DRIVER="$(find "src/Skywatch.TestDriver/bin/$CONFIG" -name SkywatchTestDriver.dll | head -n 1)"
[ -n "$DRIVER" ] || { echo "Test driver DLL not found." >&2; exit 1; }

echo "== Installing the test driver and the save"
mkdir -p "$ROOT/GameData/SkywatchTestDriver"
cp "$DRIVER" "$ROOT/GameData/SkywatchTestDriver/"
# The ResearchBodies stand-in must never stay installed: it turns Skywatch off.
STUB="$ROOT/GameData/SkywatchTestDriver/ResearchBodies.dll"
rm -f "$STUB"
if [ "$SCENARIO" = "rbconflict" ]; then
  dotnet build tools/rbstub -c Release -v quiet -nologo || exit 1
  # One EXIT trap per script: keep the Debug build restore of a Release run.
  if [ "$CONFIG" = "Release" ]; then
    trap 'rm -f "$STUB"; echo "== Restoring the Debug build"; dotnet build Skywatch.sln -v quiet -nologo' EXIT
  else
    trap 'rm -f "$STUB"' EXIT
  fi
  cp tools/rbstub/bin/Release/net472/ResearchBodies.dll "$STUB" || exit 1
fi
# Temporary ModuleManager patches of one scenario: never left behind for the next run or for playing.
rm -f "$ROOT/GameData/SkywatchTestDriver/"*.cfg
if [ -f "tools/autotest.d/$SCENARIO.cfg" ]; then
  cp "tools/autotest.d/$SCENARIO.cfg" "$ROOT/GameData/SkywatchTestDriver/"
fi

rm -rf "$ROOT/saves/autotest-$SCENARIO" "$ROOT/saves/autotest-$SCENARIO"-*
if [ "$SCENARIO" = "smoke" ]; then
  SOURCE="$ROOT/saves/$SOURCE_SAVE"
  [ -f "$SOURCE/persistent.sfs" ] || { echo "Source save not found: $SOURCE" >&2; exit 1; }
  mkdir -p "$ROOT/saves/autotest-smoke"
  cp "$SOURCE/persistent.sfs" "$ROOT/saves/autotest-smoke/persistent.sfs"
fi

if [ "$SCENARIO" = "rbconflict" ]; then
  SOURCE="$ROOT/saves/$SOURCE_SAVE"
  [ -f "$SOURCE/persistent.sfs" ] || { echo "Source save not found: $SOURCE" >&2; exit 1; }
  mkdir -p "$ROOT/saves/autotest-rbconflict"
  cp "$SOURCE/persistent.sfs" "$ROOT/saves/autotest-rbconflict/persistent.sfs"
fi

if [ "$SCENARIO" = "checklist" ]; then
  for pair in career-early:early sandbox:sandbox; do
    SOURCE="$ROOT/saves/skywatch-${pair%:*}"
    [ -f "$SOURCE/persistent.sfs" ] || { echo "Source save not found: $SOURCE" >&2; exit 1; }
    mkdir -p "$ROOT/saves/autotest-checklist-${pair#*:}"
    cp "$SOURCE/persistent.sfs" "$ROOT/saves/autotest-checklist-${pair#*:}/persistent.sfs"
  done
fi

OUT="$REPO/.autotest/$SCENARIO"
[ "$CONFIG" = "Release" ] && OUT="$OUT-release"
rm -rf "$OUT"
mkdir -p "$OUT"
if command -v cygpath >/dev/null 2>&1; then OUT_NATIVE="$(cygpath -w "$OUT")"; else OUT_NATIVE="$OUT"; fi

echo "== Starting KSP ($SCENARIO, timeout ${TIMEOUT}s)"
START=$(date +%s)
( cd "$ROOT" && exec ./KSP_x64.exe "-skywatch-autotest=$SCENARIO" "-skywatch-out=$OUT_NATIVE" ) &
PID=$!

while kill -0 "$PID" 2>/dev/null; do
  if [ $(( $(date +%s) - START )) -ge "$TIMEOUT" ]; then
    echo "Timeout: stopping the game started by this script."
    kill "$PID" 2>/dev/null
    break
  fi
  sleep 5
done
wait "$PID" 2>/dev/null

echo "== Finished after $(( $(date +%s) - START ))s"
rm -f "$ROOT/GameData/SkywatchTestDriver/"*.cfg
cp "$ROOT/KSP.log" "$OUT/KSP.log" 2>/dev/null

echo "== Result"
cat "$OUT/result.txt" 2>/dev/null || echo "FAIL: no result.txt (the driver did not finish)"
echo "== Self-tests"
grep -E "SELFTEST" "$OUT/KSP.log" 2>/dev/null | sed "s/.*SELFTEST. //" | sort | uniq -c
echo "== Files"
ls "$OUT"

# Failed self-tests, Skywatch errors and exceptions fail the run even when every driver check passed.
PLAYERLOG="$(cygpath -u "$USERPROFILE")/AppData/LocalLow/Squad/Kerbal Space Program/Player.log"
cp "$PLAYERLOG" "$OUT/Player.log" 2>/dev/null
echo "== Problems"
PROBLEMS="$( { grep -E "\[SELFTEST\] FAIL|\[(ERR|EXC|WRN) [^]]*\] \[Skywatch\]|\[Skywatch\].*Exception" "$OUT/KSP.log"
               grep -A15 -E "Exception(:|$)" "$OUT/Player.log" | grep -E "^ *(at )?Skywatch[.]"; } 2>/dev/null )"
# The checklist scenario hides a targeted body on purpose; that one warning is expected there.
if [ "$SCENARIO" = "checklist" ]; then
  PROBLEMS="$(echo "$PROBLEMS" | grep -v -F '[Skywatch] Target cleared: Duna is not characterized')"
fi
# The archive scenario makes both archive patches throw once.
if [ "$SCENARIO" = "archive" ]; then
  PROBLEMS="$(echo "$PROBLEMS" | grep -v -F -e 'Archive failure forced for testing' -e 'Skywatch.Archive.ArchiveFilter.' -e 'Skywatch.Patches.Archive' -e 'Skywatch.Log:Exception' -e 'Skywatch.Patches.PatchRegistry:ReportError')"
fi
# The building scenario forces one building failure.
if [ "$SCENARIO" = "building" ]; then
  PROBLEMS="$(echo "$PROBLEMS" | grep -v -F '[Skywatch] Observatory building: not available: failure forced for testing')"
fi
# Skywatch says it is off; any patch it installed anyway is a problem.
if [ "$SCENARIO" = "rbconflict" ]; then
  PROBLEMS="$(echo "$PROBLEMS" | grep -v -F '[Skywatch] ResearchBodies is installed: Skywatch is disabled.')"
  PROBLEMS="$PROBLEMS$(grep -F '[Skywatch] Patched ' "$OUT/KSP.log")"
  rm -f "$STUB"
fi
if [ "$CONFIG" = "Release" ]; then
  DEBUG_LINES="$(grep -E "\[Skywatch\] \[(DEV|DBG|SELFTEST)\]" "$OUT/KSP.log" | head -5)"
  if [ -n "$DEBUG_LINES" ]; then
    PROBLEMS="$PROBLEMS
Debug output in a Release run:
$DEBUG_LINES"
  fi
fi
[ -n "$PROBLEMS" ] && echo "$PROBLEMS" || echo "none"
grep -q '^PASS' "$OUT/result.txt" 2>/dev/null && [ -z "$PROBLEMS" ]
