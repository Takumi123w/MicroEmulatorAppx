# MicroEmulatorAppx

Goal: run J2ME (MIDlet) games in a Windows Phone / Lumia UWP app, built by GitHub Actions.

## Layout

- `uwp-template/`: the UWP (C#, ARM) app built via `LumiaApp.csproj`. The CI workflow builds it into a
  `.appx`. The start screen opens a `.jar`, reads its manifest and lists its MIDlets
  (`Jar/JarReader.cs`), runs the first MIDlet via the bytecode interpreter (`Interp/`) with
  `javax.microedition.lcdui` (`Javax.cs`), `media` (`Media/MediaPlayer.cs`), and `io`
  (`Io/Connector.cs`, wiring `Connector.ResourceResolver` to the loaded JAR resources), shows active
  `Command` buttons and maps extra keypad keys (`*`, `#`, numpad) in `MainPage.xaml.cs`, and shows
  the `lcdui` demo screen (`Lcdui/DemoScreen.cs`) before a jar is opened. The HERE Maps code was
  removed.
- `.github/workflows/build-uwp.yml`: builds the ARM `.appx` on `windows-2022` and uploads it as an artifact.
- `reference/playeride/`: the PlayerIDE Android J2ME runtime source (Java `javax.microedition`,
  `org.microemu`, `interp`, `nanoxml`; Kotlin splash). Read-only reference for the C# port.

## Status

- [x] Merge builder template and PlayerIDE source into one repo
- [x] Port `javax.microedition.lcdui`: `uwp-template/Lcdui/` implements GameAction, Graphics (all MIDP primitives incl. arcs, round rects, triangles, drawRGB, clipping, translation, drawRegion transforms), Font metrics, Command, Displayable, Canvas, GameCanvas, Display, Ticker, all Item subclasses, Form/List/TextBox/Alert and the MIDP `game` package. `Interp/Javax.cs` bridges constructors, constants and method calls for all of them, so interpreted MIDlets can use the full API. Text is drawn with placeholder glyphs until a host `Font.Renderer` is provided. Tests in `tests/lcdui/` and `tests/midlet/RealGameTest.cs`.
- [x] Port `rms`, `media`, `io`, and enough `m3g` for real apps to start: RMS supports records and `RecordEnumeration` (with interpreted filters/comparators); media supports `Manager`/`Player` and `getSupportedContentTypes`; Connector supports `resource://`, `memory://`, `file://`, `http(s)://`. JSR-184 objects (`Transform`, `World`, `Graphics3D`, …) are harmless host stubs (`Interp/M3g.cs`) so 3D apps can build their scene and show their 2D UI; real 3D rendering is not implemented.
- [x] Port `interp` (bytecode runtime) in `uwp-template/Interp/`: class-file parser, jar loader, opcode loop (all except `invokedynamic`), objects, fields (keyed by name **and descriptor** so obfuscated jars with same-named fields work), invocation, exceptions, and threads under an interpreter lock.
- [x] CLDC runtime written in Java (`uwp-template/Runtime/src`, built into `rt.jar` by `tools/build-runtime.sh` and merged into every jar): `java.lang` throwable hierarchy, boxed types, `java.util` (Vector, Stack, Hashtable, Random with `nextInt(int)`, Timer), and `java.io` streams. `Interp/Libraries.cs` supplies the natives and CLDC-compatible number/string formatting.
- [x] Differential corpus (`tests/corpus`): eight realistic CLDC-style programs; JVM output is the oracle and `CorpusTest` must match it exactly. All pass.
- [x] Run real third-party jars: `tests/midlet/RealJarsTest.cs` reads the manifest, starts `MIDlet-1`, merges `rt.jar`, wires jar resources, renders a frame and sends d-pad/fire input. All 19 built NetBeans jars in `NetBeansProjects/` pass end-to-end (2DTop, browsers, chats, games, media players, m3g apps, …). `run-tests.sh` runs the corpus when it is present locally and skips it on CI, where it is not checked in.
- Still open: real JSR-184 3D rendering, native UWP audio sink, `invokedynamic` (not emitted by javac for target 8), float/double stream IO edge cases, and the `org.microemu` device/app layer.
- [x] Remove HERE Maps UI and add jar loader + lcdui demo start screen

ONLY ALLOW USE GITHUB ACTION
