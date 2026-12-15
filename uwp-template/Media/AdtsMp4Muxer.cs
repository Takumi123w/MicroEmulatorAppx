// Wraps raw ADTS AAC (which Windows 10 Mobile's MediaElement cannot play) in an
// MP4 container. The AAC packets are copied verbatim - no re-encoding, no codec
// dependency. AAC-LC in MP4 is one of the formats Windows 10 Mobile plays natively.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MicroEmu.Media
{
    public static class AdtsMp4Muxer
    {
        private static readonly int[] SampleRates =
        {
            96000, 88200, 64000, 48000, 44100, 32000,
            24000, 22050, 16000, 12000, 11025, 8000, 7350
        };

        public static bool IsAdts(byte[] data, string contentType)
        {
            if (data != null && data.Length >= 2 && data[0] == 0xFF && (data[1] & 0xF6) == 0xF0)
                return true;
            if (!string.IsNullOrEmpty(contentType) &&
                (contentType.IndexOf("aac", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 contentType.IndexOf("adts", StringComparison.OrdinalIgnoreCase) >= 0))
                return data != null && data.Length >= 2 && data[0] == 0xFF;
            return false;
        }

        private sealed class Frame
        {
            public int Offset;
            public int Length;
            public int Blocks;
        }

        public static byte[] Wrap(byte[] adts)
        {
            if (adts == null || adts.Length < 7) return null;

            var frames = new List<Frame>();
            int pos = 0;
            int profile = 1, sfIndex = 4, channels = 2;
            int first = -1;
            while (pos + 7 <= adts.Length)
            {
                if (adts[pos] != 0xFF || (adts[pos + 1] & 0xF0) != 0xF0) break;
                bool crc = (adts[pos + 1] & 1) == 0;
                int headerLen = crc ? 9 : 7;
                if (pos + headerLen > adts.Length) break;

                int p = (adts[pos + 2] >> 6) & 0x03;
                int sf = (adts[pos + 2] >> 2) & 0x0F;
                int ch = ((adts[pos + 2] & 0x01) << 2) | ((adts[pos + 3] >> 6) & 0x03);
                int frameLen = ((adts[pos + 3] & 0x03) << 11) | (adts[pos + 4] << 3) | (adts[pos + 5] >> 5);
                int blocks = (adts[pos + 6] & 0x03) + 1;

                if (frameLen <= headerLen || pos + frameLen > adts.Length) break;
                if (sf >= SampleRates.Length || ch == 0 || ch > 8) break;
                if (first < 0)
                {
                    first = 0;
                    profile = p; sfIndex = sf; channels = ch;
                }
                frames.Add(new Frame { Offset = pos + headerLen, Length = frameLen - headerLen, Blocks = blocks });
                pos += frameLen;
            }
            if (frames.Count == 0) return null;

            int sampleRate = SampleRates[sfIndex];
            long totalSamples = 0;
            for (int i = 0; i < frames.Count; i++) totalSamples += frames[i].Blocks * 1024L;
            if (totalSamples <= 0) return null;

            // mdat goes before moov so the chunk offset is known up front.
            var body = new MemoryStream();
            for (int i = 0; i < frames.Count; i++)
                body.Write(adts, frames[i].Offset, frames[i].Length);
            byte[] mdatPayload = body.ToArray();
            long mdatOffset = 0; // filled in after ftyp is built

            byte[] ftyp = Box("ftyp", w =>
            {
                w.Write(Ascii("isom"));
                w.Write(0);
                w.Write(Ascii("isom"));
                w.Write(Ascii("iso2"));
                w.Write(Ascii("mp41"));
            });
            mdatOffset = ftyp.Length + 8L;

            var mp4 = new MemoryStream(ftyp.Length + 8 + mdatPayload.Length + 4096);
            mp4.Write(ftyp, 0, ftyp.Length);
            WriteU32(mp4, (uint)(8 + mdatPayload.Length));
            mp4.Write(Ascii("mdat"), 0, 4);
            mp4.Write(mdatPayload, 0, mdatPayload.Length);

            byte[] moov = BuildMoov(frames, mdatOffset, (uint)sampleRate, totalSamples,
                profile, sfIndex, channels);
            mp4.Write(moov, 0, moov.Length);
            return mp4.ToArray();
        }

        private static byte[] BuildMoov(List<Frame> frames, long mdatOffset, uint sampleRate,
            long totalSamples, int profile, int sfIndex, int channels)
        {
            uint durationMs = (uint)Math.Min(uint.MaxValue, totalSamples * 1000 / sampleRate);
            uint trackDuration = (uint)Math.Min(uint.MaxValue, totalSamples);
            int entryCount = frames.Count;
            int maxFrame = 0;
            for (int i = 0; i < frames.Count; i++) if (frames[i].Length > maxFrame) maxFrame = frames[i].Length;

            var mvhd = FullBox("mvhd", w =>
            {
                w.Write(0); w.Write(0); w.Write(1000); w.Write(durationMs);
                w.Write(0x00010000); // rate 1.0
                w.Write((short)0x0100); // volume 1.0
                w.Write((short)0);
                w.Write(0); w.Write(0);
                WriteMatrix(w);
                for (int i = 0; i < 6; i++) w.Write(0);
                w.Write(2);
            });

            var tkhd = FullBox("tkhd", w =>
            {
                w.Write(0); w.Write(0); w.Write(1); w.Write(0); w.Write(trackDuration);
                w.Write(0); w.Write(0);
                w.Write((short)0); w.Write((short)0); w.Write((short)0x0100); w.Write((short)0);
                WriteMatrix(w);
                w.Write(0); w.Write(0); // width/height 0 for audio
            }, 3);

            var mdhd = FullBox("mdhd", w =>
            {
                w.Write(0); w.Write(0); w.Write(sampleRate); w.Write(trackDuration);
                w.Write((short)0x55C4); // "und"
                w.Write((short)0);
            });

            var hdlr = FullBox("hdlr", w =>
            {
                w.Write(0);
                w.Write(Ascii("soun"));
                w.Write(0); w.Write(0); w.Write(0);
                w.Write(Ascii("SoundHandler"));
                w.Write((byte)0);
            });

            var smhd = FullBox("smhd", w => { w.Write((short)0); w.Write((short)0); });

            var url = FullBox("url ", w => { }, 1);
            var dref = FullBox("dref", w =>
            {
                w.Write(1);
                w.Write(url);
            });
            var dinf = Box("dinf", w => w.Write(dref));

            byte[] asc = AudioSpecificConfig(profile, sfIndex, channels);
            var esds = FullBox("esds", w =>
            {
                // ES_Descriptor
                var es = new MemoryStream();
                es.WriteU16(0); es.WriteByte(0);
                var dcd = new MemoryStream();
                dcd.WriteByte(0x40); // objectTypeIndication: AAC
                dcd.WriteByte(0x15); // streamType 5 (audio), upstream 0, reserved 1
                WriteU24(dcd, 6144);
                dcd.WriteU32(128000); dcd.WriteU32(128000);
                es.WriteByte(0x04); WriteDescLen(es, (int)dcd.Length); es.Write(dcd.ToArray(), 0, (int)dcd.Length);
                es.WriteByte(0x05); WriteDescLen(es, asc.Length); es.Write(asc, 0, asc.Length);
                es.WriteByte(0x06); WriteDescLen(es, 1); es.WriteByte(0x02);
                w.Write((byte)0x03); WriteDescLen(w, (int)es.Length); w.Write(es.ToArray(), 0, (int)es.Length);
            });

            var mp4a = Box("mp4a", w =>
            {
                w.Write(new byte[6]); w.Write((short)1); // reserved, data reference index
                w.Write((short)0); w.Write((short)0); w.Write(0); // version, revision, vendor
                w.Write((short)channels); w.Write((short)16);
                w.Write((short)0); w.Write((short)0);
                w.Write(sampleRate << 16);
                w.Write(esds);
            });

            var stsd = FullBox("stsd", w => { w.Write(1); w.Write(mp4a); });
            var stts = FullBox("stts", w => { w.Write(1); w.Write((uint)totalSamples); w.Write(1024); });
            var stsc = FullBox("stsc", w => { w.Write(1); w.Write(1); w.Write(entryCount); w.Write(1); });
            var stsz = FullBox("stsz", w =>
            {
                w.Write(0); w.Write(entryCount);
                for (int i = 0; i < frames.Count; i++) w.Write(frames[i].Length);
            });
            var stco = FullBox("stco", w =>
            {
                w.Write(1);
                w.Write((uint)mdatOffset);
            });
            var stbl = Box("stbl", w =>
            {
                w.Write(stsd); w.Write(stts); w.Write(stsc); w.Write(stsz); w.Write(stco);
            });
            var minf = Box("minf", w => { w.Write(smhd); w.Write(dinf); w.Write(stbl); });
            var mdia = Box("mdia", w => { w.Write(mdhd); w.Write(hdlr); w.Write(minf); });
            var trak = Box("trak", w => { w.Write(tkhd); w.Write(mdia); });
            return Box("moov", w => { w.Write(mvhd); w.Write(trak); });
        }

        private static byte[] AudioSpecificConfig(int profile, int sfIndex, int channels)
        {
            int objectType = profile + 1; // 1=Main, 2=LC, 3=SSR, 4=LTP
            if (objectType < 1 || objectType > 4) objectType = 2;
            // 5 bits object type, 4 bits sampling frequency index, 4 bits channel config, 1 pad bit.
            int bits = (objectType << 11) | (sfIndex << 7) | (channels << 3);
            return new byte[] { (byte)(bits >> 8), (byte)bits };
        }

        private static void WriteMatrix(BeWriter w)
        {
            w.Write(0x00010000); w.Write(0); w.Write(0);
            w.Write(0); w.Write(0x00010000); w.Write(0);
            w.Write(0); w.Write(0); w.Write(0x40000000);
        }

        private static void WriteDescLen(BeWriter w, int len)
        {
            if (len < 0) len = 0;
            if (len < 0x80) { w.Write((byte)len); return; }
            var bytes = new List<byte>();
            int v = len;
            while (v > 0) { bytes.Insert(0, (byte)(v & 0x7F)); v >>= 7; }
            for (int i = 0; i < bytes.Count - 1; i++) w.Write((byte)(0x80 | bytes[i]));
            w.Write(bytes[bytes.Count - 1]);
        }

        private static void WriteDescLen(Stream s, int len)
        {
            if (len < 0) len = 0;
            if (len < 0x80) { s.WriteByte((byte)len); return; }
            var bytes = new List<byte>();
            int v = len;
            while (v > 0) { bytes.Insert(0, (byte)(v & 0x7F)); v >>= 7; }
            for (int i = 0; i < bytes.Count - 1; i++) s.WriteByte((byte)(0x80 | bytes[i]));
            s.WriteByte(bytes[bytes.Count - 1]);
        }

        private static void WriteU24(Stream s, int value)
        {
            s.WriteByte((byte)(value >> 16));
            s.WriteByte((byte)(value >> 8));
            s.WriteByte((byte)value);
        }

        internal static void WriteU32(Stream s, uint value)
        {
            s.WriteByte((byte)(value >> 24));
            s.WriteByte((byte)(value >> 16));
            s.WriteByte((byte)(value >> 8));
            s.WriteByte((byte)value);
        }

        internal static byte[] Ascii(string s) { return Encoding.ASCII.GetBytes(s); }

        internal static byte[] Box(string type, Action<BeWriter> body)
        {
            var b = new MemoryStream();
            body(new BeWriter(b));
            byte[] payload = b.ToArray();
            var result = new MemoryStream(payload.Length + 8);
            WriteU32(result, (uint)(payload.Length + 8));
            result.Write(Ascii(type), 0, 4);
            result.Write(payload, 0, payload.Length);
            return result.ToArray();
        }

        internal static byte[] FullBox(string type, Action<BeWriter> body, uint flags = 0)
        {
            return Box(type, w =>
            {
                w.Write((byte)0); // version
                w.Write((byte)((flags >> 16) & 0xFF));
                w.Write((byte)((flags >> 8) & 0xFF));
                w.Write((byte)(flags & 0xFF));
                body(w);
            });
        }
    }

    // MP4 boxes use big-endian integers; BinaryWriter uses little-endian.
    internal sealed class BeWriter
    {
        private readonly Stream _s;
        public BeWriter(Stream s) { _s = s; }

        public void Write(byte value) { _s.WriteByte(value); }
        public void Write(byte[] data) { if (data != null) _s.Write(data, 0, data.Length); }
        public void Write(byte[] data, int offset, int count) { if (data != null) _s.Write(data, offset, count); }
        public void Write(short value) { Write((ushort)value); }
        public void Write(ushort value) { _s.WriteByte((byte)(value >> 8)); _s.WriteByte((byte)value); }
        public void Write(int value) { Write((uint)value); }
        public void Write(uint value)
        {
            _s.WriteByte((byte)(value >> 24));
            _s.WriteByte((byte)(value >> 16));
            _s.WriteByte((byte)(value >> 8));
            _s.WriteByte((byte)value);
        }
    }

    internal static class MuxerStreamExtensions
    {
        public static void WriteU16(this MemoryStream s, int value)
        {
            s.WriteByte((byte)(value >> 8));
            s.WriteByte((byte)value);
        }
        public static void WriteU32(this MemoryStream s, uint value)
        {
            s.WriteByte((byte)(value >> 24));
            s.WriteByte((byte)(value >> 16));
            s.WriteByte((byte)(value >> 8));
            s.WriteByte((byte)value);
        }
    }
}
