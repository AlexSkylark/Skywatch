#!/usr/bin/env bash
# Build the release package: dist/Skywatch-<version>.zip.
#   bash tools/build-release.sh
# Runs tools/check-release.sh (Release build with no Debug-only code), then packs GameData/Skywatch with the Release DLL,
# the license and the font licenses; no PDB, no test driver. The dev install's Debug DLL in GameData is not touched.
set -eu
cd "$(dirname "$0")/.."

bash tools/check-release.sh

VERSION="$(sed -n 's#.*<Version>\(.*\)</Version>.*#\1#p' src/Skywatch/Skywatch.csproj | head -n 1)"
DLL="$(find src/Skywatch/bin/Release -name Skywatch.dll | head -n 1)"
OUT="dist/Skywatch-$VERSION.zip"
mkdir -p dist
rm -f "$OUT"

python - "$DLL" "$OUT" <<'PY'
import os, sys, zipfile
dll, out = sys.argv[1], sys.argv[2]
root = os.path.join("GameData", "Skywatch")
skip = {"Plugins"}  # the plugin comes from the Release build
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for folder, dirs, files in os.walk(root):
        dirs[:] = [d for d in dirs if os.path.relpath(os.path.join(folder, d), root) not in skip]
        for name in files:
            if name == ".gitkeep": continue
            path = os.path.join(folder, name)
            z.write(path, path.replace(os.sep, "/"))
    z.write(dll, "GameData/Skywatch/Plugins/Skywatch.dll")
    z.write("LICENSE", "GameData/Skywatch/LICENSE")
    z.write("README.md", "README.md")
    z.write("CHANGELOG.md", "CHANGELOG.md")
PY

echo "== $OUT"
python -c "import zipfile,sys; [print(n) for n in zipfile.ZipFile(sys.argv[1]).namelist() if not n.startswith('GameData/Skywatch/Fonts/skywatch-fonts') ]" "$OUT" | head -50
