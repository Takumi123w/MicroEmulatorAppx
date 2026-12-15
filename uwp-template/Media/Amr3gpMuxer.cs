// Wraps raw AMR-NB (the #!AMR / audio/amr streams J2ME apps record and stream)
// in a 3GP container with a 'samr' sample entry. 3GP/AMR-NB is a format the
// Windows 10 Mobile media pipeline decodes natively, so no software codec is
// needed and the encoded speech is copied verbatim.
using System;
using System.Collections.Generic;
using System.IO;

namespace MicroEmu.Media
{
    public static class Amr3gpMuxer
    {
        // Total frame bytes including the 1-byte ToC header, per RFC 4867.
        private static readonly int[] FrameBytes = { 13, 14, 16, 18, 20, 21, 27, 32 };
        private const int SamplesPerFrame = 160;

        private static readonly byte[] Magic = { (byte)'#', (byte)'!', (byte)'A', (byte)'M', (byte)'R', (byte)'\n' };

        public static bool IsAmr(byte[] data, string contentType)
        {
            if (data != null && data.Length >= 6)
            {
                bool magic = true;
                for (int i = 0; i < Magic.Length; i++)
                    if (data[i] != Magic[i]) { magic = false; break; }
                if (magic) return true;
            }
            if (!string.IsNullOrEmpty(contentType) &&
                contentType.IndexOf("amr", StringComparison.OrdinalIgnoreCase) >= 0)
                return data != null && data.Length > 1;
            return false;
        }

        public static byte[] Wrap(byte[] amr)
        {
            if (amr == null) return null;
            int pos = 0;
            if (amr.Length >= Magic.Length)
            {
                bool magic = true;
                for (int i = 0; i < Magic.Length; i++)
                    if (amr[i] != Magic[i]) { magic = false; break; }
                if (magic) pos = Magic.Length;
            }

            var sizes = new List<int>();
            while (pos < amr.Length)
            {
                int mode = (amr[pos] >> 3) & 0x07;
                if (mode >= FrameBytes.Length) break; // 8..15 are reserved/DTX modes
                int size = FrameBytes[mode];
                if (pos + size > amr.Length) break;
                sizes.Add(size);
                pos += size;
            }
            if (sizes.Count == 0) return null;

            long totalSamples = (long)sizes.Count * SamplesPerFrame;
            long durationMs = totalSamples * 1000 / 8000;

            var mdatPayload = new MemoryStream();
            pos = amr.Length >= Magic.Length && amr[0] == '#' ? Magic.Length : 0;
            for (int i = 0; i < sizes.Count; i++)
            {
                mdatPayload.Write(amr, pos, sizes[i]);
                pos += sizes[i];
            }
            byte[] payload = mdatPayload.ToArray();

            byte[] ftyp = AdtsMp4Muxer.Box("ftyp", w =>
            {
                w.Write(AdtsMp4Muxer.Ascii("3gp4"));
                w.Write(512);
                w.Write(AdtsMp4Muxer.Ascii("3gp4"));
                w.Write(AdtsMp4Muxer.Ascii("isom"));
                w.Write(AdtsMp4Muxer.Ascii("iso2"));
            });
            long mdatOffset = ftyp.Length + 8L;

            var output = new MemoryStream(ftyp.Length + 8 + payload.Length + 4096);
            output.Write(ftyp, 0, ftyp.Length);
            AdtsMp4Muxer.WriteU32(output, (uint)(8 + payload.Length));
            output.Write(AdtsMp4Muxer.Ascii("mdat"), 0, 4);
            output.Write(payload, 0, payload.Length);

            byte[] moov = BuildMoov(sizes, mdatOffset, (uint)Math.Min(uint.MaxValue, totalSamples),
                (uint)Math.Min(uint.MaxValue, durationMs));
            output.Write(moov, 0, moov.Length);
            return output.ToArray();
        }

