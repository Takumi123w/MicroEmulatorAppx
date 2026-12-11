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
- [~] Port `javax.microedition.lcdui` to C#: `uwp-template/Lcdui/` has GameAction, Graphics (fill, line, rect, round rect, arc, drawRGB, clip, translate), Command, Displayable, Canvas, Display, Font (MIDP metrics), drawString/drawChar with anchors. Text is drawn as placeholder blocks until a real glyph renderer is supplied via `Font.Renderer`. Still missing: Form/List/TextBox/Item, Ticker, Alert. drawImage/drawRegion, arcs, round rects and the DOTTED stroke style are done. Tests in `tests/lcdui/`.
- [ ] Port `rms`, `media`, `io`, `m3g`
- [~] Port `interp` (bytecode runtime) in `uwp-template/Interp/`: class-file parser, jar loader, opcode loop (all opcodes except invokedynamic), objects, fields, invocation, exceptions. Output matches Java on a differential test (`tests/interp`). Library support is a small java.lang subset (Object, String, StringBuilder, Throwable family, System.arraycopy). Still to port: the javax.microedition bridge to the C# lcdui classes, the rest of java.lang/java.util, real monitors and threads, and invokedynamic.
- [ ] Port `org.microemu` device/app layer
- [x] Remove HERE Maps UI and add jar loader + lcdui demo start screen

ONLY ALLOW USE GITHUB ACTION
