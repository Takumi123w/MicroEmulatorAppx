using System;
using MicroEmu.Lcdui;
class IT
{
    // 2x2 RGBA PNG: opaque red, half-transparent green / opaque blue, opaque white.
    const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAFElEQVR4nGP4z8DwHwgbGIA0GAAARNIJeLaHI0sAAAAASUVORK5CYII=";
    const int Red = unchecked((int)0xFFFF0000);
    const int Blue = unchecked((int)0xFF0000FF);
    const int White = unchecked((int)0xFFFFFFFF);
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
        var img = Image.CreateImage(Convert.FromBase64String(Png));
        C(img.Width == 2 && img.Height == 2, "PNG header decoded");
        C(img.Pixels[0] == Red, "opaque red decoded");
        C(img.Pixels[1] == unchecked((int)0x8000FF00), "alpha decoded");
        C(img.Pixels[2] == Blue && img.Pixels[3] == White, "second row decoded");
        C(!img.IsMutable, "resource image is immutable");

        var b = Screen();
        var g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.DrawImage(img, 10, 10, Graphics.LEFT | Graphics.TOP);
        C(Px(b, 10, 10) == Red, "drawImage LEFT|TOP");
        C(Px(b, 11, 10) == unchecked((int)0xFF7FFF7F), "drawImage alpha blends over white");
        C(Px(b, 11, 11) == White && Px(b, 9, 10) == White, "nothing outside the image");

        b = Screen();
        g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.DrawImage(img, 10, 10, Graphics.HCENTER | Graphics.VCENTER);
        C(Px(b, 9, 9) == Red, "drawImage HCENTER|VCENTER");

        b = Screen();
        g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.SetClip(10, 10, 1, 1);
        g.DrawImage(img, 10, 10, 0);
        C(Px(b, 10, 10) == Red && Px(b, 11, 10) == White, "drawImage obeys the clip");

        b = Screen();
        g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.DrawRegion(img, 0, 0, 2, 2, 5, 10, 10, 0); // TRANS_ROT90 (5): rotate 90 clockwise
        C(Px(b, 10, 10) == Blue, "drawRegion ROT90 top-left is source bottom-left");
        C(Px(b, 11, 10) == Red, "drawRegion ROT90 top-right is source top-left");

        b = Screen();
        g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.DrawRegion(img, 0, 0, 2, 2, 2, 10, 10, 0); // TRANS_MIRROR (2): horizontal flip
        C(Px(b, 10, 11) == White && Px(b, 11, 11) == Blue, "drawRegion MIRROR flips horizontally");

        b = Screen();
        g = new Graphics(b, Displayable.ScreenWidth, Displayable.ScreenHeight);
        g.DrawRegion(img, 0, 0, 2, 2, 1, 10, 10, 0); // TRANS_MIRROR_ROT180 (1): vertical flip
        C(Px(b, 10, 10) == Blue && Px(b, 10, 11) == Red, "drawRegion MIRROR_ROT180 flips vertically");

        var m = Image.CreateImage(4, 4);
        C(m.IsMutable, "createImage(w,h) is mutable");
        var mg = m.GetGraphics();
        mg.SetColor(0x123456);
        mg.FillRect(0, 0, 2, 2);
        C(m.Pixels[0] == unchecked((int)0xFF123456), "mutable image graphics writes pixels");
        var copy = Image.CreateImage(m);
        mg.SetColor(0xFFFFFF);
        mg.FillRect(0, 0, 2, 2);
        C(copy.IsMutable && copy.Pixels[0] == unchecked((int)0xFF123456), "createImage(Image) is an independent mutable copy");
        C(m.Pixels[0] == White, "original changed after the copy");

        var sub = Image.CreateImage(img, 0, 0, 2, 2, 5);
        C(!sub.IsMutable && sub.Width == 2 && sub.Height == 2 && sub.Pixels[1] == Red, "createImage(Image, region, TRANS_ROT90) works");

        byte[] adam7Png = {
            137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 0, 4, 0, 0, 0, 4,
            8, 6, 0, 0, 1, 222, 246, 174, 232, 0, 0, 0, 33, 73, 68, 65, 84, 120, 156, 99, 248, 207,
            192, 240, 159, 225, 63, 16, 128, 9, 16, 5, 19, 128, 137, 0, 25, 12, 112, 230, 127, 84,
            25, 24, 0, 0, 57, 112, 56, 200, 74, 122, 136, 203, 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130
        };
        var a7 = Image.CreateImage(adam7Png, 0, adam7Png.Length);
        C(a7.Width == 4 && a7.Height == 4
            && a7.Pixels[0] == Red
            && a7.Pixels[1] == unchecked((int)0xFF00FF00)
            && a7.Pixels[4] == Blue
            && a7.Pixels[10] == unchecked((int)0xFFFFFF00)
            && a7.Pixels[15] == White,
            "Adam7 interlaced PNG decoded");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
