# MIDlet bridge test

- `midp/src`: stub `javax.microedition` classes (compiled into `midp/classes`, not packed into jars).
- `game/Demo.java`, `game/Scene.java`: a sample MIDlet. A Canvas draws a box whose x position moves with the arrow keys.
- `MidletBridgeTest.cs`: loads `game/demo.jar`, starts the MIDlet, and checks the pixels before and after key presses.

Build the stubs and the game (from this folder):

    javac -source 8 -target 8 -nowarn -d midp/classes $(find midp/src -name '*.java')
    javac -source 8 -target 8 -nowarn -cp midp/classes -d game game/*.java
    python3 -c "import zipfile,glob; z=zipfile.ZipFile('game/demo.jar','w'); z.writestr('META-INF/MANIFEST.MF','Manifest-Version: 1.0\r\nMIDlet-Name: Demo\r\nMIDlet-1: Demo,,Demo\r\nMIDlet-Version: 1.0\r\n'); [z.write(f, f[5:]) for f in glob.glob('game/*.class')]; z.close()"

Then compile `../../uwp-template/Lcdui/*.cs`, `Jar/JarReader.cs` and `Interp/*.cs` into a library and run the test
the same way as `tests/lcdui` (SDK csc only).
