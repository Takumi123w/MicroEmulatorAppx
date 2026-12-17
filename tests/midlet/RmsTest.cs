using System;
using System.Collections.Generic;
using System.IO;
using MicroEmu.Interp;
using MicroEmu.Io;
class RT
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }
    static void Main()
    {
        var saved = new Dictionary<string, byte[]>();
        Rms.Load = n => saved.ContainsKey(n) ? saved[n] : null;
        Rms.Save = (n, d) => saved[n] = d;
        Rms.ListPersisted = () => new List<string>(saved.Keys).FindAll(k => saved[k] != null).ToArray();

        using (var fs = File.OpenRead("rms/rms.jar"))
        {
            var table = JarClassLoader.Load(fs);
            var vm = Javax.StartMidlet(table, "RmsDemo");
            string r = (string)vm.InvokeStatic("RmsDemo", "result", "()Ljava/lang/String;");
            Console.WriteLine(r);
            C(r == "n=2 id=1,2 first=123 second=z next=3 deleted=0", "RecordStore operations from interpreted MIDlet");
            C(saved.ContainsKey("test"), "store persisted through the Save delegate");
        }

        // Simulate switching/restarting JARs: clear in-memory cache and verify persisted stores load on createIfNecessary=false
        var rs = Rms.Open("persisted", true);
        rs.AddRecord(new byte[] { 42, 99 }, 0, 2);
        rs.CloseRecordStore();
        Rms.Reset();
        var listed = Rms.List();
        C(Array.IndexOf(listed, "persisted") >= 0, "Rms.List includes persisted store after Reset");
        var reopened = Rms.Open("persisted", false);
        C(reopened.GetNumRecords() == 1 && reopened.GetRecord(1)[0] == 42, "Rms.Open(name, false) loads persisted records after Reset");
        Rms.Delete("persisted");
        C(saved["persisted"] == null, "Rms.Delete clears persisted store");

        // JSR-75 FileConnection & FileSystemRegistry
        string tempRoot = Path.Combine(Path.GetTempPath(), "microemu_test_files_" + Guid.NewGuid().ToString("N"));
        try
        {
            Connector.FileRootDir = tempRoot;
            var roots = HostBridge.InvokeStatic(null, "javax/microedition/io/file/FileSystemRegistry", "listRoots", "()Ljava/util/Enumeration;", new object[0]) as JEnumeration;
            C(roots != null && roots.HasMoreElements() && (string)roots.NextElement() == "E:/", "FileSystemRegistry.listRoots starts with E:/");

            var dirConn = Connector.Open("file:///C:/predefgallery/predeffilereceived/downloads/", Connector.READ_WRITE);
            C(HostBridge.IsHostInstance(dirConn, "javax/microedition/io/file/FileConnection"), "file:// connection is FileConnection");
            var fcDir = (JFileConnection)dirConn;
            fcDir.Mkdir();
            C(fcDir.Exists() && fcDir.IsDirectory() && fcDir.CanWrite(), "FileConnection mkdir/exists/isDirectory/canWrite");
            fcDir.Close();

            var fileConn = (JFileConnection)Connector.Open("file:///C:/predefgallery/predeffilereceived/downloads/hello.txt", Connector.READ_WRITE);
            fileConn.Create();
            using (var os = fileConn.OpenOutputStream())
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes("manga");
                os.Write(bytes, 0, bytes.Length);
            }
            C(fileConn.FileSize() == 5, "FileConnection create/write/fileSize");
            fileConn.Close();

            var dirList = (JFileConnection)Connector.Open("file:///C:/predefgallery/predeffilereceived/downloads/", Connector.READ);
            var listedFiles = dirList.List("*.txt", false);
            C(listedFiles.Length == 1 && listedFiles[0] == "hello.txt", "FileConnection list(*.txt)");
            dirList.Close();
        }
        finally
        {
            Connector.FileRootDir = null;
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }

        // ToneSynth & MidiSynth WAV generation
        byte[] toneWav = MicroEmu.Media.ToneSynth.BuildToneWav(69, 100, 80);
        C(toneWav != null && toneWav.Length > 44 && toneWav[0] == 'R' && toneWav[1] == 'I' && toneWav[8] == 'W', "ToneSynth builds valid WAV");

        byte[] miniMidi = new byte[] {
            (byte)'M',(byte)'T',(byte)'h',(byte)'d', 0,0,0,6, 0,0, 0,1, 0,96,
            (byte)'M',(byte)'T',(byte)'r',(byte)'k', 0,0,0,12,
            0x00, 0x90, 60, 100,
            0x60, 0x80, 60, 0,
            0x00, 0xFF, 0x2F, 0x00
        };
        byte[] midiWav = MicroEmu.Media.MidiSynth.ConvertToWav(miniMidi);
        C(midiWav != null && midiWav.Length > 1000 && midiWav[0] == 'R' && midiWav[8] == 'W', "MidiSynth converts SMF to WAV");

        var p = MicroEmu.Media.Manager.CreatePlayer(new MemoryStream(toneWav), "audio/wav");
        p.SetLoopCount(-1);
        var vc = (MicroEmu.Media.IVolumeControl)p.GetControl("VolumeControl");
        vc.Level = 55;
        C(vc.Level == 55 && p.LoopCount == -1, "Player VolumeControl and LoopCount");
        p.Close();

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
