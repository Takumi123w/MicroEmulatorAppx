# C++ port: handoff notes

This file is for anyone (human or AI) continuing the port of the C# UWP
emulator in `uwp-template/` to C++. Read it before changing code.

## Branches and git rules

- Work branch: `port/cxx-combined`. Commit and push only when asked, and only
  after `ctest` reports `100% tests passed`.
- `port/cxx-lcdui-leaf` (remote head `8bd2e8d`, TakuruKagami) is shared. Do
  not rewrite, force-push, or delete it. It was merged into `port/cxx-combined`.
- Never push to `main`. Keep PRs as drafts. `gh pr create` is blocked (GraphQL);
  use `gh api repos/Takumi123w/MicroEmulatorAppx/pulls` instead.
- Signing keys: never modify, move, or commit `uwp-template/*_TempKey.pfx`.
- No secrets in commits (`.env`, credentials, `.claude/settings.local.json`).
- Do not use bare `git stash`. Agent worktrees live under `.claude/worktrees/`.
- Commit trailers:
  ```
  Co-Authored-By: Claude Haiku 5.5 <noreply@anthropic.com>
  Claude-Session: https://claude.ai/code/session_01VHmemGptpEc7WS3CLoLbuo
  ```
  PR bodies end with `🤖 Generated with [Claude Code](https://claude.com/claude-code)`.
- `git push` prints a "repository moved" notice but succeeds. Confirm with
  `git ls-remote origin refs/heads/port/cxx-combined`.

## Build and test

```
cd cpp
cmake -S . -B build
cmake --build build
cd build && ctest
```

Each unit test is a separate executable named `microemu_<name>_test`, listed in
the `foreach(t ...)` block of `cpp/CMakeLists.txt`. To add a test, add its
`.cpp` to that list and register the source file in the library source list.

CI (`.github/workflows/build-cxx.yml`, run with
`gh workflow run build-cxx.yml --ref port/cxx-combined`):
- `test-cxx`: Ubuntu 24.04, cmake + ctest.
- `test-cxx-msvc`: Windows 2022, VS 2022 x64, Release, `ctest -C Release`.
- `build-arm-uwp-cxx`: JitBridge via msbuild, then compiles every
  `cpp/src/**/*.cpp` with `cl /std:c++20 /EHsc` for ARM and runs `lib.exe`.
Monitor with `gh run list`, `gh run watch`, `gh run view --json jobs`.

Only Linux and MSVC-x64/ARM compile checks are automated. The XAML/C++-CX
shell cannot be built on Linux.

## Conventions

- Language: C++20 for the portable core (`cpp/`). C++/CX (`^`, `ref class`,
  XAML) is only for the UWP shell, which is not started.
- Namespaces: `microemu::lcdui`, `microemu::jar`, `microemu::interp`,
  `microemu::media::vorbis`, `microemu::shell`.
- Naming: snake_case for functions, members, and files. Headers use
  `#pragma once`, live under `cpp/include/<area>/`, and sources under
  `cpp/src/<area>/`.
- Port the C# behaviour exactly, including known quirks. Keep a test that
  pins the C# result. The lcdui wrap behaviour is a deliberate parity bug.
- Use `std::u16string` for Java strings, matching the C# UTF-16 behaviour.

## Interpreter core (`cpp/include/interp/`)

- `value.hpp`: `Value` is a variant of monostate, int32, int64, float, double,
  or `Ref`. `Ref = std::shared_ptr<Object>`.
- `object_model.hpp`: `JObject`, `PrimArray<T>`, `RefArray`, `ClassObj`,
  `JThrowable`, `JLambda`, `StringObj`. Use `make_jstring` / `jstring_value`.
- `java_throw.hpp`: `JavaThrow` for Java exceptions. `VmStoppedException` is not
  catchable by Java code.
- `vm.hpp`: instance-based `Vm` and `ClassTable`. Static helpers exist for
  library compatibility (`Vm::current`, `Vm::log`, no-op GIL hooks). Threads
  have no real GIL yet.
- `monitors.hpp`: per-object monitors. `enter` holds one reference per entry
  level and `exit` drops it. A record is erased only when unused.
- `host_bridge.hpp`: `HostBridge` interface, `LibraryHost` implementation, and
  `HostLibrary` (the static dispatch facade for java.lang, java.util, javax,
  and library classes).
- `exec.cpp`: direct bytecode interpreter. Synchronized methods use an RAII
  `SyncGuard`.

## Ported so far

Library and core (earlier work):
- Interpreter core, monitors, class table, JAR reader and class loader.
- java.lang/java.util/javax library subset (`libraries.cpp`, `java_util.cpp`,
  `javax.cpp`, `java_collections.cpp`). Coverage tests in `library_vm_test.cpp`
  and `library_coverage_test.cpp`.
- lcdui (canvas, graphics, items, forms, game, fonts, PNG), RMS, media
  (MIDI, audio converters, muxers), thumb2 assembler and disassembler.
- Vorbis foundation: utils, ring buffer, Huffman table, MDCT. The MDCT has
  not been checked against libvorbis yet.

UWP shell models (`cpp/include/shell/`, `cpp/src/shell/`):
- `key_map`: Windows VK codes to MIDP keys, from `uwp-template/KeyMap.cs`.
- `keypad_model`: virtual keypad tiles, from `VirtualKeypad.cs`.
- `soft_keyboard_model`: soft keyboard layouts and actions, from `SoftKeyboard.cs`.
- `jar_settings`: launch-settings parse/format, FNV-1a hash, RMS scope naming,
  safe recent-JAR file names, from `MainPage.xaml.cs`.
- `recent_jars`: recent-JAR index parse/format and load rules, from
  `MainPage.xaml.cs`.

## Not yet ported (next steps, in order)

1. `MainPage.xaml.cs` pure-logic chunks still in C#:
   - `AppendLog` and the log buffer (around lines 1989-2016), plus the log UI
     helpers (2017-2084).
   - Input queue: `EnqueueInput` / `DrainInputQueue` (about 1694-1797).
   - Key handling: `MapKey` and `Page_KeyDown` / `HandleActiveTextKey`
     (about 1612-1687), and text input (1798-1900).
   - Pointer mapping (about 1902-1967).
   - `StartFirstMidlet` (about 1550).
   Port each as a model with a Linux test, the same way as the chunks above.
2. Open decision: C# `char.IsLetterOrDigit` accepts non-ASCII letters, but the
   C++ default predicate is ASCII-only. This changes RMS store folder names for
   non-ASCII JAR names. Decide before the view layer is ported. Do not change it
   silently.
3. The XAML/C++-CX view layer (`MainPage`, `App`), using the models above
   for all logic. The file-system parts (recent-JAR directory, icon files, cfg
   paths) belong to the view.
4. Media sinks (`UwpCameraSink.cs`, `UwpMediaSink.cs`, `UwpMicSink.cs`), then
   `LumiaApp.csproj` and `Package.appxmanifest`.
5. Extend the Windows CI job to build the app. Workflow changes need the user's
   approval.
6. Delete each C# file only after its C++ replacement is verified and nothing
   references it (`git rm` in the same commit as the replacement).

## Known open items

- MSVC and ARM are checked only by CI, not locally.
- MDCT output is not compared against libvorbis. ffmpeg with libvorbis is at
  `/usr/local/bin/ffmpeg` for an end-to-end check later.
- Threads have no real GIL. The library layer (javax, lcdui, I/O) is only
  partly tested through the VM.
- `tests/midlet/game/demo.jar` and `uwp-template/Runtime/rt.jar` exist for a
  future headless runner.
