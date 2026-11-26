#!/usr/bin/env bash
# Claude Code PostToolUse hook: after the AI edits C#/MSBuild files, build the solution.
# On failure it exits 2, which sends the compiler errors back to the AI so it fixes them
# immediately instead of piling up broken edits.
#
# DLLs are NOT copied to GameData here (KSP may be running and locking them).

input="$(cat)"
file="$(printf '%s' "$input" | sed -n 's/.*"file_path"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -n 1 | sed 's/\\\\/\\/g')"

case "$file" in
  *.cs|*.csproj|*.props|*.targets) ;;
  *) exit 0 ;;
esac

cd "${CLAUDE_PROJECT_DIR:-$(git rev-parse --show-toplevel 2>/dev/null || pwd)}" || exit 0

if ! command -v dotnet >/dev/null 2>&1; then
  echo "post-edit hook: dotnet not found on PATH; skipping build." >&2
  exit 0
fi

out="$(dotnet build Skywatch.sln -nologo -v q -clp:ErrorsOnly -p:KSPBT_CopyDLLsToPluginFolder=false 2>&1)"
status=$?

if [ $status -ne 0 ]; then
  {
    echo "Build failed after editing: $file"
    printf '%s\n' "$out" | grep -E ': error |error MSB|error NU' | sed -E 's/ \[[^]]*\.(csproj|sln)\]$//' | sort -u | head -n 40
    echo "Fix these errors before continuing."
  } >&2
  exit 2
fi

exit 0
