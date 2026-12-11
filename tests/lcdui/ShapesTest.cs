using System;
using MicroEmu.Lcdui;
class ST
{
    const int White = unchecked((int)0xFFFFFFFF);
    const int Black = unchecked((int)0xFF000000);
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static int Px(int[] b, int x, int y) { return b[y * Displayable.ScreenWidth + x]; }
    static int[] Screen()
    {
        var b = new int[Displayable.ScreenWidth * Displayable.ScreenHeight];
        for (int i = 0; i < b.Length; i++) b[i] = White;
        return b;
    }

    static void Main()
    {
        var b = Screen();
        var g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.SetColor(Black);

        g.FillRoundRect(20, 20, 100, 60, 20, 20);
        C(Px(b, 70, 50) == Black, "fillRoundRect fills the centre");
        C(Px(b, 20, 20) == White, "fillRoundRect leaves the corner outside the arc");
        C(Px(b, 20, 50) == Black, "fillRoundRect fills the left edge midpoint");

        b = Screen(); g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight); g.SetColor(Black);
        g.DrawRoundRect(10, 200, 80, 40, 0, 0);
        C(Px(b, 50, 200) == Black, "drawRoundRect draws the top edge");
        C(Px(b, 50, 220) == White, "drawRoundRect leaves the interior empty");

        b = Screen(); g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight); g.SetColor(Black);
        g.FillArc(100, 100, 60, 60, 0, 360);
        C(Px(b, 130, 130) == Black, "fillArc 360 fills the centre");
        C(Px(b, 100, 100) == White, "fillArc 360 leaves the bounding-box corner");

        b = Screen(); g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight); g.SetColor(Black);
        g.FillArc(100, 100, 60, 60, 0, 90);
        C(Px(b, 140, 120) == Black, "fillArc 0..90 covers the upper-right quadrant");
        C(Px(b, 120, 140) == White, "fillArc 0..90 leaves the lower-left quadrant");

        b = Screen(); g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight); g.SetColor(Black);
        g.DrawArc(50, 50, 60, 60, 0, 360);
        C(Px(b, 110, 80) == Black, "drawArc 360 hits the rightmost point of the ring");
        C(Px(b, 80, 80) == White, "drawArc 360 leaves the centre empty");

        b = Screen(); g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight); g.SetColor(Black);
        g.SetClip(0, 0, 50, 50);
        g.FillRect(0, 0, 240, 320);
        C(Px(b, 10, 10) == Black && Px(b, 60, 60) == White, "fills respect the clip rectangle");

        b = Screen(); g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight); g.SetColor(Black);
        g.SetStrokeStyle(Graphics.DOTTED);
        g.DrawLine(0, 0, 9, 0);
        C(Px(b, 0, 0) == Black && Px(b, 1, 0) == White && Px(b, 2, 0) == Black, "dotted line alternates pixels");
        g.SetStrokeStyle(Graphics.SOLID);
        g.DrawLine(0, 5, 9, 5);
        C(Px(b, 1, 5) == Black, "solid line draws every pixel");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        if (fails != 0) Environment.Exit(1);
    }
}
