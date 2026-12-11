# MicroEmulatorAppx

Goal: run J2ME (MIDlet) games in a Windows Phone / Lumia UWP app, built by GitHub Actions.

## Layout

- `uwp-template/`: the UWP (C#, ARM) project from Lumia-UWP-Builder. The CI workflow builds it
  into a `.appx`. `MainPage.xaml.cs` is still the HERE Maps navigation app from the builder and is
  kept so the build keeps working until the emulator UI replaces it.
- `.github/workflows/build-uwp.yml`: builds the ARM `.appx` on `windows-2022` and uploads it as an artifact.
- `reference/playeride/`: the PlayerIDE Android J2ME runtime source (Java `javax.microedition`,
  `org.microemu`, `interp`, `nanoxml`; Kotlin splash). Read-only reference for the C# port.

## Status

- [x] Merge builder template and PlayerIDE source into one repo
- [~] Port `javax.microedition.lcdui` to C#: `uwp-template/Lcdui/` has GameAction, Graphics (fill, line, rect, drawRGB, clip, translate), Command, Displayable, Canvas, Display, Font (MIDP metrics), drawString/drawChar with anchors. Text is drawn as placeholder blocks until a real glyph renderer is supplied via `Font.Renderer`. Still missing: drawImage, arcs, round rects, Form/List/TextBox/Item, Ticker, Alert. Tests in `tests/lcdui/`.
- [ ] Port `rms`, `media`, `io`, `m3g`
- [ ] Port `interp` (bytecode runtime)
- [ ] Port `org.microemu` device/app layer and replace the maps UI
