#!/usr/bin/env bash
# Summarise the last KSP session for debugging.
#   bash tools/lastlog.sh          -> Skywatch lines, KSP errors, and exception traces that involve Skywatch
#   bash tools/lastlog.sh --full   -> same, but every exception trace in Player.log
# Env: KSP_ROOT (dev install), LASTLOG_LINES (max lines per section, default 200)

set -u
FULL=0
[ "${1:-}" = "--full" ] && FULL=1
MAX="${LASTLOG_LINES:-200}"

to_unix() { if command -v cygpath >/dev/null 2>&1; then cygpath -u "$1"; else printf '%s' "$1"; fi; }

if [ -z "${KSP_ROOT:-}" ]; then
  echo "KSP_ROOT is not set (expected D:\\KSP\\KSP-Dev)." >&2
  exit 1
fi
ROOT="$(to_unix "$KSP_ROOT")"
KSPLOG="$ROOT/KSP.log"

if [ -n "${USERPROFILE:-}" ]; then
  PLAYERLOG="$(to_unix "$USERPROFILE")/AppData/LocalLow/Squad/Kerbal Space Program/Player.log"
else
  PLAYERLOG="$HOME/.config/unity3d/Squad/Kerbal Space Program/Player.log"
fi

describe() {
  if [ -f "$1" ]; then
    echo "$1 (modified $(date -r "$1" '+%Y-%m-%d %H:%M:%S'), $(wc -l < "$1") lines)"
  else
    echo "$1 (NOT FOUND)"
  fi
}

echo "== Files"
describe "$KSPLOG"
describe "$PLAYERLOG"
echo

if [ -f "$KSPLOG" ]; then
  echo "== KSP.log: [Skywatch] lines + KSP errors/exceptions (last $MAX)"
  grep -n -E '\[Skywatch\]|\[EXC |\[ERR ' "$KSPLOG" | tail -n "$MAX"
  echo
  echo "== Counts"
  echo "Skywatch lines: $(grep -c '\[Skywatch\]' "$KSPLOG")"
  echo "Skywatch warnings: $(grep -c '\[WRN .*\[Skywatch\]' "$KSPLOG")"
  echo "Skywatch errors: $(grep -c '\[ERR .*\[Skywatch\]' "$KSPLOG")"
  echo "All exceptions: $(grep -c '\[EXC ' "$KSPLOG")"
  echo
  echo "== Self-tests ([SELFTEST], Debug builds only)"
  pass="$(grep -c '\[Skywatch\] \[SELFTEST\] PASS' "$KSPLOG")"
  fail="$(grep -c '\[Skywatch\] \[SELFTEST\] FAIL' "$KSPLOG")"
  echo "PASS: $pass   FAIL: $fail"
  grep -o '\[SELFTEST\] FAIL .*' "$KSPLOG" | tail -n "$MAX"
  if [ "$pass" -gt 0 ]; then
    echo "Checks that passed:"
    grep -o '\[SELFTEST\] PASS [^ ]*' "$KSPLOG" | sed 's/.*PASS /  /' | sort | uniq -c
  fi
  echo
fi

if [ -f "$PLAYERLOG" ]; then
  if [ $FULL -eq 1 ]; then
    echo "== Player.log: ALL exception traces (last $MAX lines)"
  else
    echo "== Player.log: exception traces that mention Skywatch (last $MAX lines; use --full for all)"
  fi
  awk -v full="$FULL" '
    function flush() { if (n > 0 && (full == 1 || hit)) { for (i = 1; i <= n; i++) print buf[i]; print "--" } n = 0; hit = 0 }
    /Exception/ && !/^[[:space:]]+at / { flush(); inblock = 1 }
    inblock {
      buf[++n] = FNR ": " $0
      if ($0 ~ /Skywatch/) hit = 1
      if (n >= 25 || $0 ~ /^[[:space:]]*$/) { flush(); inblock = 0 }
    }
    END { flush() }
  ' "$PLAYERLOG" | tail -n "$MAX"
fi
