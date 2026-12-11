# PlayerIDE: J2ME player (template for game APKs)

This repo is only the player: the emulator runtime that runs a MIDlet, without the IDE.
The IDE's "Build APK" (repo Takumi123w/IDE, branch `modern`) copies this APK, renames its package and app name,
adds the game as `assets/game.jar`, and signs it. Because the player has none of the IDE's
libraries (ECJ, JGit, R8/ProGuard, BouncyCastle, Compose), game APKs stay small.

## Build and use

1. Build this project (release) in CodeAssist, or run `gradle :app:assembleRelease`.
2. Copy the APK to the IDE project (`modern`) as `app/src/main/assets/player.apk`.
3. Build the IDE. "Build APK" logs `Player template: assets/player.apk (... KB)` in the project's
   `apk-build.log`.

## What is here

- `app/src/main/java`: copy of the IDE's `app/src/main/java` (MicroEmulator, `javax.microedition`,
  `interp`, `nanoxml`, `MidletActivity`) plus the Kotlin files the emulator needs: BackgroundImage,
  CameraXFeed, CompactLogView, ThemeManager, ThemedDialogs, RoundedUi.
- `app/src/main/kotlin/com/test/j2me/SplashActivity.kt`: launcher that only starts `assets/game.jar`.
- `app/src/main/res`: the keypad arrows, the `iclite.png` icon, the app name and a plain theme.
- `app/proguard-rules.pro`: R8 keeps every emulator class and shrinks only Kotlin and AndroidX.

When you change the emulator in the IDE, copy those files here again and rebuild `player.apk`.

## Must match the IDE

ApkPackager rewrites these, so keep them the same as in the IDE:

- package `com.test.j2me`, versionName `10.2`, app name `IDE J2ME CODE BY TK`
- launcher icon `res/drawable/iclite.png` (replaced by the MIDlet icon)
- asset names `game.jar`, `player_controls.txt`, `player_screen.txt`
