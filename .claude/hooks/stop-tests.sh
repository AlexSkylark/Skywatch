#!/usr/bin/env bash
# Claude Code Stop hook: before the AI ends its turn, run the Core unit tests if Core or test
# files have uncommitted changes. If the tests fail, exit 2 so the AI keeps working and fixes them.
#
# Skips quickly when nothing relevant changed, and remembers the last passing state so an
# unchanged working tree is not re-tested on every turn.

cd "${CLAUDE_PROJECT_DIR:-$(git rev-parse --show-toplevel 2>/dev/null || pwd)}" || exit 0
git rev-parse --git-dir >/dev/null 2>&1 || exit 0

paths="src/Skywatch.Core tests Directory.Build.props"

# Nothing changed in Core/tests -> nothing to check.
if [ -z "$(git status --porcelain -- $paths 2>/dev/null)" ]; then
  exit 0
fi

if ! command -v dotnet >/dev/null 2>&1; then
  echo "stop hook: dotnet not found on PATH; skipping tests." >&2
  exit 0
fi

# Fingerprint of the current Core/test changes (tracked diff + untracked file contents).
fingerprint="$(
  {
    git diff HEAD -- $paths
    git ls-files -o --exclude-standard -- $paths | while IFS= read -r f; do
      printf '%s\n' "$f"; cat -- "$f" 2>/dev/null
    done
  } | git hash-object --stdin
)"
stamp="$(git rev-parse --git-dir)/skywatch-last-green-tests"

if [ -f "$stamp" ] && [ "$(cat "$stamp")" = "$fingerprint" ]; then
  exit 0
fi

out="$(dotnet test tests/Skywatch.Core.Tests -nologo -v q 2>&1)"
status=$?

if [ $status -ne 0 ]; then
  {
    echo "Core unit tests are failing. Fix them (or the code) before finishing."
    printf '%s\n' "$out" | grep -E 'error |Failed |Assert|Expected|Actual|Total tests|Failed!' | head -n 60
  } >&2
  exit 2
fi

printf '%s' "$fingerprint" > "$stamp"
exit 0
