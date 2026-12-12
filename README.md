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
- [~] Port `javax.microedition.lcdui` to C#: `uwp-template/Lcdui/` has GameAction, Graphics (fill, line, rect, round rect, arc, drawRGB, clip, translate, drawRegion with transforms), Command, Displayable (title, ticker, soft keys, command menu), Canvas (key names, repaint), GameCanvas (key-state latching, back buffer flush), Display (serial calls, alert timeout, ticker), Font (MIDP metrics), Ticker, Item (StringItem, ImageItem, ImageStringItem, Spacer, CustomItem, Gauge, ChoiceGroup, TextField, DateField), Form (focus, scroll, LAYOUT_2, item commands, ItemStateListener), List, TextBox (multi-tap TextEditor), Alert (timeout, indicator), AlertType, and the `game` package (Layer, LayerManager, Sprite with transforms and pixel collision, TiledLayer). `Javax.cs` bridges constructors and constants for all of these; method calls from interpreted code are bridged for Form, List, TextBox, Alert, Command and StringItem only, so the other item and game classes still need method dispatch in `Javax.cs`. Text is drawn as placeholder blocks until a real glyph renderer is supplied via `Font.Renderer`. Tests in `tests/lcdui/`.
- [~] Port `rms`, `media`, `io`, `m3g`: `rms` is wired (`Interp/Rms.cs` + `MainPage.xaml.cs` persistence); `Media/MediaPlayer.cs` (`Manager`, `Player`, volume control, injectable sink) and `Io/Connector.cs` (`Connector`, stream connections, `resource://`, `memory://`, `file://`, `http://`/`https://`) are added to `LumiaApp.csproj` and bridged in `Interp/Libraries.cs`, with `Connector.ResourceResolver` wired in `MainPage.xaml.cs`. `m3g` and native UWP audio sink binding remain pending.
- [~] Port `interp` (bytecode runtime) in `uwp-template/Interp/`: class-file parser, jar loader, opcode loop (all opcodes except invokedynamic), objects, fields, invocation, exceptions, threads under an interpreter lock (`Vm.cs`: `Thread.sleep` releases it, calls yield to waiting threads, `synchronized` blocks do not yield), and `Javax.cs` bridging to `lcdui`.
- [~] CLDC runtime written in Java (`uwp-template/Runtime/src`, built into `Runtime/rt.jar` by `tools/build-runtime.sh`, embedded in the app and merged into every loaded jar): `java.lang.StringBuffer`, `StringIndexOutOfBoundsException`, `InterruptedException`, `java.util` Vector, Stack, Hashtable, Enumeration, Random (same sequence as the JDK), Timer, TimerTask, EmptyStackException, Objects, and `java.io` streams (ByteArray*, Data*, IOException family). `Interp/Libraries.cs` keeps the natives: String, StringBuilder, Math, Integer/Long/Double/Float/Boolean/Character helpers, System, Thread, RecordStore, Connector, Media.
- [~] Differential corpus (`tests/corpus`): realistic CLDC-style programs (language, strings, java.util, java.io, math, a game loop, threads and timers). `CorpusMain` on the JVM is the expected output; `CorpusTest` must print the same. All six pass in CI.
- Still open for real games: method bridging for the new lcdui items and the game package in `Javax.cs`, float/double stream IO, `invokedynamic` (not emitted by javac for target 8), reflection-style `getClass`, and testing against real commercial jars (none in the repo yet).
- [ ] Port `org.microemu` device/app layer
- [x] Remove HERE Maps UI and add jar loader + lcdui demo start screen

ONLY ALLOW USE GITHUB ACTION
