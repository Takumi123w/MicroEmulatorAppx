#!/usr/bin/env bash
# Compiles the CLDC runtime written in Java (uwp-template/Runtime/src) into rt.jar.
# rt.jar is only a build-time source of truth: tools/aot-runtime.py generates the in-memory
# C# class/method tables that the app compiles in, so no jar is embedded or opened at runtime.
# Usage: tools/build-runtime.sh [output.jar]   (default: uwp-template/Runtime/rt.jar)
set -euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT=${1:-$ROOT/uwp-template/Runtime/rt.jar}
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
mkdir -p "$TMP/classes" "$(dirname "$OUT")"
javac --release 8 -nowarn -d "$TMP/classes" $(find "$ROOT/uwp-template/Runtime/src" -name '*.java')
python3 - "$TMP/classes" "$OUT" <<'PY'
import os, sys, zipfile
src, out = sys.argv[1], sys.argv[2]
files = []
for dirpath, _, names in os.walk(src):
    for n in names:
        if n.endswith('.class'):
            full = os.path.join(dirpath, n)
            files.append((os.path.relpath(full, src).replace(os.sep, '/'), full))
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED) as z:
    for arc, full in sorted(files):
        info = zipfile.ZipInfo(arc, date_time=(2020, 1, 1, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        with open(full, 'rb') as f:
            z.writestr(info, f.read())
print("wrote", out, len(files), "classes")
PY
if [ "$OUT" = "$ROOT/uwp-template/Runtime/rt.jar" ]; then
  python3 "$ROOT/tools/aot-runtime.py" "$OUT" "$ROOT/uwp-template/Interp/SystemClassesAot.g.cs"
fi
