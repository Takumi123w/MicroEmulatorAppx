// A small lcdui screen the app shows at start-up, to check the port on the phone.
namespace MicroEmu.Lcdui
{
    public class DemoScreen : Canvas
    {
        protected internal override void Paint(Graphics g)
        {
            g.SetColor(0xFFFFFF);
            g.FillRect(0, 0, Width, Height);

            g.SetColor(0x00ABA9);
            g.FillRect(20, 20, 200, 40);

            g.SetColor(0x000000);
            g.DrawRect(20, 20, 200, 40);
            g.DrawString("lcdui demo", 30, 30, Graphics.LEFT | Graphics.TOP);

            g.SetColor(0xE51400);
            g.DrawLine(20, 90, 220, 150);
            g.DrawLine(20, 150, 220, 90);

            g.SetColor(0x000000);
            g.DrawString("Load a .jar to read its manifest.", 20, 180, Graphics.LEFT | Graphics.TOP);
        }
    }
}
