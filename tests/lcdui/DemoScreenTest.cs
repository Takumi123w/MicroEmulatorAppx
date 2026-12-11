using System;
using MicroEmu.Lcdui;
class D {
    static void Main(){
        var d = new Display();
        int calls = 0;
        d.FrameReady += () => calls++;
        d.SetCurrent(new DemoScreen());
        d.Render();
        Console.WriteLine(calls == 1 ? "PASS demo rendered one frame" : "FAIL frame count " + calls);
        Console.WriteLine(d.Frame[0] == unchecked((int)0xFFFFFFFF) ? "PASS background white" : "FAIL background");
        Console.WriteLine(d.Frame[21*240+21] == unchecked((int)0xFF00ABA9) ? "PASS teal box" : "FAIL teal box at 21,21 = " + d.Frame[21*240+21].ToString("X"));
    }
}
