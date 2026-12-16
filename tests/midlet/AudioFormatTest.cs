using System;
using System.IO;
using System.Text;
using MicroEmu.Media;

class AudioFormatTest
{
    static int fails;
    static void C(bool ok, string n) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) fails++; }

    static bool Has(byte[] d, string s)
    {
        byte[] p = Encoding.ASCII.GetBytes(s);
        for (int i = 0; i + p.Length <= d.Length; i++)
        {
            int j = 0;
            while (j < p.Length && d[i + j] == p[j]) j++;
            if (j == p.Length) return true;
        }
        return false;
    }

    static int Be32(byte[] d, int off)
    {
        return (d[off] << 24) | (d[off + 1] << 16) | (d[off + 2] << 8) | d[off + 3];
    }

    static bool BoxTreeValid(byte[] d)
    {
        int off = 0;
        while (off + 8 <= d.Length)
        {
            int size = Be32(d, off);
            if (size < 8 || off + size > d.Length) return false;
            off += size;
        }
        return off == d.Length;
    }

    static byte[] AmrFixture(int frames)
    {
        var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("#!AMR\n"), 0, 6);
        for (int f = 0; f < frames; f++)
        {
            ms.WriteByte(0x38); // mode 7, 32-byte frame
            for (int i = 0; i < 31; i++) ms.WriteByte(0);
        }
        return ms.ToArray();
    }

    static byte[] AdtsFixture(int frames)
    {
        var ms = new MemoryStream();
        for (int f = 0; f < frames; f++)
        {
            ms.Write(new byte[] {
                0xFF, 0xF1, 0x50, 0x80, 0x01, 0x60, 0x00,
                1, 2, 3, 4 // 4 bytes of AAC payload -> frame length 11
            }, 0, 11);
        }
        return ms.ToArray();
    }

    static void Main()
    {
        // Native formats pass through with a canonical MIME type.
        byte[] wav = ToneSynth.BuildToneWav(69, 40, 80);
        var r = AudioConverter.Convert(wav, "audio/x-wav", "audio/x-wav");
        C(r != null && r.Format == "wav" && r.Mime == "audio/wav" && ReferenceEquals(r.Bytes, wav),
          "WAV passes through unchanged");

        // MIDI and JSR-135 tone sequences become WAV.
        byte[] midi = {
            (byte)'M',(byte)'T',(byte)'h',(byte)'d', 0,0,0,6, 0,0, 0,1, 0,96,
            (byte)'M',(byte)'T',(byte)'r',(byte)'k', 0,0,0,12,
            0x00, 0x90, 60, 100, 0x60, 0x80, 60, 0, 0x00, 0xFF, 0x2F, 0x00
        };
        r = AudioConverter.Convert(midi, "audio/midi", "audio/midi");
        C(r != null && r.Format == "midi" && r.Mime == "audio/wav" &&
          AudioConverter.IsWav(r.Bytes), "MIDI converted to WAV");

        byte[] seq = { 0xFE, 0x01, 0xFD, 0xC0, 0xFC, 64, 60, 10, 62, 10, 0xFF, 10 };
        r = AudioConverter.Convert(seq, "audio/wav", "audio/x-tone-seq");
        C(r != null && r.Format == "tone-seq" && AudioConverter.IsWav(r.Bytes),
          "Tone sequence converted to WAV");

        // AMR becomes a 3GP container the phone can decode natively.
        r = AudioConverter.Convert(AmrFixture(3), "audio/amr", "audio/amr");
        C(r != null && r.Format == "amr" && r.Mime == "video/3gpp" &&
          Has(r.Bytes, "3gp4") && Has(r.Bytes, "samr") && Has(r.Bytes, "damr") && Has(r.Bytes, "mdat"),
          "AMR repackaged into 3GP with samr/damr");
        C(r != null && BoxTreeValid(r.Bytes), "3GP box sizes are consistent");

        // Raw ADTS AAC becomes an MP4 container.
        r = AudioConverter.Convert(AdtsFixture(2), "audio/aac", "audio/aac");
        C(r != null && r.Format == "aac" && r.Mime == "audio/mp4" &&
          Has(r.Bytes, "isom") && Has(r.Bytes, "mp4a") && Has(r.Bytes, "esds") && Has(r.Bytes, "mdat"),
          "ADTS AAC repackaged into MP4");
        C(r != null && BoxTreeValid(r.Bytes), "MP4 box sizes are consistent");

        // Format scanning: a vendor prefix before MThd must be skipped, and a
        // stream merely declared audio/midi must be decoded as bare MIDI events.
        int off;
        byte[] prefixed = new byte[4 + midi.Length];
        prefixed[0] = 0x12; prefixed[1] = 0x34; prefixed[2] = 0x56; prefixed[3] = 0x78;
        Buffer.BlockCopy(midi, 0, prefixed, 4, midi.Length);
        C(AudioFormatScanner.Scan(prefixed, "audio/midi", out off) == AudioKind.Midi && off == 4,
          "Scanner finds MThd after a vendor prefix");
        r = AudioConverter.Convert(prefixed, "audio/wav", "audio/midi");
        C(r != null && r.Format == "midi" && AudioConverter.IsWav(r.Bytes),
          "Prefixed MIDI converted to WAV");

        byte[] rawMidi = { 0x00, 0x90, 60, 100, 0x60, 0x80, 60, 0 };
        C(AudioFormatScanner.Scan(rawMidi, "audio/midi", out off) == AudioKind.RawMidi,
          "Headerless stream declared audio/midi is scanned as raw MIDI");
        r = AudioConverter.Convert(rawMidi, "audio/midi", "audio/midi");
        C(r != null && r.Format == "raw-midi" && AudioConverter.IsWav(r.Bytes),
          "Headerless MIDI converted to WAV instead of being passed through");

        // Vorbis detection and graceful failure on malformed streams.
        C(VorbisDecoder.IsVorbis(new byte[] { (byte)'O', (byte)'g', (byte)'g', (byte)'S' }, null),
          "Ogg Vorbis detected by magic bytes");
        C(VorbisDecoder.DecodeToWav(new byte[] { (byte)'O', (byte)'g', (byte)'g', (byte)'S' }) == null,
          "Malformed Ogg does not throw");
        C(AudioConverter.Convert(null, null, null) == null && AudioConverter.Convert(new byte[0], null, null) == null,
          "Empty input is ignored");

        // PlayerListener events (games gate playback on these).
        var p = MicroEmu.Media.Manager.CreatePlayer(new MemoryStream(wav), "audio/wav");
        string lastEvent = null;
        p.AddEventListener(e => lastEvent = e);
        p.Realize();
        C(lastEvent == "opened", "Player fires opened on realize");
        p.Prefetch();
        C(lastEvent == "prefetched", "Player fires prefetched on prefetch");
        p.Start();
        C(lastEvent == "started", "Player fires started on start");
        p.Stop();
        C(lastEvent == "stopped", "Player fires stopped on stop");
        p.RaiseEvent("endOfMedia");
        C(lastEvent == "endOfMedia", "Player can dispatch endOfMedia");
        p.Close();

        // Jar-wide scanning runs in the emulator when a jar is opened.
        {
            var jarMs = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(jarMs,
                System.IO.Compression.ZipArchiveMode.Create, true))
            {
                var e = zip.CreateEntry("res/spring.mid");
                using (var s = e.Open()) s.Write(midi, 0, midi.Length);
            }
            var logs = new System.Collections.Generic.List<string>();
            MicroEmu.Interp.JarClassLoader.LogAudioResources(jarMs.ToArray(), logs.Add);
            C(logs.Count == 1 && logs[0].Contains("midi@0") && logs[0].Contains("spring.mid"),
              "Jar scan reports embedded audio format in the emulator");
        }

        // MP4/M4A container (ftypM4A ) even when declared audio/aac passes through as audio/mp4.
        byte[] m4a = new byte[] { 0x00, 0x00, 0x00, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'M', (byte)'4', (byte)'A', (byte)' ' };
        int m4aOff;
        C(AudioFormatScanner.Scan(m4a, "audio/aac", out m4aOff) == AudioKind.Mp4 && m4aOff == 0,
          "MP4/M4A ftyp box detected even with audio/aac hint");
        var m4aRes = AudioConverter.Convert(m4a, null, "audio/aac");
        C(m4aRes != null && m4aRes.Mime == AudioConverter.MimeMp4 && m4aRes.Bytes.Length == m4a.Length,
          "MP4/M4A passes through unchanged as audio/mp4");

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
    }
}
