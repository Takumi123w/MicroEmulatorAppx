using System;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Lcdui;
class GCB
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static int Px(Display d, int x, int y) { return d.Frame[y * Displayable.ScreenWidth + x]; }
    static void Main()
    {
        using (var fs = File.OpenRead("game/game.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var d = Javax.LcduiDisplay;
            var vm = Javax.StartMidlet(table, "GameDemo");
            d.Render();
            C(Px(d, 10, 20) == unchecked((int)0xFFFFFFFF), "GameCanvas starts blank");
            vm.InvokeStatic("GameDemo", "draw", "()V");
            d.Render();
            C(Px(d, 10, 20) == unchecked((int)0xFF00FF00), "interpreted getGraphics + flushGraphics reaches the screen");
            C((int)vm.InvokeStatic("GameDemo", "keys", "()I") == 0, "no keys down");
            d.KeyPressed(GameAction.CODE_UP);
            C((int)vm.InvokeStatic("GameDemo", "keys", "()I") == (1 << Canvas.UP), "interpreted getKeyStates sees UP");
            d.KeyReleased(GameAction.CODE_UP);
            C((int)vm.InvokeStatic("GameDemo", "keys", "()I") == 0, "key release seen by getKeyStates");
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
