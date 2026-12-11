# MicroEmulatorAppx

Goal: run J2ME (MIDlet) games in a Windows Phone / Lumia UWP app, built by GitHub Actions.

## Layout

- `uwp-template/`: the UWP (C#, ARM) app. The CI workflow builds it into a `.appx`. The start screen
  opens a `.jar`, reads its manifest and lists its MIDlets (`Jar/JarReader.cs`), runs the first
  MIDlet via the bytecode interpreter (`Interp/`) and `javax.microedition.lcdui` bridge (`Javax.cs`),
  shows active `Command` buttons and maps extra keypad keys (`*`, `#`, numpad) in `MainPage.xaml.cs`,
  and shows the `lcdui` demo screen (`Lcdui/DemoScreen.cs`) before a jar is opened. The HERE Maps code was removed.
- `.github/workflows/build-uwp.yml`: builds the ARM `.appx` on `windows-2022` and uploads it as an artifact.
- `reference/playeride/`: the PlayerIDE Android J2ME runtime source (Java `javax.microedition`,
  `org.microemu`, `interp`, `nanoxml`; Kotlin splash). Read-only reference for the C# port.

## Status

- [x] Merge builder template and PlayerIDE source into one repo
- [~] Port `javax.microedition.lcdui` to C#: `uwp-template/Lcdui/` has GameAction, Graphics (fill, line, rect, round rect, arc, drawRGB, clip, translate), Command, Displayable, Canvas, Display, Font (MIDP metrics), drawString/drawChar with anchors, Ticker, Item/StringItem, Form, List, TextBox, and Alert. `MainPage.xaml.cs` renders active `Command` buttons and maps extra keypad keys (`*`, `#`, numpad). Text is drawn as placeholder blocks until a real glyph renderer is supplied via `Font.Renderer`. drawImage/drawRegion, arcs, round rects and the DOTTED stroke style are done. Tests in `tests/lcdui/`.
- [ ] Port `rms`, `media`, `io`, `m3g`
- [~] Port `interp` (bytecode runtime) in `uwp-template/Interp/`: class-file parser, jar loader, opcode loop (all opcodes except invokedynamic), objects, fields, invocation, exceptions, and `Javax.cs` bridging to `lcdui` widgets (`Form`, `List`, `TextBox`, `Alert`, `AlertType`, `Command`). Output matches Java on a differential test (`tests/interp`). Library support is a small java.lang subset (Object, String, StringBuilder, Throwable family, System.arraycopy). Still to port: the rest of java.lang/java.util, real monitors and threads, and invokedynamic.
- [ ] Port `org.microemu` device/app layer
- [x] Remove HERE Maps UI and add jar loader + lcdui demo start screen

ONLY ALLOW USE GITHUB ACTION
