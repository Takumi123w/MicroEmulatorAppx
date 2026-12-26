#!/usr/bin/env bash
# Builds the portable part of the C# port and runs all tests. Needs the .NET 8 SDK; javac/JDK
# fixtures are optional (Java-dependent tests are skipped when javac is unavailable).
set -uo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
BUILD="$ROOT/tests/.build"
mkdir -p "$BUILD"
rm -f "$BUILD/rt.jar"

DOTNET_BIN=${DOTNET:-$(command -v dotnet || echo "")}
if [ -z "$DOTNET_BIN" ]; then echo "dotnet SDK not found (set DOTNET=/path/to/dotnet)"; exit 1; fi
DOTNET_ROOT=$(dirname "$(readlink -f "$DOTNET_BIN")")
SDK=$(ls -d "$DOTNET_ROOT"/sdk/*/ | sort -V | tail -1)
CSC="$SDK/Roslyn/bincore/csc.dll"
REF=$(ls -d "$DOTNET_ROOT"/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0 | sort -V | tail -1)
REFS=$(ls "$REF"/*.dll | sed 's/^/-r:/' | tr '\n' ' ')
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > "$BUILD/test.runtimeconfig.json"

fail=0
compile_lib() {
  "$DOTNET_BIN" "$CSC" -nologo -nostdlib -noconfig -nullable:disable -langversion:7.3 \
    -target:library -out:"$BUILD/microemu.dll" $REFS \
    "$ROOT"/uwp-template/Interp/*.cs "$ROOT"/uwp-template/Runtime/cs/*.cs "$ROOT"/uwp-template/Lcdui/*.cs "$ROOT"/uwp-template/Lcdui/Game/*.cs "$ROOT"/uwp-template/Jar/*.cs \
    "$ROOT"/uwp-template/Io/*.cs "$ROOT"/uwp-template/Media/*.cs \
    "$ROOT"/uwp-template/Media/Vorbis/*.cs "$ROOT"/uwp-template/Media/Vorbis/Ogg/*.cs || exit 1
}
compile_test() {
  local file="$1" name
  name=$(basename "$file" .cs)
  "$DOTNET_BIN" "$CSC" -nologo -nostdlib -noconfig -nullable:disable -langversion:7.3 \
    -out:"$BUILD/$name.dll" $REFS -r:"$BUILD/microemu.dll" "$ROOT/tests/$file" || { fail=$((fail+1)); return 1; }
}
run_test() {
  local dir="$1" file="$2" name out
  name=$(basename "$file" .cs)
  compile_test "$file" || return
  out=$(cd "$dir" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/$name.dll" 2>&1)
  echo "--- $name ---"
  echo "$out"
  if echo "$out" | grep -q '^FAIL' || echo "$out" | grep -qi 'Unhandled exception'; then
    echo "FAILED: $name"; fail=$((fail+1))
  fi
}

compile_lib

# Java fixtures (compiled with stub javax.microedition classes, never packed into the jars).
if command -v javac >/dev/null && command -v python3 >/dev/null; then
  JC="$BUILD/java"
  mkdir -p "$JC/classes" "$JC/midp" "$JC/game" "$JC/rms" "$JC/fixtures/interp" "$JC/fixtures/midlet/game" "$JC/fixtures/midlet/rms"
  javac -source 8 -target 8 -nowarn -d "$JC/classes" "$ROOT"/tests/interp/*.java
  javac -source 8 -target 8 -nowarn -d "$JC/midp" $(find "$ROOT/tests/midlet/midp/src" -name "*.java")
  javac -source 8 -target 8 -nowarn -cp "$JC/midp" -d "$JC/game" "$ROOT"/tests/midlet/game/*.java
  python3 - "$JC" <<'PY'
import glob, os, sys, zipfile
b = sys.argv[1]
def jar(path, files, manifest=None):
    with zipfile.ZipFile(path, 'w') as z:
        if manifest: z.writestr('META-INF/MANIFEST.MF', manifest)
        for f in files: z.write(f, os.path.basename(f))
jar(b + '/fixtures/interp/hello.jar', [b + '/classes/Hello.class', b + '/classes/Base.class'])
jar(b + '/fixtures/interp/prog.jar', glob.glob(b + '/classes/Prog*.class'))
jar(b + '/fixtures/interp/library.jar', [b + '/classes/LibraryProg.class'])
jar(b + '/fixtures/interp/unbox.jar', [b + '/classes/Unbox.class'])
jar(b + '/fixtures/interp/dualcore.jar', glob.glob(b + '/classes/DualCoreTest*.class'))
jar(b + '/fixtures/interp/jitbench.jar', [b + '/classes/JitBench.class'])
jar(b + '/fixtures/interp/tier1bench.jar', [b + '/classes/Tier1Bench.class'])
jar(b + '/fixtures/interp/thumb2full.jar', [b + '/classes/Thumb2FullTest.class'])
jar(b + '/fixtures/midlet/game/demo.jar', glob.glob(b + '/game/Demo*.class') + glob.glob(b + '/game/Scene*.class'),
    'Manifest-Version: 1.0\r\nMIDlet-Name: Demo\r\nMIDlet-1: Demo,,Demo\r\nMIDlet-Version: 1.0\r\n')
jar(b + '/fixtures/midlet/game/game.jar', glob.glob(b + '/game/GameDemo*.class'))
jar(b + '/fixtures/midlet/game/widgets.jar', glob.glob(b + '/game/WidgetsVmDemo*.class'))
jar(b + '/fixtures/midlet/rms/rms.jar', [b + '/game/RmsDemo.class'])
jar(b + '/fixtures/midlet/game/items.jar', glob.glob(b + '/game/ItemsDemo*.class'))
jar(b + '/fixtures/midlet/game/starfighter.jar', glob.glob(b + '/game/StarFighter*.class'))
manifest = ('Manifest-Version: 1.0\r\nMIDlet-Name: Sample Game\r\nMIDlet-Vendor: Test Vendor\r\n'
            'MIDlet-Version: 1.2.0\r\nMIDlet-1: Main Game,,com.test.Main\r\n'
            'MIDlet-2: Other,,com.test.Other\r\n')
jar(b + '/fixtures/lcdui-sample.jar', [b + '/classes/Hello.class'], manifest)
PY
  cp "$JC/fixtures/lcdui-sample.jar" "$BUILD/sample.jar"
else
  echo "javac not found: skipping Java fixture tests"
fi

for t in LcduiSmokeTest DemoScreenTest LcduiTextTest JarReaderTest ImageTest GameCanvasTest ShapesTest WidgetsTest ItemsTest M3gTest; do
  run_test "$BUILD" "lcdui/$t.cs"
done
if [ -f "$BUILD/java/fixtures/interp/hello.jar" ]; then
  run_test "$BUILD/java/fixtures/interp" 'interp/ClassParserTest.cs'
  run_test "$BUILD/java/fixtures/interp" 'interp/DiffTest.cs'
  run_test "$BUILD/java/fixtures/interp" 'interp/LibraryTest.cs'
  run_test "$BUILD/java/fixtures/interp" 'interp/UnboxTest.cs'
  if compile_test 'interp/DualCoreTest.cs'; then
    out=$(cd "$BUILD/java/fixtures/interp" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/DualCoreTest.dll" dualcore.jar 2>&1)
    echo "--- DualCoreTest ---"
    echo "$out"
    if echo "$out" | grep -q '^FAIL' || echo "$out" | grep -qi 'Unhandled exception'; then
      echo "FAILED: DualCoreTest"; fail=$((fail+1))
    fi
  fi
  if compile_test 'interp/JitTest.cs'; then
    out=$(cd "$BUILD/java/fixtures/interp" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/JitTest.dll" jitbench.jar 2>&1)
    echo "--- JitTest ---"
    echo "$out"
    if echo "$out" | grep -q '^FAIL' || echo "$out" | grep -qi 'Unhandled exception'; then
      echo "FAILED: JitTest"; fail=$((fail+1))
    fi
  fi
  if compile_test 'interp/Tier1Test.cs'; then
    out=$(cd "$BUILD/java/fixtures/interp" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/Tier1Test.dll" tier1bench.jar 2>&1)
    echo "--- Tier1Test ---"
    echo "$out"
    if echo "$out" | grep -q '^FAIL' || echo "$out" | grep -qi 'Unhandled exception'; then
      echo "FAILED: Tier1Test"; fail=$((fail+1))
    fi
  else
    fail=$((fail+1))
  fi
  if "$DOTNET_BIN" "$CSC" -nologo -nostdlib -noconfig -nullable:disable -langversion:7.3 \
      -out:"$BUILD/Thumb2JitTest.dll" $REFS -r:"$BUILD/microemu.dll" \
      "$ROOT/tests/interp/Thumb2Emu.cs" "$ROOT/tests/interp/Thumb2JitTest.cs"; then
    out=$(cd "$BUILD/java/fixtures/interp" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/Thumb2JitTest.dll" jitbench.jar thumb2full.jar 2>&1)
    echo "--- Thumb2JitTest ---"
    echo "$out"
    if echo "$out" | grep -q '^FAIL' || echo "$out" | grep -qi 'Unhandled exception'; then
      echo "FAILED: Thumb2JitTest"; fail=$((fail+1))
    fi
  else
    fail=$((fail+1))
  fi
  # Differential checks: the C# interpreter must print exactly what java prints.
  java -cp "$BUILD/java/classes" Prog > "$BUILD/expected.txt" 2>/dev/null
  (cd "$BUILD/java/fixtures/interp" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/DiffTest.dll") > "$BUILD/actual.txt" 2>/dev/null
  if diff -q "$BUILD/expected.txt" "$BUILD/actual.txt" >/dev/null; then echo "PASS  interp DiffTest matches java"; else echo "FAIL  interp DiffTest differs"; fail=$((fail+1)); fi
  java -cp "$BUILD/java/classes" LibraryProg > "$BUILD/expected-lib.txt" 2>/dev/null
  (cd "$BUILD/java/fixtures/interp" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/LibraryTest.dll") > "$BUILD/actual-lib.txt" 2>/dev/null
  if diff -q "$BUILD/expected-lib.txt" "$BUILD/actual-lib.txt" >/dev/null; then echo "PASS  interp LibraryTest matches java"; else echo "FAIL  interp LibraryTest differs: $(cat "$BUILD/actual-lib.txt")"; fail=$((fail+1)); fi
fi
# In-memory CLDC system classes (no rt.jar at runtime).
run_test "$BUILD" 'interp/SystemClassesTest.cs'
# Full MicroEmulator runtime jar (provided locally by microemu_next/): loading it into the C# VM.
run_test "$BUILD" 'interp/FullRuntimeTest.cs'
# Corpus: realistic CLDC-style programs. The JVM output is the expected output.
if command -v javac >/dev/null && command -v java >/dev/null; then
  CJ="$BUILD/corpus"
  rm -rf "$CJ" && mkdir -p "$CJ/classes"
  javac -source 8 -target 8 -nowarn -d "$CJ/classes" "$ROOT"/tests/corpus/*.java
  python3 - "$CJ" <<'PY'
import glob, os, sys, zipfile
b = sys.argv[1]
with zipfile.ZipFile(b + '/corpus.jar', 'w') as z:
    for f in glob.glob(b + '/classes/*.class'): z.write(f, os.path.basename(f))
PY
  java -cp "$CJ/classes" CorpusMain > "$BUILD/corpus-expected.txt" 2>/dev/null
  compile_test 'interp/CorpusTest.cs' && \
    (cd "$CJ" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/CorpusTest.dll" corpus.jar) > "$BUILD/corpus-actual.txt" 2>&1
  if diff -a "$BUILD/corpus-expected.txt" "$BUILD/corpus-actual.txt" > "$BUILD/corpus-diff.txt"; then
    echo "PASS  corpus matches java"
  else
    echo "FAIL  corpus differs from java:"; cat -v "$BUILD/corpus-diff.txt"
    fail=$((fail+1))
  fi
fi

if [ -f "$BUILD/java/fixtures/midlet/game/demo.jar" ]; then
  for t in MidletBridgeTest GameCanvasBridgeTest WidgetsVmBridgeTest RmsTest AudioFormatTest ItemsBridgeTest RealGameTest; do
    run_test "$BUILD/java/fixtures/midlet" "midlet/$t.cs"
  done
fi

# Real third-party jars: load each NetBeans-built jar, start its MIDlet-1 from the manifest,
# render a frame and send d-pad/fire input. The corpus is supplied locally, so CI skips when absent.
if [ -d "$ROOT/NetBeansProjects" ]; then
  compile_test 'midlet/RealJarsTest.cs' || fail=$((fail+1))
  ok=0; bad=0
  for jar in "$ROOT"/NetBeansProjects/*/dist/*.jar; do
    [ -f "$jar" ] || continue
    out=$(cd "$BUILD" && "$DOTNET_BIN" exec --runtimeconfig "$BUILD/test.runtimeconfig.json" "$BUILD/RealJarsTest.dll" "$jar" 2>&1)
    if echo "$out" | tail -1 | grep -q '^OK '; then ok=$((ok+1)); else echo "FAILED jar $(basename "$jar")"; echo "$out" | tail -3; bad=$((bad+1)); fi
  done
  echo "--- real jars ---"
  echo "$ok jar(s) started, rendered and accepted input; $bad failed"
  fail=$((fail+bad))
fi

echo
if [ "$fail" -eq 0 ]; then echo "ALL SUITES PASS"; else echo "$fail SUITE(S) FAILED"; fi
exit "$fail"
