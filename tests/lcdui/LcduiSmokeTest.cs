using System;
using MicroEmu.Lcdui;
class Screen : Canvas {
    public int Pressed = -99;
    public void Keys(int k){ KeyPressed(k); }
    protected override void Paint(Graphics g) { g.SetColor(0xFF0000); g.FillRect(10, 10, 20, 5); g.SetColor(0x000000); g.DrawLine(0,0,5,0); }
    protected override void KeyPressed(int k){ Pressed = k; }
}
class P {
    static int fails = 0;
    static void Check(bool ok, string name){ Console.WriteLine((ok?"PASS ":"FAIL ")+name); if(!ok) fails++; }
    static void Main(){
        Check(GameAction.FromKeyCode(GameAction.CODE_UP)==GameAction.UP, "d-pad UP maps to UP");
        Check(GameAction.FromKeyCode(GameAction.KEY_NUM5)==GameAction.FIRE, "key 5 maps to FIRE");
        Check(GameAction.FromKeyCode(GameAction.KEY_NUM1)==GameAction.GAME_A, "key 1 maps to GAME_A");
        Check(GameAction.ToKeyCode(GameAction.FIRE)==GameAction.CODE_SELECT, "FIRE to select key code");
        var d = new Display();
        var s = new Screen();
        d.SetCurrent(s);
        d.Render();
        Check(d.Frame[10*Displayable.ScreenWidth+10] == unchecked((int)0xFFFF0000), "fillRect pixel red");
        Check(d.Frame[0] != 0, "frame sized");
        Check(d.Frame.Length == 240*320, "frame length");
        d.KeyPressed(GameAction.CODE_SELECT);
        Check(s.Pressed == GameAction.CODE_SELECT, "key routed to canvas");
        Check(s.Width == 240 && s.Height == 320, "size without commands");
        s.AddCommand(new Command("OK", Command.OK, 1));
        Check(s.Height == 320-18, "soft key bar reduces height");
        Console.WriteLine(fails==0 ? "ALL PASS" : fails+" FAILED");
    }
}
