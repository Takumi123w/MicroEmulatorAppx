# interp tests

- `ClassParserTest.cs`: parses `Hello.class` (compiled from `Hello.java`) and checks the model.
- `DiffTest.cs` + `Prog.java`: differential test. `Prog.run()` builds a result string. The C# interpreter must
  print exactly what `java Prog` prints (`main` calls `run`).

Run from this folder with the .NET SDK and a JDK (SDK csc only, no NuGet):

    javac -source 8 -target 8 -nowarn Prog.java
    python3 -c "import zipfile,glob; z=zipfile.ZipFile('prog.jar','w'); [z.write(f) for f in glob.glob('*.class')]; z.close()"
    java -cp . Prog > expected.txt
    CSC=$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)
    REF=$(ls -d /usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref/8.0.*/ref/net8.0)/
    REFS=$(ls $REF*.dll | sed 's/^/-r:/' | tr '\n' ' ')
    dotnet $CSC -nologo -nostdlib -noconfig -nullable:disable -langversion:7.3 -target:library -out:interp.dll $REFS ../../uwp-template/Interp/*.cs
    dotnet $CSC -nologo -nostdlib -noconfig -nullable:disable -out:difftest.dll $REFS -r:interp.dll DiffTest.cs
    echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > difftest.runtimeconfig.json
    dotnet exec --runtimeconfig difftest.runtimeconfig.json difftest.dll > actual.txt
    diff expected.txt actual.txt && echo SAME

(DiffTest.cs reads `diff/prog.jar`; put prog.jar in `diff/` or edit the path.)
