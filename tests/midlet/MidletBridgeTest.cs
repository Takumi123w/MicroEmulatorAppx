using System;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Lcdui;
class ML {
    static int fails;
    static void C(bool ok, string n){ Console.WriteLine((ok?"PASS ":"FAIL ")+n); if(!ok) fails++; }
    static int Px(Display d, int x, int y){ return d.Frame[y * Displayable.ScreenWidth + x]; }
    static void Main(){
        using (var fs = File.OpenRead("game/demo.jar")) {
            var table = JarClassLoader.Load(fs);
            var d = Javax.LcduiDisplay;
            Javax.StartMidlet(table, "Demo");
            d.Render();
            Console.WriteLine("DBG current=" + (d.Current == null ? "null" : d.Current.GetType().Name) + " px25_50=" + Px(d, 25, 50).ToString("X8") + " px200_200=" + Px(d, 200, 200).ToString("X8") + " px0_0=" + Px(d, 0, 0).ToString("X8"));
            int teal = unchecked((int)0xFF00ABA9);
            int white = unchecked((int)0xFFFFFFFF);
            C(Px(d, 25, 50) == teal, "teal box drawn at x=20 (interpreted paint)");
            C(Px(d, 200, 200) == white, "background white");
            C(Px(d, 55, 50) != teal, "nothing drawn past the box at x=20");
            d.KeyPressed(GameAction.CODE_RIGHT);
            d.Render();
            C(Px(d, 35, 50) == teal, "after RIGHT key the box moved to x=30 (keyPressed + getGameAction)");
            C(Px(d, 25, 50) == white, "old position cleared");
            d.KeyPressed(GameAction.CODE_LEFT);
            d.KeyPressed(GameAction.CODE_LEFT);
            d.Render();
            C(Px(d, 15, 50) == teal, "two LEFT presses moved it to x=10");
        }
        Console.WriteLine(fails==0 ? "ALL PASS" : fails+" FAILED");
    }
}
