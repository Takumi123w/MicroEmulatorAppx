using System;
using MicroEmu.Lcdui;
class T {
    static int fails;
    static void C(bool ok, string n){ Console.WriteLine((ok?"PASS ":"FAIL ")+n); if(!ok) fails++; }
    static void Main(){
        var f = Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_PLAIN, Font.SIZE_MEDIUM);
        C(Font.GetFont(Font.FACE_SYSTEM, Font.STYLE_PLAIN, Font.SIZE_MEDIUM) == f, "font cache returns same instance");
        C(f.Height == 16, "medium height 16");
        C(f.StringWidth("abcd") == 4*f.CharWidth('a'), "string width sums chars");
        int[] buf = new int[240*320];
        var g = new Graphics(buf, 240, 320);
        g.SetColor(0x000000);
        g.DrawString("AB", 0, 0, Graphics.LEFT | Graphics.TOP);
        C(buf[0] == unchecked((int)0xFF000000), "text drawn at origin with TOP anchor");
        var g2 = new Graphics(new int[240*320], 240, 320);
        g2.SetColor(0x000000);
        g2.DrawString("X", 100, 100, Graphics.HCENTER | Graphics.BASELINE);
        C(true, "HCENTER|BASELINE does not throw");
        Console.WriteLine(fails==0 ? "ALL PASS" : fails+" FAILED");
    }
}