        private static byte[] BuildMoov(List<int> sizes, long mdatOffset, uint totalSamples, uint durationMs)
        {
            var mvhd = AdtsMp4Muxer.FullBox("mvhd", w =>
            {
                w.Write(0); w.Write(0); w.Write(1000); w.Write(durationMs);
                w.Write(0x00010000);
                w.Write((short)0x0100); w.Write((short)0);
                w.Write(0); w.Write(0);
                WriteMatrix(w);
                for (int i = 0; i < 6; i++) w.Write(0);
                w.Write(2);
            });

            var tkhd = AdtsMp4Muxer.FullBox("tkhd", w =>
            {
                w.Write(0); w.Write(0); w.Write(1); w.Write(0); w.Write(durationMs);
                w.Write(0); w.Write(0);
                w.Write((short)0); w.Write((short)0); w.Write((short)0x0100); w.Write((short)0);
                WriteMatrix(w);
                w.Write(0); w.Write(0);
            }, 3);

            var mdhd = AdtsMp4Muxer.FullBox("mdhd", w =>
            {
                w.Write(0); w.Write(0); w.Write(8000); w.Write(totalSamples);
                w.Write((short)0x55C4); w.Write((short)0);
            });

            var hdlr = AdtsMp4Muxer.FullBox("hdlr", w =>
            {
                w.Write(0);
                w.Write(AdtsMp4Muxer.Ascii("soun"));
                w.Write(0); w.Write(0); w.Write(0);
                w.Write(AdtsMp4Muxer.Ascii("SoundHandler"));
                w.Write((byte)0);
            });

            var smhd = AdtsMp4Muxer.FullBox("smhd", w => { w.Write((short)0); w.Write((short)0); });
            var url = AdtsMp4Muxer.FullBox("url ", w => { }, 1);
            var dref = AdtsMp4Muxer.FullBox("dref", w => { w.Write(1); w.Write(url); });
            var dinf = AdtsMp4Muxer.Box("dinf", w => w.Write(dref));

            // AMR sample entry: 3GPP TS 26.244 'samr' + 'damr' decoder config.
            var damr = AdtsMp4Muxer.Box("damr", w =>
            {
                w.Write(AdtsMp4Muxer.Ascii("FFMP")); // vendor
                w.Write((byte)0);                    // decoder version
                w.Write((byte)0x81);                 // mode set: all 8 NB modes
                w.Write((byte)0xFF);
                w.Write((byte)0);                    // mode change period
                w.Write((byte)1);                    // frames per sample
            });
            var samr = AdtsMp4Muxer.Box("samr", w =>
            {
                w.Write(new byte[6]); w.Write((short)1);
                w.Write(new byte[8]);
                w.Write((short)1);   // mono
                w.Write((short)16);  // sample size
                w.Write((short)0);   // pre_defined
                w.Write((short)0);   // reserved
                w.Write(8000 << 16); // 8 kHz, 16.16
                w.Write(damr);
            });

            var stsd = AdtsMp4Muxer.FullBox("stsd", w => { w.Write(1); w.Write(samr); });
            var stts = AdtsMp4Muxer.FullBox("stts", w => { w.Write(1); w.Write(totalSamples); w.Write(SamplesPerFrame); });
            var stsc = AdtsMp4Muxer.FullBox("stsc", w => { w.Write(1); w.Write(1); w.Write(sizes.Count); w.Write(1); });
            var stsz = AdtsMp4Muxer.FullBox("stsz", w =>
            {
                w.Write(0); w.Write(sizes.Count);
                for (int i = 0; i < sizes.Count; i++) w.Write(sizes[i]);
            });
            var stco = AdtsMp4Muxer.FullBox("stco", w => { w.Write(1); w.Write((uint)mdatOffset); });
            var stbl = AdtsMp4Muxer.Box("stbl", w =>
            {
                w.Write(stsd); w.Write(stts); w.Write(stsc); w.Write(stsz); w.Write(stco);
            });
            var minf = AdtsMp4Muxer.Box("minf", w => { w.Write(smhd); w.Write(dinf); w.Write(stbl); });
            var mdia = AdtsMp4Muxer.Box("mdia", w => { w.Write(mdhd); w.Write(hdlr); w.Write(minf); });
            var trak = AdtsMp4Muxer.Box("trak", w => { w.Write(tkhd); w.Write(mdia); });
            return AdtsMp4Muxer.Box("moov", w => { w.Write(mvhd); w.Write(trak); });
        }

        private static void WriteMatrix(BeWriter w)
        {
            w.Write(0x00010000); w.Write(0); w.Write(0);
            w.Write(0); w.Write(0x00010000); w.Write(0);
            w.Write(0); w.Write(0); w.Write(0x40000000);
        }
    }
}
