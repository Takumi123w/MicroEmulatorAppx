#!/usr/bin/env bash
# Decompiles uwp-template/Runtime/rt.jar to Java source files using CFR.
# Usage:
#   tools/decompile-rt.sh [input_rt.jar] [output_dir] [cfr.jar]
# Defaults:
#   input_rt.jar = uwp-template/Runtime/rt.jar
#   output_dir   = uwp-template/Runtime/decompiled
#   cfr.jar      = $CFR_JAR or /home/takurukagami/j2me-deobf/cfr-0.152.jar
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/.." && pwd)
RT_JAR=${1:-"$ROOT/uwp-template/Runtime/rt.jar"}
OUT_DIR=${2:-"$ROOT/uwp-template/Runtime/decompiled"}
CFR_JAR=${3:-"${CFR_JAR:-/home/takurukagami/j2me-deobf/cfr-0.152.jar}"}

if ! command -v java >/dev/null 2>&1; then
  echo "Error: java not found in PATH" >&2
  exit 1
fi
if [ ! -f "$RT_JAR" ]; then
  echo "Error: rt.jar not found: $RT_JAR" >&2
  exit 1
fi
if [ ! -f "$CFR_JAR" ]; then
  echo "Error: CFR decompiler jar not found: $CFR_JAR" >&2
  echo "Set CFR_JAR=/path/to/cfr.jar or pass it as the 3rd argument." >&2
  exit 1
fi

rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR"

echo "Decompiling: $RT_JAR"
echo "Using CFR:   $CFR_JAR"
echo "Output dir:  $OUT_DIR"
java -jar "$CFR_JAR" "$RT_JAR" --outputdir "$OUT_DIR" --silent true

echo ""
echo "Decompiled files:"
find "$OUT_DIR" -name '*.java' | sort | xargs wc -l

SRC_DIR="$ROOT/uwp-template/Runtime/src"
if [ -d "$SRC_DIR" ]; then
  echo ""
  if diff -q <(cd "$OUT_DIR" && find . -name '*.java' | sort) <(cd "$SRC_DIR" && find . -name '*.java' | sort) >/dev/null; then
    echo "Verified: decompiled file list matches uwp-template/Runtime/src 1-to-1."
  else
    echo "Note: decompiled file list differs from uwp-template/Runtime/src:"
    diff <(cd "$OUT_DIR" && find . -name '*.java' | sort) <(cd "$SRC_DIR" && find . -name '*.java' | sort) || true
  fi
fi
