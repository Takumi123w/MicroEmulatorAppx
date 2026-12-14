using System;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Lcdui;

// Runs a game loaded from a jar, like any third-party J2ME app: no classes are compiled into the
// test assembly. The game exercises Font, text/primitive drawing, images, clipping, key actions and
// CLDC helpers; the checks below verify both the interpreted return values and the rendered pixels.
class RealGameTest {
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static int Px(Display d, int x, int y) { return d.Frame[y * Displayable.ScreenWidth + x]; }
    // Glyphs are anti-aliased, so white text on black shows as light grays rather than exact white:
    // look for a pixel with every channel at least 0x80 anywhere in the text's area.
    static bool AnyLightPx(Display d, int x0, int y0, int x1, int y1) {
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++) {
                int p = Px(d, x, y);
                if (((p >> 16) & 0xFF) >= 0x80 && ((p >> 8) & 0xFF) >= 0x80 && (p & 0xFF) >= 0x80) return true;
            }
        return false;
    }

    static void Main() {
        using (var fs = File.OpenRead("game/starfighter.jar")) {
            var table = JarClassLoader.Load(fs);
            var d = Javax.LcduiDisplay;
            Vm vm = Javax.StartMidlet(table, "StarFighter");
            string probe = (string)vm.InvokeStatic("StarFighter", "probe", "()Ljava/lang/String;");
            Console.WriteLine("PROBE " + probe);
            C(probe == "12,9,14,9,16,0,1,8,1,0,0,0,7,1,1,1,256,1,FIRE,2,1,1", "Font/Graphics/CLDC probes from interpreted game");

            d.Render();
            C(Px(d, 200, 200) == unchecked((int)0xFF000000), "game clears the whole canvas to black");
            C(Px(d, 42, 52) == unchecked((int)0xFF00FF00), "ship image drawn green by interpreted paint");
            C(AnyLightPx(d, 2, 2, 40, 14), "HUD text drawn in white with the game's Font");
            C(Px(d, 6, 56) == unchecked((int)0xFF00FFFF), "fillTriangle drawn cyan");
            C(Px(d, 10, 75) == unchecked((int)0xFFFFFF00), "clipped fillRect drawn yellow");
            C(Px(d, 152, 72) == unchecked((int)0xFFFF00FF), "translated fillRect drawn magenta");
            C(Px(d, 40, 115) == unchecked((int)0xFF000000), "dotted/drawRegion pixels do not leak into empty area");

            d.KeyPressed(GameAction.CODE_RIGHT);
            d.Render();
            C(Px(d, 47, 52) == unchecked((int)0xFF00FF00), "RIGHT game action moved the interpreted ship");
            C(Px(d, 42, 52) == unchecked((int)0xFF000000), "old ship position cleared");

            d.KeyPressed(GameAction.CODE_SELECT);
            d.Render();
            C((int)vm.InvokeStatic("StarFighter", "fireCount", "()I") == 10, "FIRE game action updated interpreted game state");
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        Environment.Exit(fails);
    }
}
