# lcdui smoke test

Compiles `uwp-template/Lcdui/*.cs` and runs `LcduiSmokeTest.cs` against it using the .NET 8 SDK
(no NuGet needed). Run from this folder with the SDK installed:

    CSC=$(ls $(dirname $(dirname $(readlink -f $(which dotnet))))/sdk/*/Roslyn/bincore/csc.dll | head -1)
    REF=$(ls -d $(dirname $(dirname $(readlink -f $(which dotnet))))/packs/Microsoft.NETCore.App.Ref/8.0.*/ref/net8.0)/
    REFS=$(ls $REF*.dll | sed 's/^/-r:/' | tr '\n' ' ')
    dotnet $CSC -nologo -nostdlib -noconfig -nullable:disable -target:library -out:lcdui.dll $REFS ../../uwp-template/Lcdui/*.cs
    dotnet $CSC -nologo -nostdlib -noconfig -nullable:disable -out:test.dll $REFS -r:lcdui.dll LcduiSmokeTest.cs
    echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > test.runtimeconfig.json
    dotnet exec --runtimeconfig test.runtimeconfig.json test.dll
