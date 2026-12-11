using System;
using MicroEmu.Lcdui;
class TestGame : GameCanvas
{
    public TestGame() : base(false) { }
    protected override void Paint(Graphics g) { }
    public void Draw()
    {
        var g = GetGraphics();
        g.SetColor(0x00FF00);
        g.FillRect(10, 20, 4, 4);
    }
}
class GT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static int Px(Display d, int x, int y) { return d.Frame[y * Displayable.ScreenWidth + x]; }
    static void Main()
    {
        var d = new Display();
        var game = new TestGame();
        d.SetCurrent(game);

        game.Draw();
        d.Render();
        C(Px(d, 10, 20) == unchecked((int)0xFFFFFFFF), "getGraphics is not visible before flushGraphics");

        game.FlushGraphics();
        d.Render();
        C(Px(d, 10, 20) == unchecked((int)0xFF00FF00), "flushGraphics shows the offscreen buffer");
        C(Px(d, 20, 20) == unchecked((int)0xFFFFFFFF), "unpainted area remains white");

        C(game.GetKeyStates() == 0, "no keys down initially");
        d.KeyPressed(GameAction.CODE_UP);
        d.KeyPressed(GameAction.CODE_LEFT);
        C(game.GetKeyStates() == ((1 << Canvas.UP) | (1 << Canvas.LEFT)), "UP|LEFT key state bits");
        d.KeyReleased(GameAction.CODE_UP);
        C(game.GetKeyStates() == (1 << Canvas.LEFT), "releasing UP clears only its bit");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
