# MicroEmulatorAppx

Goal: run J2ME (MIDlet) games in a Windows Phone / Lumia UWP app, built by GitHub Actions.

## Layout

- `uwp-template/`: the UWP (C#, ARM) app. The CI workflow builds it into a `.appx`. The start screen
  opens a `.jar`, reads its manifest and lists its MIDlets (`Jar/JarReader.cs`), and shows the
  `lcdui` demo screen (`Lcdui/DemoScreen.cs`). Jars are not run yet. The HERE Maps code was removed.
- `.github/workflows/build-uwp.yml`: builds the ARM `.appx` on `windows-2022` and uploads it as an artifact.
- `reference/playeride/`: the PlayerIDE Android J2ME runtime source (Java `javax.microedition`,
  `org.microemu`, `interp`, `nanoxml`; Kotlin splash). Read-only reference for the C# port.

## Status

- [x] Merge builder template and PlayerIDE source into one repo
- [~] Port `javax.microedition.lcdui` to C#: `uwp-template/Lcdui/` has GameAction, Graphics (fill, line, rect, drawRGB, clip, translate), Command, Displayable, Canvas, Display, Font (MIDP metrics), drawString/drawChar with anchors. Text is drawn as placeholder blocks until a real glyph renderer is supplied via `Font.Renderer`. Still missing: drawImage, arcs, round rects, Form/List/TextBox/Item, Ticker, Alert. Tests in `tests/lcdui/`.
- [ ] Port `rms`, `media`, `io`, `m3g`
- [~] Port `interp` (bytecode runtime): class-file parser and jar class loader done (`uwp-template/Interp/`, tested against javac output). Still to port: the opcode loop (Exec, Ops, DataOps, Flow), object model and invocation (Interp, Monitors), and the host bridge that maps javax.microedition calls to the C# lcdui classes.
- [ ] Port `org.microemu` device/app layer
- [x] Remove HERE Maps UI and add jar loader + lcdui demo start screen
