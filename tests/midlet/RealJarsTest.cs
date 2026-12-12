// Generic "run any MIDlet jar" harness: args <jar> <rt.jar>. It reads the manifest exactly like the
// UWP start screen does, merges the CLDC runtime, wires jar resources, starts MIDlet-1, renders a
// few frames and sends input. A real jar needs no classes compiled into this test assembly.
using System;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Io;
using MicroEmu.Jar;
using MicroEmu.Lcdui;

class RealJarsTest {
    static void Main(string[] args) {
        if (args.Length < 2) { Console.WriteLine("usage: RealJarsTest <jar> <rt.jar>"); Environment.Exit(2); }
        string jar = args[0], rt = args[1];
        try {
            byte[] jarData = File.ReadAllBytes(jar);
            JarInfo info;
            using (var ms = new MemoryStream(jarData)) info = JarReader.Read(ms);
            if (info.Midlets.Count == 0) { Console.WriteLine("SKIP no MIDlet-1 in " + jar); return; }
            string cls = info.Midlets[0].ClassName;
            Console.WriteLine("JAR " + Path.GetFileName(jar) + " -> " + cls);

            JarClassLoader.RuntimeProvider = () => File.OpenRead(rt);
            ClassTable table;
            using (var ms = new MemoryStream(jarData)) table = JarClassLoader.Load(ms);
            var loader = JarClassLoader.ResourceLoader(jarData);
            Connector.ResourceResolver = loader;
            Javax.AppProperties = info.Attributes;

            var display = Javax.LcduiDisplay;
            Vm vm = Javax.StartMidlet(table, cls, loader);
            Console.WriteLine("START ok current=" + (display.Current == null ? "null" : display.Current.GetType().Name));
            display.Render();
            Console.WriteLine("RENDER ok frame=" + display.Frame.Length);
            display.KeyPressed(GameAction.CODE_UP);
            display.KeyPressed(GameAction.CODE_LEFT);
            display.KeyPressed(GameAction.CODE_RIGHT);
            display.KeyPressed(GameAction.CODE_DOWN);
            display.KeyPressed(GameAction.CODE_SELECT);
            display.Render();
            Console.WriteLine("INPUT ok");
            Console.WriteLine("OK " + Path.GetFileName(jar));
        } catch (Exception e) {
            Console.WriteLine("FAIL " + Path.GetFileName(jar) + ": " + e.GetType().Name + ": " + e.Message);
            Environment.Exit(1);
        }
    }
}
